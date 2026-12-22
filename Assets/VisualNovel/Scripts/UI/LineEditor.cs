using NightShift.Core;
using NightShift.Dialogue;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NightShift.UI
{
    /// <summary>
    /// In-game editor for the line on screen: press F2 (or "Edit line"), rewrite the text, Save.
    /// Edits are kept per story (see LineEdits) and used every time that line plays. Builds its own UI.
    /// </summary>
    public class LineEditor : MonoBehaviour
    {
        private static int closedFrame = -1;

        /// <summary>True while the editor is open (and on the frame it closes), so other input ignores keys typed into it.</summary>
        public static bool BlocksInput => Open || Time.frameCount == closedFrame;
        private static bool Open;

        private DialogueRunner runner;
        private GameObject panel;
        private Button editButton;
        private TMP_Text title, original;
        private TMP_InputField input;
        private Button resetButton;
        private string key = "";

        public void Init(DialogueRunner owner) => runner = owner;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Open = false; closedFrame = -1; }

        private void OnDestroy() { if (Open) { Open = false; closedFrame = Time.frameCount; } }

        private void Start()
        {
            var canvas = RuntimeUI.MakeCanvas("Line Editor", 40);
            canvas.transform.SetParent(transform, false);

            // Button next to Save / Load / Menu in the top-right corner.
            editButton = RuntimeUI.MakeButton("Edit Line Button", canvas.transform, "Edit line  F2", Show, 22f);
            var brt = (RectTransform)editButton.transform;
            brt.anchorMin = brt.anchorMax = brt.pivot = new Vector2(1f, 1f);
            brt.sizeDelta = new Vector2(170f, 46f);
            brt.anchoredPosition = new Vector2(-490f, -40f);

            var dim = RuntimeUI.MakeImage("Editor", canvas.transform, new Color(0f, 0f, 0f, 0.6f), true);
            RuntimeUI.Stretch(dim.rectTransform);
            panel = dim.gameObject;

            var box = RuntimeUI.MakeImage("Panel", dim.transform, RuntimeUI.PanelColor, true);
            RuntimeUI.Anchor(box.rectTransform, 0.2f, 0.22f, 0.8f, 0.8f);
            RuntimeUI.VerticalLayout(box, 28, 14);

            title = RuntimeUI.MakeText("Title", box.transform, "Edit line", 30);
            title.color = RuntimeUI.Accent;
            RuntimeUI.Size(title, -1f, 40f);
            input = RuntimeUI.MakeInput("Text", box.transform, "What should be said here?", 28f, multiline: true);
            RuntimeUI.Size(input, -1f, 220f, flexibleHeight: 1f);
            original = RuntimeUI.MakeText("Original", box.transform, "", 20, TextAlignmentOptions.TopLeft);
            original.color = RuntimeUI.Dim;
            original.enableWordWrapping = true;
            RuntimeUI.Size(original, -1f, 70f);

            var row = RuntimeUI.MakeRect("Buttons", box.transform);
            RuntimeUI.HorizontalLayout(row, 0, 14);
            RuntimeUI.Size(row, -1f, 56f);
            var save = RuntimeUI.MakeButton("Save", row, "Save", Save);
            save.GetComponent<Image>().color = new Color(0.35f, 0.24f, 0.14f, 0.98f);
            resetButton = RuntimeUI.MakeButton("Reset", row, "Back to original", ResetLine);
            RuntimeUI.MakeButton("Cancel", row, "Cancel  Esc", Hide);
            foreach (Transform b in row) RuntimeUI.Size(b.GetComponent<Image>(), -1f, 56f, flexibleWidth: 1f);

            panel.SetActive(false);
        }

        private void Update()
        {
            if (editButton) editButton.interactable = runner && runner.CanEditLine;
            if (Open)
            {
                if (VNInput.BackKey) Hide();
                return;
            }
            if (VNInput.EditKey && !BlocksInput) Show();
        }

        private void Show()
        {
            if (!runner || !runner.CanEditLine || Open) return;
            key = runner.CurrentEditKey;
            title.text = "Edit line  -  " + runner.CurrentSpeakerName;
            bool edited = runner.CurrentLineIsEdited;
            original.text = edited ? "Original:  " + runner.CurrentOriginalText : "Your version replaces this line every time it plays.";
            resetButton.interactable = edited;
            input.text = runner.CurrentShownText;
            panel.SetActive(true);
            Open = true;
            input.ActivateInputField();
        }

        private void Hide()
        {
            if (!Open) return;
            panel.SetActive(false);
            Open = false;
            closedFrame = Time.frameCount;
            VNInput.ClearSelection();
        }

        private void Save()
        {
            runner.EditCurrentLine(input.text);
            Hide();
        }

        private void ResetLine()
        {
            runner.EditCurrentLine(null);
            Hide();
        }
    }
}
