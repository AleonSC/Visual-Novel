using System;
using System.Collections;
using System.Collections.Generic;
using NightShift.Ambient;
using NightShift.Dialogue;
using NightShift.Save;
using NightShift.Util;
using UnityEngine;
using UnityEngine.UI;

namespace NightShift.Stage
{
    [Serializable]
    public class BackgroundEntry
    {
        public string id;
        [Tooltip("Leave empty to use the generated placeholder.")]
        public Sprite sprite;
    }

    /// <summary>
    /// The "scene manager": owns the background, characters, fades, ambient audio and the cigarette.
    /// DialogueRunner hands it StageCommands; it can also snapshot/restore everything for saves.
    /// (Named StageDirector to avoid clashing with UnityEngine.SceneManagement.SceneManager.)
    /// </summary>
    public class StageDirector : MonoBehaviour
    {
        [SerializeField] private Image backgroundImage;
        [SerializeField] private ScreenFader fader;
        [SerializeField] private List<CharacterView> characters = new List<CharacterView>();
        [SerializeField] private AmbientAudio ambient;
        [SerializeField] private EmberGlow ember;
        [SerializeField] private SmokeEffect smoke;
        [SerializeField] private List<BackgroundEntry> backgrounds = new List<BackgroundEntry>
        {
            new BackgroundEntry { id = "breakroom" },
            new BackgroundEntry { id = "alley" },
        };

        [Header("Default timings")]
        [SerializeField] private float backgroundFade = 1.5f;
        [SerializeField] private float characterFade = 0.6f;
        [SerializeField] private float ambientFade = 2f;

        private bool emberInLips;
        private string poseHeldFor = "";   // receiver of a handoff, posed once the ember arrives
        // Cigarettes characters light for themselves (@light), so two people can smoke at once.
        private readonly Dictionary<string, EmberGlow> own = new Dictionary<string, EmberGlow>();
        private readonly Dictionary<string, bool> ownInLips = new Dictionary<string, bool>();

        public string CurrentBackground { get; private set; } = "";

        /// <summary>Faded fully to black: staging changes happen instantly (e.g. someone is already smoking when the scene opens).</summary>
        private bool ScreenIsBlack => fader && fader.Alpha >= 0.99f;
        public ScreenFader Fader => fader;

        public CharacterView GetCharacter(string id) =>
            string.IsNullOrEmpty(id) ? null : characters.Find(c => c != null && c.characterId == id);

        /// <summary>
        /// Is this command something the story should wait for (with the text box hidden) before typing text?
        /// Includes lighting / handing over the cigarette and taking a drag, so they play out in full.
        /// </summary>
        public bool IsBlocking(StageCommand cmd)
        {
            switch (cmd.type)
            {
                case StageCommandType.Background:
                case StageCommandType.Wait:
                case StageCommandType.FadeIn:
                case StageCommandType.FadeOut:
                case StageCommandType.Puff:
                    return true;
                case StageCommandType.Light: // lighting up plays out; putting it out is instant
                    return !ScreenIsBlack && cmd.value != "off" && !own.ContainsKey(cmd.target);
                case StageCommandType.Ember: // putting it out, giving it to whoever already has it, or anything while the screen is black, is instant
                    return ember && !ScreenIsBlack && !string.IsNullOrEmpty(cmd.target) && cmd.target != "off" && ember.HolderId != cmd.target;
                default:
                    return false;
            }
        }

