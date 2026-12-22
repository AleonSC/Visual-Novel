using System.Collections;
using System.Collections.Generic;
using NightShift.Anthology;
using NightShift.Characters;
using NightShift.Core;
using NightShift.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.Video;

namespace NightShift.ClipTree
{
    /// <summary>
    /// The custom scenario. Each story is a tree of video clips: import clips (they're copied into the
    /// game's clip library), arrange them as branches from a start clip, add dialogue, link choices back
    /// to clips already in the tree, and play it. Builds its own UI. Split across partial files:
    /// this one (startup, input, stories), .Tree (editing), .Play (playback), .UI (layout).
    /// </summary>
    public partial class ClipTreeGame : MonoBehaviour
    {
        private enum Mode { Tree, Browsing, Stories, Busy, Playing, Dialogue, Choosing }

        private ClipTreeData data;
        private Mode mode;
        private int modeFrame = -1; // input is ignored on the frame the mode changed (the click that changed it)
        private bool inputWasFocused;
        private bool playOnly; // opened from the main menu's "Play" entry: leaving playback returns to the menu

        // shared UI
        private TMP_Text toastLabel;
        private Coroutine toastRoutine;
        private GameObject busyOverlay;
        private TMP_Text busyLabel;

        // stories panel
        private GameObject storiesOverlay;
        private RectTransform storiesList;
        private TMP_InputField titleInput;
        private string deleteArmedId;
        private float deleteArmedUntil;

        private void Awake()
        {
            RuntimeUI.EnsureCameraAndEventSystem();

            var story = ClipTreeStore.Load(ClipTreeLaunch.TreeId) ?? ClipTreeStore.Load(ClipTreeStore.LastOpened);
            if (story == null)
            {
                var all = ClipTreeStore.LoadAll();
                story = all.Count > 0 ? all[0] : ClipTreeStore.Create("My first story");
            }
            playOnly = ClipTreeLaunch.PlayOnStart && story.Root != null;
            ClipTreeLaunch.TreeId = null;
            ClipTreeLaunch.PlayOnStart = false;

            SetUpPlayer();
            BuildUI();
            OpenStory(story);
            ShowTree();
            if (playOnly) PlayFromStart();
        }

        private void OnDestroy()
        {
            if (videoTexture != null) videoTexture.Release();
        }

        private void Save() => ClipTreeStore.Save(data);

        // =================================================================
        // Input
        // =================================================================

        private void SetMode(Mode m)
        {
            mode = m;
            modeFrame = Time.frameCount;
        }

        private void Update()
        {
            if (Time.frameCount == modeFrame) return;
            switch (mode)
            {
                case Mode.Tree:
                    if (VNInput.BackKey && !inputWasFocused)
                    {
                        if (IsLinking) CancelLink();
                        else SceneNav.ToMenu();
                    }
                    break;
                case Mode.Browsing:
                    if (VNInput.BackKey && !inputWasFocused) CloseBrowser();
                    else if (!browser.IsOpen) SetMode(Mode.Tree); // closed by its own buttons
                    break;
                case Mode.Stories:
                    if (VNInput.BackKey && !inputWasFocused) CloseStories();
                    break;
                case Mode.Playing:
                    if (VNInput.BackKey) LeavePlayback();
                    else if (AdvancePressed) Skip();
                    break;
                case Mode.Dialogue:
                    dialogueIndicator.alpha = dialogueTyper.IsTyping ? 0f : 1f;
                    if (VNInput.BackKey) LeavePlayback();
                    else if (AdvancePressed)
                    {
                        if (dialogueTyper.IsTyping) dialogueTyper.Complete();
                        else if (++dialogueIndex < dialogueLines.Count) ShowDialogueLine();
                        else ShowChoices();
                    }
                    break;
                case Mode.Choosing:
                    if (VNInput.BackKey) LeavePlayback();
                    else
                    {
                        int key = VNInput.ChoiceKey();
                        if (key >= 0 && key < choiceActions.Count) choiceActions[key]();
                    }
                    break;
            }
        }

        private static bool AdvancePressed =>
            VNInput.AdvanceKey || (VNInput.PointerClicked && !VNInput.PointerOverInteractable());

        private void LateUpdate()
        {
            // Esc first leaves a text field; only the next Esc should leave the screen.
            var es = EventSystem.current;
            var sel = es != null ? es.currentSelectedGameObject : null;
            var field = sel != null ? sel.GetComponent<TMP_InputField>() : null;
            inputWasFocused = field != null && field.isFocused;
        }

