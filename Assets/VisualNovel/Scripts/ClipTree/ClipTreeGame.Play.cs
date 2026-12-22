using System.Collections;
using System.Collections.Generic;
using System.IO;
using NightShift.Anthology;
using NightShift.Characters;
using NightShift.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace NightShift.ClipTree
{
    /// <summary>Playback: video, the dialogue box (with character portraits), choices and endings.</summary>
    public partial class ClipTreeGame
    {
        // play screen UI
        private RectTransform playScreen;
        private RawImage videoImage;
        private AspectRatioFitter videoFitter;
        private TMP_Text captionLabel, endLabel;
        private Button skipButton, backButton;
        private RectTransform choiceBox;

        private VideoPlayer player;
        private AudioSource audioSource;
        private RenderTexture videoTexture;
        private ClipNode playing;
        private readonly List<System.Action> choiceActions = new List<System.Action>();

        // dialogue box (after a clip, before its choices)
        private CanvasGroup dialogueBox;
        private GameObject dialogueNameBox;
        private TMP_Text dialogueName;
        private TypewriterText dialogueTyper;
        private CanvasGroup dialogueIndicator;
        private List<string> dialogueLines = new List<string>();
        private int dialogueIndex;

        // portraits: characters from the Character Creator, matched by speaker name
        private Dictionary<string, CharacterData> cast = new Dictionary<string, CharacterData>();
        private CharacterRenderer portrait;
        private CanvasGroup portraitGroup;
        private string portraitName;

        private void SetUpPlayer()
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            player = gameObject.AddComponent<VideoPlayer>();
            player.playOnAwake = false;
            player.isLooping = false;
            player.waitForFirstFrame = true;
            player.skipOnDrop = true;
            player.source = VideoSource.Url;
            player.renderMode = VideoRenderMode.RenderTexture;
            player.audioOutputMode = VideoAudioOutputMode.AudioSource;
            player.controlledAudioTrackCount = 1;
            player.EnableAudioTrack(0, true);
            player.SetTargetAudioSource(0, audioSource);
            player.prepareCompleted += OnPrepared;
            player.loopPointReached += OnClipEnded;
            player.errorReceived += OnVideoError;
        }

        private void PlayFromStart()
        {
            var root = data.Root;
            if (root == null) { Toast("Import some clips first."); return; }
            BeginPlaythrough();
            PlayNode(root);
        }

        private void PlayFromSelected()
        {
            var node = data.Resolve(data.Get(selectedId));
            if (node == null) return;
            BeginPlaythrough();
            PlayNode(node);
        }

        private void BeginPlaythrough()
        {
            CancelLink();
            cast = CharacterStore.ByName();
            RuntimeUI.LabelOf(backButton).text = playOnly && SceneNav.HasMenu ? "Back to menu  (Esc)" : "Back to tree  (Esc)";
        }

        /// <summary>Esc / back: to the menu when the story was started from there, otherwise to the tree.</summary>
        private void LeavePlayback()
        {
            if (playOnly && SceneNav.ToMenu()) return;
            playOnly = false;
            ShowTree();
        }

        private void PlayNode(ClipNode node)
        {
            node = data.Resolve(node);
            if (node == null) { ShowTree(); return; }
            playing = node;
            SetMode(Mode.Playing);
            treeScreen.gameObject.SetActive(false);
            playScreen.gameObject.SetActive(true);
            RuntimeUI.ClearChildren(choiceBox);
            choiceActions.Clear();
            endLabel.gameObject.SetActive(false);
            skipButton.gameObject.SetActive(true);
            HideDialogue();
            captionLabel.text = node.IsRoot ? data.title : node.label;
            videoImage.enabled = false;

            if (!node.FileExists)
            {
                Toast($"Missing file: {node.clip}");
                AfterClip();
                return;
            }
            player.Stop();
            player.url = node.FullPath;
            player.Prepare();
        }

        private void OnPrepared(VideoPlayer vp)
        {
            if (mode != Mode.Playing || playing == null || vp.url != playing.FullPath) return;
            int w = (int)vp.width, h = (int)vp.height;
            if (w <= 0 || h <= 0) { w = 1920; h = 1080; }
            if (videoTexture == null || videoTexture.width != w || videoTexture.height != h)
            {
                if (videoTexture != null) videoTexture.Release();
                videoTexture = new RenderTexture(w, h, 0);
            }
            vp.targetTexture = videoTexture;
            videoImage.texture = videoTexture;
            videoFitter.aspectRatio = (float)w / h;
            videoImage.enabled = true;
            vp.Play();
        }

        private void OnClipEnded(VideoPlayer vp)
        {
            if (mode == Mode.Playing) AfterClip();
        }

        private void OnVideoError(VideoPlayer vp, string message)
        {
            if (mode != Mode.Playing || playing == null) return;
            Toast($"Couldn't play {Path.GetFileName(playing.clip)}: {message}");
            AfterClip();
        }

        private void Skip()
        {
            if (player.isPlaying) player.Pause();
            AfterClip();
        }

        // ---------- dialogue ----------

        /// <summary>Non-empty, trimmed lines of a clip's dialogue text.</summary>
        private static List<string> ParseLines(string dialogue)
        {
            var lines = new List<string>();
            if (string.IsNullOrEmpty(dialogue)) return lines;
            foreach (var raw in dialogue.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length > 0) lines.Add(line);
            }
            return lines;
        }

        /// <summary>"Maya: hey" -> ("Maya", "hey"). No short name before a colon -> narration.</summary>
        private static void SplitSpeaker(string line, out string speaker, out string text)
        {
            int colon = line.IndexOf(':');
            if (colon > 0 && colon <= 24 && colon + 1 < line.Length && char.IsWhiteSpace(line[colon + 1]))
            {
                speaker = line.Substring(0, colon).Trim();
                text = line.Substring(colon + 1).Trim();
                return;
            }
            speaker = null;
            text = line;
        }

        /// <summary>After a clip ends (or is skipped): its dialogue, if any, then its choices.</summary>
        private void AfterClip()
        {
            dialogueLines = ParseLines(playing.dialogue);
            if (dialogueLines.Count == 0)
            {
                ShowChoices();
                return;
            }
            SetMode(Mode.Dialogue);
            skipButton.gameObject.SetActive(false);
            dialogueIndex = 0;
            ShowDialogueLine();
        }

        private void ShowDialogueLine()
        {
            SplitSpeaker(dialogueLines[dialogueIndex], out string speaker, out string text);
            dialogueBox.alpha = 1f;
            dialogueNameBox.SetActive(!string.IsNullOrEmpty(speaker));
            dialogueName.text = speaker ?? "";
            dialogueIndicator.alpha = 0f;
            ShowPortrait(speaker);
            dialogueTyper.Play(text);
        }

        /// <summary>Shows the Character Creator character named like the speaker; narration keeps the last one.</summary>
        private void ShowPortrait(string speaker)
        {
            if (string.IsNullOrEmpty(speaker)) return;
            if (!cast.TryGetValue(speaker, out var character))
            {
                HidePortrait();
                return;
            }
            if (portraitName != speaker) portrait.Show(character);
            portraitName = speaker;
            portraitGroup.alpha = 1f;
        }

        private void HidePortrait()
        {
            portraitName = null;
            portraitGroup.alpha = 0f;
            portrait.Show(null);
        }

        private void HideDialogue()
        {
            dialogueTyper.Clear();
            dialogueBox.alpha = 0f;
            HidePortrait();
            RuntimeUI.Anchor(choiceBox, 0.26f, 0.08f, 0.74f, 0.58f);
        }

        // ---------- choices ----------

        private void ShowChoices()
        {
            SetMode(Mode.Choosing);
            skipButton.gameObject.SetActive(false);
            // Keep the last line of dialogue on screen; choices sit above it.
            if (dialogueBox.alpha > 0f)
            {
                dialogueIndicator.alpha = 0f;
                RuntimeUI.Anchor(choiceBox, 0.3f, 0.32f, 0.74f, 0.82f);
            }
            RuntimeUI.ClearChildren(choiceBox);
            choiceActions.Clear();

            var kids = data.Children(playing.id);
            if (kids.Count == 0)
            {
                endLabel.gameObject.SetActive(true);
                AddChoice("Play again from the start", PlayFromStart);
                AddChoice(playOnly && SceneNav.HasMenu ? "Back to the menu" : "Back to the tree", LeavePlayback);
                return;
            }
            foreach (var kid in kids)
            {
                var target = data.Resolve(kid);
                if (target == null) continue;
                AddChoice(kid.label, () => PlayNode(target));
            }
        }

        private void AddChoice(string text, System.Action action)
        {
            int n = choiceActions.Count + 1;
            choiceActions.Add(action);
            var b = RuntimeUI.MakeButton("Choice " + n, choiceBox, n <= 9 ? $"{n}.  {text}" : text, action, 32f,
                TextAlignmentOptions.MidlineLeft);
            RuntimeUI.Size(b, preferredHeight: 78f);
            StartCoroutine(FadeIn(b.gameObject.AddComponent<CanvasGroup>(), (n - 1) * 0.1f));
        }

        private static IEnumerator FadeIn(CanvasGroup g, float delay)
        {
            g.alpha = 0f;
            yield return new WaitForSeconds(delay);
            for (float t = 0f; t < 0.3f && g != null; t += Time.deltaTime)
            {
                g.alpha = t / 0.3f;
                yield return null;
            }
            if (g != null) g.alpha = 1f;
        }
    }
}