        /// <summary>Runs a command. Returns a routine to wait on for blocking commands, otherwise null.</summary>
        public IEnumerator Execute(StageCommand cmd)
        {
            switch (cmd.type)
            {
                case StageCommandType.Background:
                    return SwapBackground(cmd.target, cmd.DurationOr(backgroundFade));

                case StageCommandType.FadeOut:
                    return fader.FadeTo(1f, cmd.DurationOr(1f));

                case StageCommandType.FadeIn:
                    return fader.FadeTo(0f, cmd.DurationOr(1f));

                case StageCommandType.Wait:
                    return WaitRoutine(cmd.DurationOr(1f));

                case StageCommandType.ShowCharacter:
                    GetCharacterOrWarn(cmd.target)?.Show(cmd.position, cmd.value, cmd.DurationOr(characterFade));
                    return null;

                case StageCommandType.HideCharacter:
                    GetCharacterOrWarn(cmd.target)?.Hide(cmd.DurationOr(characterFade));
                    return null;

                case StageCommandType.Expression:
                    GetCharacterOrWarn(cmd.target)?.SetExpression(cmd.value);
                    return null;

                case StageCommandType.Ambient:
                    if (ambient) ambient.SetProfile(cmd.target, cmd.DurationOr(ambientFade));
                    return null;

                case StageCommandType.Sfx:
                    if (ambient) ambient.PlaySfx(cmd.target);
                    return null;

                case StageCommandType.Ember:
                {
                    // Lighting the shared cigarette from nothing plays the pack-and-lighter sequence when there's art for it.
                    bool lightingUp = ember && string.IsNullOrEmpty(ember.HolderId) && !string.IsNullOrEmpty(cmd.target) && cmd.target != "off";
                    if (lightingUp && !ScreenIsBlack)
                    {
                        var who = GetCharacter(cmd.target);
                        if (who != null && who.IsVisible && who.HasAction("pack") && who.HasAction("light"))
                            return SharedLightUpRoutine(who, cmd.value == "lips");
                    }
                    // Passing it to someone else: she holds it out, the other reaches for it, it changes hands.
                    bool passing = ember && !string.IsNullOrEmpty(ember.HolderId) && !string.IsNullOrEmpty(cmd.target)
                                   && cmd.target != "off" && ember.HolderId != cmd.target;
                    if (passing && !ScreenIsBlack)
                    {
                        var giver = GetCharacter(ember.HolderId);
                        var taker = GetCharacter(cmd.target);
                        if (giver != null && taker != null && giver.IsVisible && taker.IsVisible
                            && giver.HasAction("offer") && giver.HasAction("reach") && taker.HasAction("offer") && taker.HasAction("reach"))
                            return PassRoutine(giver, taker, cmd.value == "lips");
                    }
                    float seconds = SetEmberHolder(cmd.target, cmd.value == "lips", ScreenIsBlack);
                    return seconds > 0f ? WaitRoutine(seconds) : null;
                }

                case StageCommandType.Light:
                {
                    if (WillLightUp(cmd.target, cmd.value) && !ScreenIsBlack)
                    {
                        var who = GetCharacter(cmd.target);
                        if (who != null && who.IsVisible && who.HasAction("pack") && who.HasAction("light"))
                            return LightUpRoutine(who, cmd.value);
                    }
                    float seconds = LightOwn(cmd.target, cmd.value, ScreenIsBlack);
                    return seconds > 0f ? WaitRoutine(seconds) : null;
                }

                case StageCommandType.Puff:
                    return PuffRoutine(cmd.target);

                default:
                    return null; // Closeness is handled by the DialogueRunner
            }
        }

        public void SetActiveSpeaker(string id)
        {
            foreach (var c in characters)
                if (c != null) c.SetHighlighted(string.IsNullOrEmpty(id) || c.characterId == id);
        }

        // ---------- background ----------

        private IEnumerator SwapBackground(string id, float duration)
        {
            yield return fader.FadeTo(1f, duration * 0.5f);
            SetBackgroundInstant(id);
            yield return new WaitForSeconds(0.2f);
            yield return fader.FadeTo(0f, duration * 0.5f);
        }

        private void SetBackgroundInstant(string id)
        {
            CurrentBackground = id;
            var entry = backgrounds.Find(b => b.id == id);
            if (entry == null) Debug.LogWarning($"[Stage] Unknown background '{id}', using placeholder.");
            backgroundImage.sprite = entry != null && entry.sprite != null ? entry.sprite : PlaceholderArt.Background(id);
            backgroundImage.color = Color.white;
        }

        // ---------- cigarette ----------

        /// <summary>
        /// Gives the cigarette to a character (or "off") and switches their sprite to the smoking pose.
        /// Returns how long the ember's animation takes, so the story can wait for it.
        /// </summary>
        private float SetEmberHolder(string id, bool inLips, bool instant)
        {
            emberInLips = inLips;
            bool off = string.IsNullOrEmpty(id) || id == "off";
            var c = off ? null : GetCharacterOrWarn(id);
            string previous = ember ? ember.HolderId : "";
            bool handoff = c != null && !string.IsNullOrEmpty(previous) && previous != id;

            // Only people with a cigarette use a smoking pose. On a handoff the receiver switches
            // once the ember reaches them, so the cigarette never shows in two places.
            sharedHolder = c != null ? id : "";
            poseHeldFor = handoff && ember ? id : "";
            RefreshPoses();

            if (!ember) return 0f;
            if (c == null) return ember.SetHolder("", null, 1f, true, instant);

            // Point it toward the middle of the stage (at the other person). Draw a stick only for
            // characters whose art doesn't already show the cigarette.
            float facing = c.CurrentPosition == "right" ? -1f : 1f;
            // Moving it between hand and lips is a sprite swap, so the ember jumps with it.
            bool samePerson = previous == id;
            float seconds = ember.SetHolder(id, c.CigaretteAnchor, facing, !c.HasSmokingArt, instant || samePerson);
            if (handoff)
            {
                if (seconds > 0f) StartCoroutine(PoseAfter(id, seconds));
                else { poseHeldFor = ""; RefreshPoses(); }
            }
            return seconds;
        }