        // =================================================================
        // Stories (several trees)
        // =================================================================

        private void OpenStory(ClipTreeData story)
        {
            data = story;
            ClipTreeStore.LastOpened = story.id;
            CancelLink();
            var root = data.Root;
            selectedId = root != null ? root.id : -1;
            titleInput.SetTextWithoutNotify(data.title);
            Refresh();
        }

        private void RenameStory(string text)
        {
            text = text.Trim();
            data.title = string.IsNullOrEmpty(text) ? "Untitled story" : text;
            titleInput.SetTextWithoutNotify(data.title);
            Save();
        }

        private void OpenStories()
        {
            if (IsLinking) CancelLink();
            SetMode(Mode.Stories);
            deleteArmedId = null;
            storiesOverlay.SetActive(true);
            storiesOverlay.transform.SetAsLastSibling();
            RebuildStoriesList();
        }

        private void CloseStories()
        {
            storiesOverlay.SetActive(false);
            SetMode(Mode.Tree);
        }

        private void RebuildStoriesList()
        {
            RuntimeUI.ClearChildren(storiesList);
            foreach (var story in ClipTreeStore.LoadAll())
            {
                var s = story;
                bool isOpen = s.id == data.id;
                var row = RuntimeUI.MakeRect("Story", storiesList);
                RuntimeUI.HorizontalLayout(row, 0, 10f);
                RuntimeUI.Size(row, preferredHeight: 64f);

                int clips = s.ClipCount;
                var open = RuntimeUI.MakeButton("Open", row,
                    $"<b>{s.title}</b>   <size=75%><alpha=#99>{clips} clip{(clips == 1 ? "" : "s")}{(isOpen ? "  -  open now" : "")}",
                    () => { OpenStory(s); CloseStories(); }, 26f, TextAlignmentOptions.MidlineLeft);
                RuntimeUI.Size(open, flexibleWidth: 1f);
                if (isOpen) open.GetComponent<Image>().color = SelectedColor;

                var play = RuntimeUI.MakeButton("Play", row, "Play", () =>
                {
                    OpenStory(s);
                    CloseStories();
                    PlayFromStart();
                }, 22f);
                play.interactable = s.Root != null;
                RuntimeUI.Size(play, preferredWidth: 110f);

                bool armed = deleteArmedId == s.id && Time.unscaledTime < deleteArmedUntil;
                var del = RuntimeUI.MakeButton("Delete", row, armed ? "Sure?" : "Delete", () => DeleteStory(s), 22f);
                del.GetComponent<Image>().color = new Color(0.4f, 0.14f, 0.14f, 0.96f);
                RuntimeUI.Size(del, preferredWidth: 120f);
            }
        }

        private void NewStory()
        {
            int n = ClipTreeStore.LoadAll().Count + 1;
            OpenStory(ClipTreeStore.Create($"Story {n}"));
            CloseStories();
            Toast("New story. Rename it at the top, then import some clips.");
        }

        private void DeleteStory(ClipTreeData story)
        {
            if (deleteArmedId != story.id || Time.unscaledTime > deleteArmedUntil)
            {
                deleteArmedId = story.id;
                deleteArmedUntil = Time.unscaledTime + 3f;
                RebuildStoriesList();
                return;
            }
            deleteArmedId = null;
            ClipTreeStore.Delete(story.id);
            if (story.id == data.id)
            {
                var rest = ClipTreeStore.LoadAll();
                OpenStory(rest.Count > 0 ? rest[0] : ClipTreeStore.Create("My first story"));
            }
            RebuildStoriesList();
            Toast($"Deleted \"{story.title}\". Its clips stay in the clip library.");
        }

        // =================================================================
        // Toast
        // =================================================================

        private void Toast(string message, float seconds = 2.6f)
        {
            if (toastRoutine != null) StopCoroutine(toastRoutine);
            toastRoutine = StartCoroutine(ToastRoutine(message, seconds));
        }

        private IEnumerator ToastRoutine(string message, float seconds)
        {
            toastLabel.text = message;
            toastLabel.alpha = 1f;
            yield return new WaitForSeconds(seconds);
            for (float t = 0f; t < 0.6f; t += Time.deltaTime)
            {
                toastLabel.alpha = 1f - t / 0.6f;
                yield return null;
            }
            toastLabel.alpha = 0f;
        }
    }
}
