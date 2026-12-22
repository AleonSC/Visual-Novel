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

        public string CurrentBackground { get; private set; } = "";
        public ScreenFader Fader => fader;

        public CharacterView GetCharacter(string id) =>
            string.IsNullOrEmpty(id) ? null : characters.Find(c => c != null && c.characterId == id);

        /// <summary>Is this command something the story should wait for before typing text?</summary>
        public static bool IsBlocking(StageCommandType type) =>
            type == StageCommandType.Background || type == StageCommandType.Wait ||
            type == StageCommandType.FadeIn || type == StageCommandType.FadeOut;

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
                    SetEmberHolder(cmd.target, cmd.value == "lips", false);
                    return null;

                case StageCommandType.Puff:
                    StartCoroutine(PuffRoutine(cmd.target));
                    return null;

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

        private void SetEmberHolder(string id, bool inLips, bool instant)
        {
            // Only whoever has the cigarette uses a smoking pose.
            emberInLips = inLips;
            var pose = inLips ? CigarettePose.Lips : CigarettePose.Hand;
            foreach (var ch in characters)
                if (ch != null) ch.SetCigarette(ch.characterId == id ? pose : CigarettePose.None);
            if (!ember) return;
            if (string.IsNullOrEmpty(id) || id == "off") { ember.SetHolder("", null, instant); return; }
            var c = GetCharacterOrWarn(id);
            ember.SetHolder(id, c != null ? c.CigaretteAnchor : null, instant);
        }

        private IEnumerator PuffRoutine(string id)
        {
            var c = GetCharacterOrWarn(id);
            if (c == null) yield break;
            bool holding = ember && ember.HolderId == id;
            if (holding) ember.Inhale(1.4f);
            yield return new WaitForSeconds(holding ? 1.5f : 0.2f);
            if (smoke && c.mouthAnchor)
            {
                // Exhale up and away from the other person.
                var dir = new Vector2(c.CurrentPosition == "right" ? 0.5f : -0.5f, 1f);
                var pos = c.mouthAnchor.position;
                pos.z = -1f;
                smoke.Exhale(pos, dir);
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
