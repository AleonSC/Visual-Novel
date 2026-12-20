using System.Collections;
using System.Collections.Generic;
using System.IO;
using NightShift.Anthology;
using NightShift.Core;
using NightShift.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace NightShift.ClipTree
{
    /// <summary>
    /// The custom scenario. Import a folder of video clips into a pool, arrange them as a tree
    /// (the start clip, then the clips each choice leads to), and play it: each clip plays,
    /// and when it ends its branches appear as choices. Builds its own UI; saves to clip_tree.json.
    /// </summary>
    public class ClipTreeGame : MonoBehaviour
    {
        private enum Mode { Tree, Browsing, Playing, Dialogue, Choosing }

        private const float NodeW = 300f, NodeH = 96f, ColGap = 80f, RowGap = 22f, Pad = 40f, LineWidth = 3f;
        private static readonly Color LineColor = new Color(1f, 1f, 1f, 0.22f);
        private static readonly Color SelectedColor = new Color(0.58f, 0.36f, 0.18f, 1f);
        private static readonly Color MissingColor = new Color(0.4f, 0.12f, 0.12f, 0.96f);

        private ClipTreeData data;
        private Mode mode;
        private int modeFrame = -1; // input is ignored on the frame the mode changed (the click that changed it)
        private int selectedId = -1;
        private readonly Dictionary<int, TMP_Text> nodeLabels = new Dictionary<int, TMP_Text>();

        // tree screen
        private RectTransform treeScreen;
        private ScrollRect treeScroll;
        private RectTransform treeContent;
        private TMP_Text emptyHint, statusLabel, selectedTitle, selectedFile, labelCaption;
        private TMP_InputField labelInput, dialogueInput;
        private Button playHereButton, removeButton;
        private RectTransform poolContent;
        private FolderBrowser browser;
        private float removeArmedUntil;
        private bool inputWasFocused;

        // play screen
        private RectTransform playScreen;
        private RawImage videoImage;
        private AspectRatioFitter videoFitter;
        private TMP_Text captionLabel, endLabel;
        private Button skipButton;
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

        // toast
        private TMP_Text toastLabel;
        private Coroutine toastRoutine;

        private void Awake()
        {
            RuntimeUI.EnsureCameraAndEventSystem();
            data = ClipTreeStore.Load();
            SetUpPlayer();
            BuildUI();
            var root = data.Root;
            selectedId = root != null ? root.id : -1;
            ShowTree();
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
                    if (VNInput.BackKey && !inputWasFocused) SceneNav.ToMenu();
                    break;
                case Mode.Browsing:
                    if (VNInput.BackKey && !inputWasFocused) CloseBrowser();
                    else if (!browser.IsOpen) SetMode(Mode.Tree); // closed by its own buttons
                    break;
                case Mode.Playing:
                    if (VNInput.BackKey) ShowTree();
                    else if (VNInput.AdvanceKey || (VNInput.PointerClicked && !VNInput.PointerOverInteractable())) Skip();
                    break;
                case Mode.Dialogue:
                    dialogueIndicator.alpha = dialogueTyper.IsTyping ? 0f : 1f;
                    if (VNInput.BackKey) ShowTree();
                    else if (VNInput.AdvanceKey || (VNInput.PointerClicked && !VNInput.PointerOverInteractable()))
                    {
                        if (dialogueTyper.IsTyping) dialogueTyper.Complete();
                        else if (++dialogueIndex < dialogueLines.Count) ShowDialogueLine();
                        else ShowChoices();
                    }
                    break;
                case Mode.Choosing:
                    if (VNInput.BackKey) ShowTree();
                    else
                    {
                        int key = VNInput.ChoiceKey();
                        if (key >= 0 && key < choiceActions.Count) choiceActions[key]();
                    }
                    break;
            }
        }

        private void LateUpdate()
        {
            // Esc first leaves a text field; only the next Esc should leave the screen.
            var es = UnityEngine.EventSystems.EventSystem.current;
            var sel = es != null ? es.currentSelectedGameObject : null;
            inputWasFocused = sel != null && sel.GetComponent<TMP_InputField>() != null &&
                              sel.GetComponent<TMP_InputField>().isFocused;
        }

        // =================================================================
        // Tree screen
        // =================================================================

        private void ShowTree()
        {
            if (player != null) player.Stop();
            SetMode(Mode.Tree);
            playScreen.gameObject.SetActive(false);
            treeScreen.gameObject.SetActive(true);
            if (playing != null && data.Get(playing.id) != null) selectedId = playing.id;
            playing = null;
            Refresh();
        }

        private void Refresh()
        {
            if (data.Get(selectedId) == null) selectedId = data.Root != null ? data.Root.id : -1;
            RebuildTree();
            RebuildSidebar();
            int inTree = data.nodes.Count;
            statusLabel.text = $"{data.pool.Count} clip{(data.pool.Count == 1 ? "" : "s")} in pool  -  {inTree} in tree";
        }

        private void Select(int id)
        {
            selectedId = id;
            removeArmedUntil = 0f;
            Refresh();
        }

        private void RebuildTree()
        {
            RuntimeUI.ClearChildren(treeContent);
            nodeLabels.Clear();
            var root = data.Root;
            emptyHint.gameObject.SetActive(root == null);
            if (root == null)
            {
                treeContent.sizeDelta = Vector2.zero;
                return;
            }

            // Lay out left-to-right: column = depth, row = leaf order; parents centre on their children.
            var grid = new Dictionary<int, Vector2>();
            int rows = 0, maxDepth = 0;
            LayoutNode(root, 0, ref rows, ref maxDepth, grid);

            foreach (var kv in grid)
            {
                var kids = data.Children(kv.Key).FindAll(k => grid.ContainsKey(k.id));
                if (kids.Count == 0) continue;
                float px = X(kv.Value.x) + NodeW, py = CentreY(kv.Value.y), midX = px + ColGap * 0.5f;
                float minY = py, maxY = py;
                Line(px, py, midX, py);
                foreach (var k in kids)
                {
                    var g = grid[k.id];
                    float cy = CentreY(g.y);
                    minY = Mathf.Min(minY, cy);
                    maxY = Mathf.Max(maxY, cy);
                    Line(midX, cy, X(g.x), cy);
                }
                Line(midX, minY, midX, maxY);
            }

            foreach (var kv in grid) MakeNode(data.Get(kv.Key), kv.Value);

            treeContent.sizeDelta = new Vector2(
                Pad * 2f + (maxDepth + 1) * NodeW + maxDepth * ColGap,
                Pad * 2f + rows * NodeH + Mathf.Max(0, rows - 1) * RowGap);
        }

        private float LayoutNode(ClipNode node, int depth, ref int rows, ref int maxDepth, Dictionary<int, Vector2> grid)
        {
            if (grid.ContainsKey(node.id) || depth > 64) return rows; // guards against a corrupted file with a loop
            maxDepth = Mathf.Max(maxDepth, depth);
            var kids = data.Children(node.id);
            float y;
            if (kids.Count == 0)
            {
                y = rows++;
            }
            else
            {
                grid[node.id] = Vector2.zero; // mark visited
                float first = 0f, last = 0f;
                for (int i = 0; i < kids.Count; i++)
                {
                    float cy = LayoutNode(kids[i], depth + 1, ref rows, ref maxDepth, grid);
                    if (i == 0) first = cy;
                    last = cy;
                }
                y = (first + last) * 0.5f;
            }
            grid[node.id] = new Vector2(depth, y);
            return y;
        }

        private static float X(float depth) => Pad + depth * (NodeW + ColGap);
        private static float TopY(float row) => -(Pad + row * (NodeH + RowGap));
        private static float CentreY(float row) => TopY(row) - NodeH * 0.5f;

        private void Line(float x0, float y0, float x1, float y1)
        {
            var img = RuntimeUI.MakeImage("Line", treeContent, LineColor);
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(Mathf.Min(x0, x1) - LineWidth * 0.5f, Mathf.Max(y0, y1) + LineWidth * 0.5f);
            rt.sizeDelta = new Vector2(Mathf.Abs(x1 - x0) + LineWidth, Mathf.Abs(y1 - y0) + LineWidth);
        }

        private void MakeNode(ClipNode node, Vector2 cell)
        {
            bool exists = node.FileExists;
            var b = RuntimeUI.MakeButton("Node " + node.id, treeContent, NodeText(node),
                () => Select(node.id), 24f, TextAlignmentOptions.MidlineLeft);
            nodeLabels[node.id] = RuntimeUI.LabelOf(b);
            var rt = (RectTransform)b.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = new Vector2(NodeW, NodeH);
            rt.anchoredPosition = new Vector2(X(cell.x), TopY(cell.y));
            b.GetComponent<Image>().color = node.id == selectedId ? SelectedColor : exists ? RuntimeUI.ButtonColor : MissingColor;
        }

        private string NodeText(ClipNode node)
        {
            string tag = node.IsRoot ? "<color=#FFB070>START</color>  " : "";
            string file = node.FileExists ? Path.GetFileName(node.clip) : "<color=#FF8888>missing:</color> " + Path.GetFileName(node.clip);
            int kids = data.Children(node.id).Count;
            string ends = kids == 0 ? "  -  ending" : $"  -  {kids} choice{(kids == 1 ? "" : "s")}";
            int lines = ParseLines(node.dialogue).Count;
            if (lines > 0) ends += $"  -  {lines} line{(lines == 1 ? "" : "s")}";
            return $"<b>{tag}{(node.IsRoot ? "" : node.label)}</b>\n<size=75%><alpha=#99>{file}{ends}</size>";
        }

        private void RebuildSidebar()
        {
            var node = data.Get(selectedId);
            bool has = node != null;
            selectedTitle.text = has ? (node.IsRoot ? "Start clip" : node.label) : "Nothing selected";
            selectedFile.text = has ? node.clip : "Import a folder to begin.";
            labelCaption.text = has && node.IsRoot
                ? "<alpha=#88>The start clip plays first, so it has no choice text."
                : "Choice text (what the player clicks):";
            labelInput.gameObject.SetActive(has && !node.IsRoot);
            labelInput.SetTextWithoutNotify(has ? node.label : "");
            dialogueInput.interactable = has;
            dialogueInput.SetTextWithoutNotify(has ? node.dialogue ?? "" : "");
            playHereButton.interactable = has;
            removeButton.interactable = has;
            RuntimeUI.LabelOf(removeButton).text = has && node.IsRoot ? "Clear tree" : "Remove branch";

            RuntimeUI.ClearChildren(poolContent);
            foreach (var clip in data.pool)
            {
                string path = clip;
                bool exists = File.Exists(path);
                var b = RuntimeUI.MakeButton("Pool Clip", poolContent,
                    (exists ? "+  " : "<color=#FF8888>missing</color>  ") + Path.GetFileName(path),
                    () => AddFromPool(path), 22f, TextAlignmentOptions.MidlineLeft);
                RuntimeUI.Size(b, preferredHeight: 46f);
            }
        }

        private void RenameSelected(string text)
        {
            var node = data.Get(selectedId);
            if (node == null || node.IsRoot) return;
            text = text.Trim();
            node.label = string.IsNullOrEmpty(text) ? ClipTreeData.PrettyName(node.clip) : text;
            Save();
            // Update in place: a full rebuild here would destroy the button the user is clicking on.
            if (nodeLabels.TryGetValue(node.id, out var label) && label != null) label.text = NodeText(node);
            selectedTitle.text = node.label;
            labelInput.SetTextWithoutNotify(node.label);
        }

        private void SetDialogue(string text)
        {
            var node = data.Get(selectedId);
            if (node == null) return;
            node.dialogue = text.Trim();
            Save();
            if (nodeLabels.TryGetValue(node.id, out var label) && label != null) label.text = NodeText(node);
        }

        private void RemoveSelected()
        {
            var node = data.Get(selectedId);
            if (node == null) return;
            if (data.Children(node.id).Count > 0 || node.IsRoot)
            {
                if (Time.unscaledTime > removeArmedUntil)
                {
                    removeArmedUntil = Time.unscaledTime + 3f;
                    Toast(node.IsRoot ? "Click again to clear the whole tree (the pool stays)." :
                        "Click again to remove this clip and everything under it.");
                    return;
                }
            }
            removeArmedUntil = 0f;
            int parent = node.parentId;
            data.Remove(node.id);
            selectedId = parent;
            Save();
            Refresh();
        }

        private void AddFromPool(string clip)
        {
            var root = data.Root;
            if (root == null)
            {
                selectedId = data.Add(-1, clip).id;
                Toast("Start clip set. Now add choices under it.");
            }
            else
            {
                var parent = data.Get(selectedId) ?? root;
                var node = data.Add(parent.id, clip);
                Toast($"Added \"{node.label}\" as a choice after {(parent.IsRoot ? "the start clip" : $"\"{parent.label}\"")}.");
            }
            Save();
            Refresh();
        }

        private void ClearPool()
        {
            data.pool.RemoveAll(p => !data.nodes.Exists(n => n.clip == p));
            Save();
            Refresh();
            Toast("Removed pool clips that aren't in the tree.");
        }

        // ---------- import ----------

        private void OpenBrowser()
        {
            SetMode(Mode.Browsing);
            browser.Open(data.lastFolder, OnFolderChosen);
        }

        private void CloseBrowser()
        {
            browser.Close();
            SetMode(Mode.Tree);
        }

        /// <summary>Windows Explorer "Open" dialog: Ctrl/Shift-click to pick several clips.</summary>
        private void PickFiles()
        {
            var files = NativeFileDialog.PickVideos("Pick video clips", data.lastFolder);
            if (files.Count == 0) return; // cancelled
            OnFolderChosen(Path.GetDirectoryName(files[0]), files);
        }

        private void OnFolderChosen(string folder, List<string> files)
        {
            SetMode(Mode.Tree);
            data.lastFolder = folder;
            int newToPool = data.AddToPool(files);
            int branched = 0;

            var root = data.Root;
            if (root == null)
            {
                // First import: the first clip is the start, the rest are its choices.
                root = data.Add(-1, files[0]);
                for (int i = 1; i < files.Count; i++) { data.Add(root.id, files[i]); branched++; }
                selectedId = root.id;
            }
            else
            {
                // Later imports: the clips become choices under the selected clip.
                var parent = data.Get(selectedId) ?? root;
                var existing = data.Children(parent.id);
                foreach (var f in files)
                {
                    if (f == parent.clip || existing.Exists(n => n.clip == f)) continue;
                    data.Add(parent.id, f);
                    branched++;
                }
            }

            Save();
            Refresh();
            Toast($"Imported {files.Count} clip{(files.Count == 1 ? "" : "s")} ({newToPool} new to the pool), " +
                  $"{branched} added as choices.");
        }

        // =================================================================
        // Play screen
        // =================================================================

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
            if (root == null) { Toast("Import a folder of clips first."); return; }
            PlayNode(root);
        }

        private void PlayNode(ClipNode node)
        {
            playing = node;
            SetMode(Mode.Playing);
            treeScreen.gameObject.SetActive(false);
            playScreen.gameObject.SetActive(true);
            RuntimeUI.ClearChildren(choiceBox);
            choiceActions.Clear();
            endLabel.gameObject.SetActive(false);
            skipButton.gameObject.SetActive(true);
            HideDialogue();
            captionLabel.text = node.IsRoot ? "" : node.label;
            videoImage.enabled = false;

            if (!node.FileExists)
            {
                Toast($"Missing file: {node.clip}");
                AfterClip();
                return;
            }
            player.Stop();
            player.url = node.clip;
            player.Prepare();
        }

        private void OnPrepared(VideoPlayer vp)
        {
            if (mode != Mode.Playing || playing == null || vp.url != playing.clip) return;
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
            dialogueTyper.Play(text);
        }

        private void HideDialogue()
        {
            dialogueTyper.Clear();
            dialogueBox.alpha = 0f;
            RuntimeUI.Anchor(choiceBox, 0.26f, 0.08f, 0.74f, 0.58f);
        }

        private void ShowChoices()
        {
            SetMode(Mode.Choosing);
            skipButton.gameObject.SetActive(false);
            // Keep the last line of dialogue on screen; choices sit above it.
            if (dialogueBox.alpha > 0f)
            {
                dialogueIndicator.alpha = 0f;
                RuntimeUI.Anchor(choiceBox, 0.26f, 0.32f, 0.74f, 0.82f);
            }
            RuntimeUI.ClearChildren(choiceBox);
            choiceActions.Clear();

            var kids = data.Children(playing.id);
            if (kids.Count == 0)
            {
                endLabel.gameObject.SetActive(true);
                AddChoice("Play again from the start", PlayFromStart);
                AddChoice("Back to the tree", ShowTree);
                return;
            }
            foreach (var kid in kids)
            {
                var k = kid;
                AddChoice(k.label, () => PlayNode(k));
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

        // =================================================================
        // Toast
        // =================================================================

        private void Toast(string message)
        {
            if (toastRoutine != null) StopCoroutine(toastRoutine);
            toastRoutine = StartCoroutine(ToastRoutine(message));
        }

        private IEnumerator ToastRoutine(string message)
        {
            toastLabel.text = message;
            toastLabel.alpha = 1f;
            yield return new WaitForSeconds(2.6f);
            for (float t = 0f; t < 0.6f; t += Time.deltaTime)
            {
                toastLabel.alpha = 1f - t / 0.6f;
                yield return null;
            }
            toastLabel.alpha = 0f;
        }

        // =================================================================
        // UI construction
        // =================================================================

        private void BuildUI()
        {
            var canvas = RuntimeUI.MakeCanvas("Clip Tree Canvas", 0);
            BuildTreeScreen(canvas.transform);
            BuildPlayScreen(canvas.transform);
            browser = FolderBrowser.Create(canvas.transform);

            var overlay = RuntimeUI.MakeCanvas("Toast Canvas", 100);
            toastLabel = RuntimeUI.MakeText("Toast", overlay.transform, "", 28, TextAlignmentOptions.Center);
            RuntimeUI.Anchor(toastLabel.rectTransform, 0.1f, 0.88f, 0.9f, 0.94f);
            toastLabel.color = new Color(1f, 0.85f, 0.7f);
            toastLabel.alpha = 0f;
        }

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
            RuntimeUI.HorizontalLayout(bar, 20, 14f);
            RuntimeUI.Size(RuntimeUI.MakeButton("Menu", bar, "< Menu  (Esc)", () => SceneNav.ToMenu(), 24f), preferredWidth: 190f);
            var title = RuntimeUI.MakeText("Title", bar, "CLIP TREE", 40);
            title.characterSpacing = 8f;
            title.color = new Color(0.95f, 0.85f, 0.75f);
            RuntimeUI.Size(title, preferredWidth: 280f);
            RuntimeUI.Size(RuntimeUI.MakeButton("Import", bar, "Import folder...", OpenBrowser, 24f), preferredWidth: 240f);
            if (NativeFileDialog.IsAvailable)
                RuntimeUI.Size(RuntimeUI.MakeButton("Pick Files", bar, "Pick files...", PickFiles, 24f), preferredWidth: 220f);
            var play = RuntimeUI.MakeButton("Play", bar, "Play from start", PlayFromStart, 24f);
            play.GetComponent<Image>().color = new Color(0.55f, 0.33f, 0.16f, 1f);
            RuntimeUI.Size(play, preferredWidth: 240f);
            statusLabel = RuntimeUI.MakeText("Status", bar, "", 22, TextAlignmentOptions.MidlineRight);
            statusLabel.color = RuntimeUI.Dim;
            RuntimeUI.Size(statusLabel, flexibleWidth: 1f);

            // tree
            treeScroll = RuntimeUI.MakeScroll("Tree", treeScreen, out treeContent, false, true);
            RuntimeUI.Anchor((RectTransform)treeScroll.transform, 0f, 0f, 0.7f, 1f, 24f, 24f, 12f, 104f);
            emptyHint = RuntimeUI.MakeText("Empty Hint", treeScroll.transform,
                "No clips yet.\n\nClick <b>Import folder...</b> or <b>Pick files...</b> to add videos.\n" +
                "<alpha=#99>The first clip becomes the start; the others become the choices shown when it ends.\n" +
                "Then select any clip and import or add more clips to branch further.",
                30, TextAlignmentOptions.Center);
            RuntimeUI.Stretch(emptyHint.rectTransform, 60f, 60f, 60f, 60f);

            // sidebar
            var side = RuntimeUI.MakeImage("Sidebar", treeScreen, RuntimeUI.PanelColor, true);
            RuntimeUI.Anchor(side.rectTransform, 0.7f, 0f, 1f, 1f, 12f, 24f, 24f, 104f);
            RuntimeUI.VerticalLayout(side, 24, 10f);

            var head = RuntimeUI.MakeText("Selected Header", side.transform, "SELECTED", 22);
            head.color = RuntimeUI.Accent;
            head.characterSpacing = 6f;
            RuntimeUI.Size(head, preferredHeight: 30f);
            selectedTitle = RuntimeUI.MakeText("Selected Title", side.transform, "", 32);
            selectedTitle.fontStyle = FontStyles.Bold;
            selectedTitle.overflowMode = TextOverflowModes.Ellipsis;
            RuntimeUI.Size(selectedTitle, preferredHeight: 44f);
            selectedFile = RuntimeUI.MakeText("Selected File", side.transform, "", 18);
            selectedFile.color = RuntimeUI.Dim;
            selectedFile.overflowMode = TextOverflowModes.Ellipsis;
            RuntimeUI.Size(selectedFile, preferredHeight: 48f);
            labelCaption = RuntimeUI.MakeText("Label Caption", side.transform, "", 22);
            RuntimeUI.Size(labelCaption, preferredHeight: 30f);
            labelInput = RuntimeUI.MakeInput("Choice Text", side.transform, "Choice text", 24f);
            labelInput.onEndEdit.AddListener(RenameSelected);
            RuntimeUI.Size(labelInput, preferredHeight: 52f);

            var dialogueCaption = RuntimeUI.MakeText("Dialogue Caption", side.transform,
                "Dialogue after this clip, before its choices.\n<alpha=#88>One box per line.  \"Name: text\" adds a speaker.", 19);
            RuntimeUI.Size(dialogueCaption, preferredHeight: 50f);
            dialogueInput = RuntimeUI.MakeInput("Dialogue", side.transform,
                "Maya: You came back.\nDana: I always do.\nThe rain picks up.", 22f, true);
            dialogueInput.onEndEdit.AddListener(SetDialogue);
            RuntimeUI.Size(dialogueInput, preferredHeight: 150f);

            var actions = RuntimeUI.MakeRect("Actions", side.transform);
            var al = RuntimeUI.HorizontalLayout(actions, 0, 10f);
            al.childForceExpandWidth = true;
            RuntimeUI.Size(actions, preferredHeight: 52f);
            playHereButton = RuntimeUI.MakeButton("Play Here", actions, "Play from here", () =>
            {
                var n = data.Get(selectedId);
                if (n != null) PlayNode(n);
            }, 22f);
            removeButton = RuntimeUI.MakeButton("Remove", actions, "Remove branch", RemoveSelected, 22f);

            var spacer = RuntimeUI.MakeRect("Spacer", side.transform);
            RuntimeUI.Size(spacer, preferredHeight: 14f);

            var poolHead = RuntimeUI.MakeText("Pool Header", side.transform, "CLIP POOL", 22);
            poolHead.color = RuntimeUI.Accent;
            poolHead.characterSpacing = 6f;
            RuntimeUI.Size(poolHead, preferredHeight: 30f);
            var poolHint = RuntimeUI.MakeText("Pool Hint", side.transform,
                "Click a clip to add it as a choice after the selected clip. Clips can be reused.", 19);
            poolHint.color = RuntimeUI.Dim;
            RuntimeUI.Size(poolHint, preferredHeight: 52f);
            var poolScroll = RuntimeUI.MakeScroll("Pool", side.transform, out poolContent, true);
            RuntimeUI.Size(poolScroll, flexibleHeight: 1f);
            var tidy = RuntimeUI.MakeButton("Tidy Pool", side.transform, "Remove unused clips from pool", ClearPool, 20f);
            RuntimeUI.Size(tidy, preferredHeight: 44f);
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
            RuntimeUI.Size(RuntimeUI.MakeButton("Back", hud, "Back to tree  (Esc)", ShowTree, 22f), preferredWidth: 260f);

            endLabel = RuntimeUI.MakeText("The End", playScreen, "THE END", 72, TextAlignmentOptions.Center);
            RuntimeUI.Anchor(endLabel.rectTransform, 0f, 0.6f, 1f, 0.75f);
            endLabel.color = new Color(0.95f, 0.85f, 0.75f);
            endLabel.characterSpacing = 10f;

            BuildDialogueBox(playScreen);

            choiceBox = RuntimeUI.MakeRect("Choices", playScreen);
            RuntimeUI.Anchor(choiceBox, 0.26f, 0.08f, 0.74f, 0.58f);
            RuntimeUI.VerticalLayout(choiceBox, 0, 14f, TextAnchor.LowerCenter);

            playScreen.gameObject.SetActive(false);
        }
    }
}
