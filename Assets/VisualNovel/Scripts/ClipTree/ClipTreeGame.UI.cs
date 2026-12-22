using NightShift.Anthology;
using NightShift.Characters;
using NightShift.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NightShift.ClipTree
{
    /// <summary>Builds every screen and panel of the Clip Tree scene.</summary>
    public partial class ClipTreeGame
    {
        private void BuildUI()
        {
            var canvas = RuntimeUI.MakeCanvas("Clip Tree Canvas", 0);
            BuildTreeScreen(canvas.transform);
            BuildPlayScreen(canvas.transform);
            browser = FolderBrowser.Create(canvas.transform);
            BuildStoriesPanel(canvas.transform);
            BuildBusyOverlay(canvas.transform);

            var overlay = RuntimeUI.MakeCanvas("Toast Canvas", 100);
            toastLabel = RuntimeUI.MakeText("Toast", overlay.transform, "", 28, TextAlignmentOptions.Center);
            RuntimeUI.Anchor(toastLabel.rectTransform, 0.1f, 0.88f, 0.9f, 0.94f);
            toastLabel.color = new Color(1f, 0.85f, 0.7f);
            toastLabel.alpha = 0f;
        }

        // ---------- tree screen ----------

        private void BuildTreeScreen(Transform parent)
        {
            treeScreen = RuntimeUI.MakeRect("Tree Screen", parent);
            RuntimeUI.Stretch(treeScreen);
            RuntimeUI.Stretch(RuntimeUI.MakeImage("Background", treeScreen, RuntimeUI.Backdrop).rectTransform);

            // top bar
            var bar = RuntimeUI.MakeRect("Top Bar", treeScreen);
            bar.anchorMin = new Vector2(0f, 1f);
            bar.anchorMax = new Vector2(1f, 1f);
            bar.pivot = new Vector2(0.5f, 1f);
            bar.sizeDelta = new Vector2(0f, 96f);
            bar.anchoredPosition = Vector2.zero;
            RuntimeUI.HorizontalLayout(bar, 20, 12f);
            RuntimeUI.Size(RuntimeUI.MakeButton("Menu", bar, "< Menu  (Esc)", () => SceneNav.ToMenu(), 24f), preferredWidth: 180f);
            titleInput = RuntimeUI.MakeInput("Story Title", bar, "Story title", 28f);
            titleInput.onEndEdit.AddListener(RenameStory);
            titleInput.textComponent.fontStyle = FontStyles.Bold;
            RuntimeUI.Size(titleInput, preferredWidth: 340f);
            RuntimeUI.Size(RuntimeUI.MakeButton("Stories", bar, "Stories...", OpenStories, 24f), preferredWidth: 160f);
            RuntimeUI.Size(RuntimeUI.MakeButton("Import", bar, "Import folder...", OpenBrowser, 24f), preferredWidth: 220f);
            if (NativeFileDialog.IsAvailable)
                RuntimeUI.Size(RuntimeUI.MakeButton("Pick Files", bar, "Pick files...", PickFiles, 24f), preferredWidth: 180f);
            var play = RuntimeUI.MakeButton("Play", bar, "Play from start", PlayFromStart, 24f);
            play.GetComponent<Image>().color = new Color(0.55f, 0.33f, 0.16f, 1f);
            RuntimeUI.Size(play, preferredWidth: 220f);
            statusLabel = RuntimeUI.MakeText("Status", bar, "", 22, TextAlignmentOptions.MidlineRight);
            statusLabel.color = RuntimeUI.Dim;
            RuntimeUI.Size(statusLabel, flexibleWidth: 1f);

            // tree
            treeScroll = RuntimeUI.MakeScroll("Tree", treeScreen, out treeContent, false, true);
            RuntimeUI.Anchor((RectTransform)treeScroll.transform, 0f, 0f, 0.7f, 1f, 24f, 24f, 12f, 104f);
            emptyHint = RuntimeUI.MakeText("Empty Hint", treeScroll.transform,
                "No clips yet.\n\nClick <b>Import folder...</b> or <b>Pick files...</b> to add videos.\n" +
                "<alpha=#99>They're copied into the game, so you can move or delete the originals.\n" +
                "The first clip becomes the start; the others become the choices shown when it ends.\n" +
                "Then select any clip and add more clips to branch further.",
                28, TextAlignmentOptions.Center);
            RuntimeUI.Stretch(emptyHint.rectTransform, 60f, 60f, 60f, 60f);

            var bannerBg = RuntimeUI.MakeImage("Link Banner", treeScroll.transform, new Color(0.13f, 0.22f, 0.3f, 0.95f));
            RuntimeUI.Anchor(bannerBg.rectTransform, 0f, 1f, 1f, 1f);
            bannerBg.rectTransform.pivot = new Vector2(0.5f, 1f);
            bannerBg.rectTransform.sizeDelta = new Vector2(0f, 56f);
            var bannerText = RuntimeUI.MakeText("Text", bannerBg.transform,
                "Click the clip this choice should jump to.  <alpha=#99>Esc cancels.", 24, TextAlignmentOptions.Center);
            RuntimeUI.Stretch(bannerText.rectTransform);
            linkBanner = bannerBg.gameObject;
            linkBanner.SetActive(false);

            BuildSidebar();
        }

        private void BuildSidebar()
        {
            var side = RuntimeUI.MakeImage("Sidebar", treeScreen, RuntimeUI.PanelColor, true);
            RuntimeUI.Anchor(side.rectTransform, 0.7f, 0f, 1f, 1f, 12f, 24f, 24f, 104f);
            RuntimeUI.VerticalLayout(side, 22, 8f);

            Header(side.transform, "SELECTED");
            selectedTitle = RuntimeUI.MakeText("Selected Title", side.transform, "", 30);
            selectedTitle.fontStyle = FontStyles.Bold;
            selectedTitle.overflowMode = TextOverflowModes.Ellipsis;
            RuntimeUI.Size(selectedTitle, preferredHeight: 40f);
            selectedFile = RuntimeUI.MakeText("Selected File", side.transform, "", 18);
            selectedFile.color = RuntimeUI.Dim;
            selectedFile.overflowMode = TextOverflowModes.Ellipsis;
            RuntimeUI.Size(selectedFile, preferredHeight: 26f);
            labelCaption = RuntimeUI.MakeText("Label Caption", side.transform, "", 20);
            RuntimeUI.Size(labelCaption, preferredHeight: 28f);
            labelInput = RuntimeUI.MakeInput("Choice Text", side.transform, "Choice text", 24f);
            labelInput.onEndEdit.AddListener(RenameSelected);
            RuntimeUI.Size(labelInput, preferredHeight: 50f);

            var dialogueCaption = RuntimeUI.MakeText("Dialogue Caption", side.transform,
                "Dialogue after this clip, before its choices.\n<alpha=#88>One box per line.  \"Name: text\" adds a speaker.", 18);
            RuntimeUI.Size(dialogueCaption, preferredHeight: 46f);
            dialogueInput = RuntimeUI.MakeInput("Dialogue", side.transform,
                "Maya: You came back.\nDana: I always do.\nThe rain picks up.", 22f, true);
            dialogueInput.onEndEdit.AddListener(SetDialogue);
            RuntimeUI.Size(dialogueInput, preferredHeight: 130f);

            var actions = RuntimeUI.MakeRect("Actions", side.transform);
            RuntimeUI.HorizontalLayout(actions, 0, 10f).childForceExpandWidth = true;
            RuntimeUI.Size(actions, preferredHeight: 50f);
            playHereButton = RuntimeUI.MakeButton("Play Here", actions, "Play from here", PlayFromSelected, 22f);
            removeButton = RuntimeUI.MakeButton("Remove", actions, "Remove branch", RemoveSelected, 22f);
            linkButton = RuntimeUI.MakeButton("Link", side.transform, "Link to a clip already in the tree...", ToggleLink, 21f);
            linkButton.GetComponent<Image>().color = LinkColor;
            RuntimeUI.Size(linkButton, preferredHeight: 48f);

            var spacer = RuntimeUI.MakeRect("Spacer", side.transform);
            RuntimeUI.Size(spacer, preferredHeight: 6f);
            Header(side.transform, "CLIP POOL");
            var poolHint = RuntimeUI.MakeText("Pool Hint", side.transform,
                "Click a clip to add it as a choice after the selected clip. Clips can be reused.", 18);
            poolHint.color = RuntimeUI.Dim;
            RuntimeUI.Size(poolHint, preferredHeight: 46f);
            var poolScroll = RuntimeUI.MakeScroll("Pool", side.transform, out poolContent, true);
            RuntimeUI.Size(poolScroll, flexibleHeight: 1f);
            var tidy = RuntimeUI.MakeButton("Tidy Pool", side.transform, "Remove unused clips from pool", TidyPool, 20f);
            RuntimeUI.Size(tidy, preferredHeight: 42f);
        }

        private static TMP_Text Header(Transform parent, string text)
        {
            var t = RuntimeUI.MakeText("Header", parent, text, 22);
            t.color = RuntimeUI.Accent;
            t.characterSpacing = 6f;
            RuntimeUI.Size(t, preferredHeight: 28f);
            return t;
        }

        // ---------- play screen ----------

        private void BuildPlayScreen(Transform parent)
        {
            playScreen = RuntimeUI.MakeRect("Play Screen", parent);
            RuntimeUI.Stretch(playScreen);
            RuntimeUI.Stretch(RuntimeUI.MakeImage("Black", playScreen, Color.black).rectTransform);

            var videoGo = new GameObject("Video", typeof(RectTransform), typeof(RawImage));
            videoGo.transform.SetParent(playScreen, false);
            videoImage = videoGo.GetComponent<RawImage>();
            videoImage.raycastTarget = false;
            RuntimeUI.Stretch(videoImage.rectTransform);
            videoFitter = videoGo.AddComponent<AspectRatioFitter>();
            videoFitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            videoFitter.aspectRatio = 16f / 9f;

            captionLabel = RuntimeUI.MakeText("Caption", playScreen, "", 28, TextAlignmentOptions.TopLeft);
            RuntimeUI.Anchor(captionLabel.rectTransform, 0f, 0.9f, 0.6f, 1f, 36f, 0f, 0f, 28f);
            captionLabel.color = new Color(1f, 1f, 1f, 0.7f);

            var hud = RuntimeUI.MakeRect("Play HUD", playScreen);
            hud.anchorMin = hud.anchorMax = hud.pivot = new Vector2(1f, 1f);
            hud.sizeDelta = new Vector2(560f, 60f);
            hud.anchoredPosition = new Vector2(-24f, -24f);
            var hl = RuntimeUI.HorizontalLayout(hud, 0, 10f, TextAnchor.MiddleRight);
            hl.childForceExpandWidth = false;
            skipButton = RuntimeUI.MakeButton("Skip", hud, "Skip  (Space)", Skip, 22f);
            RuntimeUI.Size(skipButton, preferredWidth: 200f);
            backButton = RuntimeUI.MakeButton("Back", hud, "Back to tree  (Esc)", LeavePlayback, 22f);
            RuntimeUI.Size(backButton, preferredWidth: 260f);

            endLabel = RuntimeUI.MakeText("The End", playScreen, "THE END", 72, TextAlignmentOptions.Center);
            RuntimeUI.Anchor(endLabel.rectTransform, 0f, 0.6f, 1f, 0.75f);
            endLabel.color = new Color(0.95f, 0.85f, 0.75f);
            endLabel.characterSpacing = 10f;

            var portraitArea = RuntimeUI.MakeRect("Portrait", playScreen);
            RuntimeUI.Anchor(portraitArea, 0.03f, 0.27f, 0.25f, 0.92f);
            portraitGroup = portraitArea.gameObject.AddComponent<CanvasGroup>();
            portraitGroup.alpha = 0f;
            portraitGroup.blocksRaycasts = false;
            portrait = CharacterRenderer.Create(portraitArea);

            BuildDialogueBox(playScreen);

            choiceBox = RuntimeUI.MakeRect("Choices", playScreen);
            RuntimeUI.Anchor(choiceBox, 0.26f, 0.08f, 0.74f, 0.58f);
            RuntimeUI.VerticalLayout(choiceBox, 0, 14f, TextAnchor.LowerCenter);

            playScreen.gameObject.SetActive(false);
        }

        private void BuildDialogueBox(Transform parent)
        {
            var box = RuntimeUI.MakeImage("Dialogue Box", parent, new Color(0.03f, 0.035f, 0.05f, 0.88f));
            RuntimeUI.Anchor(box.rectTransform, 0.08f, 0.03f, 0.92f, 0.28f);
            dialogueBox = box.gameObject.AddComponent<CanvasGroup>();
            dialogueBox.alpha = 0f;
            dialogueBox.blocksRaycasts = false;

            var nameBox = RuntimeUI.MakeImage("Name Box", box.transform, new Color(0.09f, 0.09f, 0.12f, 0.96f));
            var nrt = nameBox.rectTransform;
            nrt.anchorMin = nrt.anchorMax = new Vector2(0f, 1f);
            nrt.pivot = new Vector2(0f, 0.5f);
            nrt.sizeDelta = new Vector2(300f, 62f);
            nrt.anchoredPosition = new Vector2(40f, 0f);
            dialogueNameBox = nameBox.gameObject;
            dialogueName = RuntimeUI.MakeText("Name", nameBox.transform, "", 32);
            RuntimeUI.Stretch(dialogueName.rectTransform, 24f, 0f, 12f, 0f);
            dialogueName.fontStyle = FontStyles.Bold;
            dialogueName.color = new Color(1f, 0.78f, 0.6f);

            var body = RuntimeUI.MakeText("Body", box.transform, "", 36, TextAlignmentOptions.TopLeft);
            RuntimeUI.Stretch(body.rectTransform, 60f, 36f, 70f, 52f);
            body.lineSpacing = 12f;
            dialogueTyper = body.gameObject.AddComponent<TypewriterText>();

            var indicator = RuntimeUI.MakeImage("Continue Indicator", box.transform, RuntimeUI.Accent);
            var irt = indicator.rectTransform;
            irt.anchorMin = irt.anchorMax = new Vector2(1f, 0f);
            irt.sizeDelta = new Vector2(16f, 16f);
            irt.anchoredPosition = new Vector2(-40f, 34f);
            irt.localRotation = Quaternion.Euler(0f, 0f, 45f);
            dialogueIndicator = indicator.gameObject.AddComponent<CanvasGroup>();
            dialogueIndicator.alpha = 0f;
        }

        // ---------- overlays ----------

        private void BuildStoriesPanel(Transform parent)
        {
            var shade = RuntimeUI.MakeImage("Stories", parent, new Color(0f, 0f, 0f, 0.75f), true);
            RuntimeUI.Stretch(shade.rectTransform);
            storiesOverlay = shade.gameObject;

            var panel = RuntimeUI.MakeImage("Panel", shade.transform, RuntimeUI.PanelColor, true);
            RuntimeUI.Anchor(panel.rectTransform, 0.22f, 0.12f, 0.78f, 0.88f);
            RuntimeUI.VerticalLayout(panel, 30, 14f);

            var title = RuntimeUI.MakeText("Title", panel.transform, "Your stories", 38);
            title.fontStyle = FontStyles.Bold;
            RuntimeUI.Size(title, preferredHeight: 54f);
            var hint = RuntimeUI.MakeText("Hint", panel.transform,
                "Each story is its own tree. They all share the clip library, and each shows up on the main menu.", 20);
            hint.color = RuntimeUI.Dim;
            RuntimeUI.Size(hint, preferredHeight: 30f);

            var scroll = RuntimeUI.MakeScroll("List", panel.transform, out storiesList, true);
            RuntimeUI.Size(scroll, flexibleHeight: 1f);

            var bottom = RuntimeUI.MakeRect("Buttons", panel.transform);
            var bl = RuntimeUI.HorizontalLayout(bottom, 0, 14f, TextAnchor.MiddleRight);
            bl.childForceExpandWidth = false;
            RuntimeUI.Size(bottom, preferredHeight: 60f);
            RuntimeUI.Size(RuntimeUI.MakeButton("Close", bottom, "Close  (Esc)", CloseStories, 26f), preferredWidth: 220f);
            var create = RuntimeUI.MakeButton("New", bottom, "New story", NewStory, 26f);
            create.GetComponent<Image>().color = new Color(0.55f, 0.33f, 0.16f, 1f);
            RuntimeUI.Size(create, preferredWidth: 240f);

            storiesOverlay.SetActive(false);
        }

        private void BuildBusyOverlay(Transform parent)
        {
            var shade = RuntimeUI.MakeImage("Busy", parent, new Color(0f, 0f, 0f, 0.8f), true); // blocks clicks while copying
            RuntimeUI.Stretch(shade.rectTransform);
            busyLabel = RuntimeUI.MakeText("Label", shade.transform, "", 40, TextAlignmentOptions.Center);
            RuntimeUI.Stretch(busyLabel.rectTransform);
            busyOverlay = shade.gameObject;
            busyOverlay.SetActive(false);
        }
    }
}