        private string sharedHolder = "";

        private IEnumerator SharedLightUpRoutine(CharacterView c, bool inLips)
        {
            yield return new WaitForSeconds(c.SetAction("pack") + 0.45f);   // one out of the pack
            yield return new WaitForSeconds(c.SetAction("light") + 0.1f);   // into the lips, lighter up
            yield return new WaitForSeconds(SetEmberHolder(c.characterId, inLips, false)); // flame, the tip catches
            yield return new WaitForSeconds(0.25f);
            yield return new WaitForSeconds(c.SetAction("") + 0.1f);        // lighter away (the ember follows the tip)
        }

        /// <summary>The shared cigarette changes hands: held out, reached for, carried over, both arms back down.</summary>
        private IEnumerator PassRoutine(CharacterView giver, CharacterView receiver, bool inLips)
        {
            float up = Mathf.Max(giver.SetAction("offer"), receiver.SetAction("reach"));
            yield return new WaitForSeconds(up + 0.15f);
            giver.SetAction("reach", snap: true);                           // she lets go...
            yield return new WaitForSeconds(SetEmberHolder(receiver.characterId, inLips, false)); // ...it crosses over...
            receiver.SetAction("offer", snap: true);                        // ...and the other has it
            poseHeldFor = "";
            RefreshPoses();
            yield return new WaitForSeconds(0.2f);
            float down = Mathf.Max(giver.SetAction(""), receiver.SetAction(""));
            yield return new WaitForSeconds(down + 0.1f);
        }

        private IEnumerator PoseAfter(string id, float seconds)
        {
            yield return new WaitForSeconds(seconds);
            if (poseHeldFor == id) poseHeldFor = "";
            RefreshPoses();
        }

        /// <summary>Each character's sprite pose from the cigarettes they have (their own, or the shared one).</summary>
        private void RefreshPoses()
        {
            foreach (var ch in characters)
            {
                if (ch == null) continue;
                string id = ch.characterId;
                var pose = CigarettePose.None;
                if (own.ContainsKey(id)) pose = ownInLips.TryGetValue(id, out bool l) && l ? CigarettePose.Lips : CigarettePose.Hand;
                else if (id == sharedHolder && id != poseHeldFor) pose = emberInLips ? CigarettePose.Lips : CigarettePose.Hand;
                ch.SetCigarette(pose);
            }
        }

        /// <summary>
        /// A character lights (or puts out, mode "off") a cigarette of their own, separate from the shared one.
        /// Returns how long the lighting takes.
        /// </summary>
        private float LightOwn(string id, string mode, bool instant)
        {
            var c = GetCharacterOrWarn(id);
            if (c == null) return 0f;
            if (mode == "off")
            {
                if (own.TryGetValue(id, out var lit)) { lit.SetHolder("", null, 1f, true, instant); spareGlows.Push(lit); }
                own.Remove(id);
                ownInLips.Remove(id);
                RefreshPoses();
                return 0f;
            }
            bool already = own.TryGetValue(id, out var glow);
            if (!already)
            {
                glow = spareGlows.Count > 0 ? spareGlows.Pop() : EmberGlow.Create("Cigarette Ember (" + id + ")");
                own[id] = glow;
            }
            ownInLips[id] = mode == "lips";
            RefreshPoses(); // pose first: the anchor and the art depend on it
            float facing = c.CurrentPosition == "right" ? -1f : 1f;
            return glow.SetHolder(id, c.CigaretteAnchor, facing, !c.HasSmokingArt, instant || already);
        }

        private readonly Stack<EmberGlow> spareGlows = new Stack<EmberGlow>();

        private bool WillLightUp(string id, string mode) => mode != "off" && !own.ContainsKey(id ?? "");

