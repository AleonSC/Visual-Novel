using System;
using System.Collections;
using NightShift.Anthology;
using NightShift.Core;
using NightShift.Save;
using NightShift.Stage;
using NightShift.UI;
using UnityEngine;

namespace NightShift.Dialogue
{
    /// <summary>
    /// Plays a DialogueStory: runs each line's stage commands, types the text,
    /// waits for click/space (or a choice), applies closeness, and follows the flow to an ending.
    /// Also the entry point for save/load.
    /// </summary>
    public class DialogueRunner : MonoBehaviour
    {
        [SerializeField] private DialogueStory story;
        [SerializeField] private StageDirector director;
        [SerializeField] private Affinity affinity;
        [SerializeField] private DialogueBoxUI dialogueBox;
        [SerializeField] private ChoicePanel choicePanel;
        [SerializeField] private bool autoStart = true;
        [SerializeField] private int saveSlot = 0;
        [Tooltip("After the ending card, a click returns to the anthology menu (if there is one) instead of replaying.")]
        [SerializeField] private bool returnToMenuOnEnd = true;

        private Coroutine playing;
        private string shownText = "", originalText = "", editKey = "";
        private bool advanceQueued;
        private DialogueChoice picked;

        public DialogueLine CurrentLine { get; private set; }
        /// <summary>False while stage commands are mid-transition or the ending card is up.</summary>
        public bool CanSave { get; private set; }

        public event Action<DialogueLine> LineStarted;
        public event Action<string> StoryEnded;

        private void Start()
        {
            if (choicePanel) choicePanel.Hide();
            gameObject.AddComponent<LineEditor>().Init(this);
            if (autoStart) Begin();
        }

        public void Begin()
        {
#if UNITY_EDITOR
            if (story == null) story = FindStoryInProject();
#endif
            if (story == null || story.startLine == null)
            {
                Debug.LogError("[Dialogue] No story / start line assigned. Select the 'Visual Novel' object and set " +
                               "Story to Story/NightShift.asset, or re-run Tools > Visual Novel > Build All Scenes.", this);
                return;
            }
            StopPlaying();
            affinity.ResetValue();
            director.ResetStage();
            playing = StartCoroutine(Play(story.startLine, true));
        }

#if UNITY_EDITOR
        /// <summary>Editor-only safety net: if the Story reference was lost, use the first story asset in the project.</summary>
        private DialogueStory FindStoryInProject()
        {
            foreach (var guid in UnityEditor.AssetDatabase.FindAssets("t:DialogueStory"))
            {
                var found = UnityEditor.AssetDatabase.LoadAssetAtPath<DialogueStory>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid));
                if (found != null && found.startLine != null)
                {
                    Debug.LogWarning($"[Dialogue] Story field was empty; using '{found.name}' for this session. " +
                                     "Assign it on the 'Visual Novel' object to make this permanent.", this);
                    return found;
                }
            }
            return null;
        }