        /// <summary>
        /// The full light-up: slide one out of the pack, put it in the lips and hold the lighter to it,
        /// then (for "hand") take it out of the mouth.
        /// </summary>
        private IEnumerator LightUpRoutine(CharacterView c, string mode)
        {
            string id = c.characterId;
            float facing = c.CurrentPosition == "right" ? -1f : 1f;
            yield return new WaitForSeconds(c.SetAction("pack") + 0.45f);   // one out of the pack
            yield return new WaitForSeconds(c.SetAction("light") + 0.1f);   // into the lips, lighter up

            var glow = spareGlows.Count > 0 ? spareGlows.Pop() : EmberGlow.Create("Cigarette Ember (" + id + ")");
            own[id] = glow;
            ownInLips[id] = mode == "lips";
            RefreshPoses();
            yield return new WaitForSeconds(glow.SetHolder(id, c.CigaretteAnchor, facing, false)); // flame, the tip catches
            yield return new WaitForSeconds(0.25f);
            yield return new WaitForSeconds(c.SetAction("") + 0.1f);        // lighter away (the ember follows the tip)
        }

        private void PutOutAllOwn()
        {
            foreach (var g in own.Values)
            {
                g.SetHolder("", null, 1f, true, true);
                spareGlows.Push(g);
            }
            own.Clear();
            ownInLips.Clear();
        }

        private IEnumerator PuffRoutine(string id)
        {
            var c = GetCharacterOrWarn(id);
            if (c == null) yield break;
            var glow = own.TryGetValue(id, out var mine) ? mine : ember && ember.HolderId == id ? ember : null;
            bool holding = glow != null;
            // In the hand: bring it up to the mouth for the drag, then back down.
            bool bringUp = holding && c.IsVisible && c.Cigarette == CigarettePose.Hand && c.HasAction("drag") && !ScreenIsBlack;
            if (bringUp) yield return new WaitForSeconds(c.SetAction("drag") + 0.05f); // up to the lips (the ember follows the tip)
            if (holding) glow.Inhale(1.4f);
            yield return new WaitForSeconds(holding ? 1.5f : 0.2f);
            if (bringUp) yield return new WaitForSeconds(c.SetAction("") * 0.6f);   // start the exhale as the hand comes down
            if (smoke && c.mouthAnchor)
            {
                // Exhale up and away from the other person.
                var dir = new Vector2(c.CurrentPosition == "right" ? 0.5f : -0.5f, 1f);
                var pos = c.mouthAnchor.position;
                pos.z = -1f;
                smoke.Exhale(pos, dir, 1.6f);
                yield return new WaitForSeconds(1.1f); // let the exhale show before the text comes back
            }
        }

        // ---------- save / load ----------

        public StageSnapshot Capture()
        {
            var s = new StageSnapshot
            {
                background = CurrentBackground,
                ambient = ambient ? ambient.CurrentProfile : "",
                emberHolder = ember ? ember.HolderId : "",
                emberInLips = emberInLips
            };
            foreach (var kv in own)
                s.ownCigarettes.Add(ownInLips.TryGetValue(kv.Key, out bool l) && l ? kv.Key + ":lips" : kv.Key);
            foreach (var c in characters)
                if (c != null)
                    s.characters.Add(new CharacterSnapshot
                    {
                        id = c.characterId, visible = c.IsVisible, position = c.CurrentPosition, expression = c.CurrentExpression
                    });
            return s;
        }

        public void Apply(StageSnapshot s)
        {
            StopAllCoroutines();
            if (!string.IsNullOrEmpty(s.background)) SetBackgroundInstant(s.background);
            if (ambient && !string.IsNullOrEmpty(s.ambient)) ambient.SetProfile(s.ambient, 0.5f);
            foreach (var cs in s.characters)
                GetCharacter(cs.id)?.ApplyInstant(cs.visible, cs.position, cs.expression);
            SetEmberHolder(s.emberHolder, s.emberInLips, true);
            PutOutAllOwn();
            if (s.ownCigarettes != null)
                foreach (var entry in s.ownCigarettes)
                {
                    var bits = entry.Split(':');
                    LightOwn(bits[0], bits.Length > 1 ? bits[1] : "hand", true);
                }
            fader.HideTitle();
            fader.SetInstant(0f);
        }

        /// <summary>Black screen, nobody on stage, silence. Called when a story (re)starts.</summary>
        public void ResetStage()
        {
            StopAllCoroutines();
            fader.HideTitle();
            fader.SetInstant(1f);
            foreach (var c in characters) c?.ApplyInstant(false, "center", "neutral");
            PutOutAllOwn();
            SetEmberHolder("off", false, true);
            if (ambient) ambient.SetProfile("silent", 0f);
            CurrentBackground = "";
        }

        private CharacterView GetCharacterOrWarn(string id)
        {
            var c = GetCharacter(id);
            if (c == null) Debug.LogWarning($"[Stage] No character with id '{id}'");
            return c;
        }

        private static IEnumerator WaitRoutine(float seconds)
        {
            yield return new WaitForSeconds(seconds);
        }
    }
}