#endif

        private void Update()
        {
            if (LineEditor.BlocksInput) return;
            if (VNInput.AdvanceKey || (VNInput.PointerClicked && !VNInput.PointerOverInteractable()))
                advanceQueued = true;
        }

        private bool ConsumeAdvance()
        {
            bool a = advanceQueued;
            advanceQueued = false;
            return a;
        }

        private IEnumerator Play(DialogueLine line, bool runCommands)
        {
            while (line != null)
            {
                CurrentLine = line;
                CanSave = false;

                if (runCommands) yield return RunCommands(line);
                runCommands = true;

                // Speaker presentation
                var speaker = director.GetCharacter(line.speaker);
                if (speaker != null && !string.IsNullOrEmpty(line.expression)) speaker.SetExpression(line.expression);
                director.SetActiveSpeaker(line.speaker);
                if (line.IsNarration) dialogueBox.SetNarration();
                else if (speaker != null) dialogueBox.SetSpeaker(speaker.displayName, speaker.nameColor);
                else dialogueBox.SetSpeaker(line.speaker, Color.white);

                CanSave = true;
                LineStarted?.Invoke(line);

                string text = line.ResolveText(affinity.Closeness);
                editKey = LineEdits.Key(line.id, line.ResolveVariant(affinity.Closeness));
                originalText = text;
                if (LineEdits.TryGet(story.storyId, editKey, out var mine)) text = mine;
                shownText = text;
                DialogueLine next;

                if (string.IsNullOrEmpty(text) && line.choices.Count == 0)
                {
                    next = line.ResolveNext(affinity.Closeness); // pure staging line
                }
                else
                {
                    dialogueBox.SetVisible(true);
                    dialogueBox.Typewriter.Play(text);
                    advanceQueued = false;
                    while (dialogueBox.Typewriter.IsTyping)
                    {
                        if (ConsumeAdvance()) dialogueBox.Typewriter.Complete();
                        yield return null;
                    }

                    var choices = line.AvailableChoices(affinity.Closeness);
                    if (choices.Count > 0)
                    {
                        picked = null;
                        choicePanel.Show(choices, c => picked = c);
                        while (picked == null) yield return null;
                        affinity.Add(picked.closenessDelta);
                        next = picked.next;
                        advanceQueued = false;
                    }
                    else
                    {
                        dialogueBox.ShowIndicator(true);
                        while (!ConsumeAdvance()) yield return null;
                        dialogueBox.ShowIndicator(false);
                        next = line.ResolveNext(affinity.Closeness);
                    }
                }

                if (next == null)
                {
                    yield return Ending(line);
                    yield break;
                }
                line = next;
            }
        }

        private IEnumerator RunCommands(DialogueLine line)
        {
            bool hidBox = false;
            foreach (var cmd in line.commands)
            {
                if (cmd.type == StageCommandType.Closeness)
                {
                    if (int.TryParse(cmd.value, out int delta)) affinity.Add(delta);
                    continue;
                }
                if (director.IsBlocking(cmd) && !hidBox)
                {
                    dialogueBox.Typewriter.Clear();
                    dialogueBox.SetVisible(false);
                    hidBox = true;
                }
                var routine = director.Execute(cmd);
                if (routine != null) yield return routine;
            }
        }

        private IEnumerator Ending(DialogueLine last)
        {
            CanSave = false;
            string title = string.IsNullOrEmpty(last.endingTitle) ? "The End" : last.endingTitle;
            StoryEnded?.Invoke(title);
            dialogueBox.SetVisible(false, 0.8f);
            director.SetActiveSpeaker(null);
            yield return director.Fader.FadeTo(1f, 2.5f);
            yield return director.Fader.ShowTitle(title);
            yield return new WaitForSeconds(1f);
            advanceQueued = false;
            while (!ConsumeAdvance()) yield return null; // click to continue
            if (returnToMenuOnEnd && SceneNav.ToMenu()) yield break;
            Begin();
        }

        // ---------- line editing (F2) ----------

        /// <summary>A line with text is on screen (not mid-transition, not the ending card).</summary>
        public bool CanEditLine => CanSave && CurrentLine != null && !string.IsNullOrEmpty(originalText) && dialogueBox.IsShown;
        public string CurrentEditKey => editKey;
        public string CurrentShownText => shownText;
        public string CurrentOriginalText => originalText;
        public bool CurrentLineIsEdited => LineEdits.TryGet(story.storyId, editKey, out _);
        public string CurrentSpeakerName
        {
            get
            {
                if (CurrentLine == null || CurrentLine.IsNarration) return "Narration";
                var c = director.GetCharacter(CurrentLine.speaker);
                return c != null ? c.displayName : CurrentLine.speaker;
            }
        }

        /// <summary>Saves your version of the line on screen (null = back to the original) and shows it now.</summary>
        public void EditCurrentLine(string text)
        {
            if (CurrentLine == null || string.IsNullOrEmpty(editKey)) return;
            if (text == null || text.Trim() == originalText.Trim()) LineEdits.Remove(story.storyId, editKey);
            else LineEdits.Set(story.storyId, editKey, text);
            shownText = text ?? originalText;
            if (text != null && text.Trim() == originalText.Trim()) shownText = originalText;
            dialogueBox.Typewriter.Play(shownText);
            dialogueBox.Typewriter.Complete();
        }

        // ---------- save / load ----------

        public bool SaveGame()
        {
            if (!CanSave || CurrentLine == null) return false;
            SaveSystem.Write(new SaveData
            {
                storyId = story.storyId,
                lineId = CurrentLine.id,
                closeness = affinity.Closeness,
                stage = director.Capture()
            }, saveSlot);
            return true;
        }

        public bool LoadGame()
        {
            var data = SaveSystem.Read(saveSlot);
            if (data == null || (!string.IsNullOrEmpty(data.storyId) && data.storyId != story.storyId)) return false; // another story's save
            var line = story.Find(data.lineId);
            if (line == null)
            {
                Debug.LogWarning($"[Dialogue] Save points at unknown line '{data.lineId}'. Did the story change?");
                return false;
            }
            StopPlaying();
            affinity.Set(data.closeness);
            director.Apply(data.stage);
            dialogueBox.SetVisible(true, 0f);
            playing = StartCoroutine(Play(line, false)); // stage already restored: don't re-run commands
            return true;
        }

        private void StopPlaying()
        {
            if (playing != null) StopCoroutine(playing);
            StopAllCoroutines(); // includes nested command routines started by this runner
            playing = null;
            picked = null;
            if (choicePanel) choicePanel.Hide();
            dialogueBox.ShowIndicator(false);
            dialogueBox.Typewriter.Clear();
        }
    }
}
