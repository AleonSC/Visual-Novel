using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using NightShift.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NightShift.ClipTree
{
    /// <summary>Tree screen: drawing the tree, the sidebar, editing, links and importing (with copying).</summary>
    public partial class ClipTreeGame
    {
        private const float NodeW = 300f, NodeH = 96f, ColGap = 80f, RowGap = 22f, Pad = 40f, LineWidth = 3f;
        private static readonly Color LineColor = new Color(1f, 1f, 1f, 0.22f);
        private static readonly Color SelectedColor = new Color(0.58f, 0.36f, 0.18f, 1f);
        private static readonly Color MissingColor = new Color(0.4f, 0.12f, 0.12f, 0.96f);
        private static readonly Color LinkColor = new Color(0.13f, 0.22f, 0.3f, 0.96f);

        private int selectedId = -1;
        private readonly Dictionary<int, TMP_Text> nodeLabels = new Dictionary<int, TMP_Text>();
        private float removeArmedUntil;
        private int linkParentId = -1;   // adding a new link under this clip
        private int linkRetargetId = -1; // changing where this existing link goes
        private bool IsLinking => linkParentId >= 0 || linkRetargetId >= 0;

        // tree screen UI
        private RectTransform treeScreen;
        private ScrollRect treeScroll;
        private RectTransform treeContent;
        private TMP_Text emptyHint, statusLabel, selectedTitle, selectedFile, labelCaption;
        private TMP_InputField labelInput, dialogueInput;
        private GameObject linkBanner;
        private Button playHereButton, removeButton, linkButton;
        private RectTransform poolContent;
        private FolderBrowser browser;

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
            statusLabel.text = $"{data.pool.Count} clip{(data.pool.Count == 1 ? "" : "s")} in pool  -  {data.ClipCount} in tree";
        }

        private void Select(int id)
        {
            if (IsLinking)
            {
                CompleteLink(id);
                return;
            }
            selectedId = id;
            removeArmedUntil = 0f;
            Refresh();
        }

        /// <summary>The selected clip; for a selected link, the clip it hangs under.</summary>
        private ClipNode SelectedClip
        {
            get
            {
                var n = data.Get(selectedId);
                return n != null && n.IsLink ? data.Get(n.parentId) : n;
            }
        }

        // ---------- drawing ----------

        private void RebuildTree()
        {
            RuntimeUI.ClearChildren(treeContent);
            nodeLabels.Clear();
            var root = data.Root;
            emptyHint.gameObject.SetActive(root == null);
            linkBanner.SetActive(IsLinking);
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
            var kids = node.IsLink ? new List<ClipNode>() : data.Children(node.id);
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
            var b = RuntimeUI.MakeButton("Node " + node.id, treeContent, NodeText(node),
                () => Select(node.id), 24f, TextAlignmentOptions.MidlineLeft);
            nodeLabels[node.id] = RuntimeUI.LabelOf(b);
            var rt = (RectTransform)b.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = new Vector2(NodeW, NodeH);
            rt.anchoredPosition = new Vector2(X(cell.x), TopY(cell.y));
            b.GetComponent<Image>().color =
                node.id == selectedId && !IsLinking ? SelectedColor :
                node.IsLink ? LinkColor :
                node.FileExists ? RuntimeUI.ButtonColor : MissingColor;
        }

        private string Describe(ClipNode node) =>
            node == null ? "(missing)" : node.IsRoot ? "the start clip" : $"\"{node.label}\"";

        private string NodeText(ClipNode node)
        {
            if (node.IsLink)
                return $"<b>{node.label}</b>\n<size=75%><color=#8FC8FF>-> jumps to {Describe(data.Get(node.linkId))}</color></size>";

            string tag = node.IsRoot ? "<color=#FFB070>START</color>  " : "";
            string file = node.FileExists ? Path.GetFileName(node.clip) : "<color=#FF8888>missing:</color> " + Path.GetFileName(node.clip);
            int kids = data.Children(node.id).Count;
            string ends = kids == 0 ? "  -  ending" : $"  -  {kids} choice{(kids == 1 ? "" : "s")}";
            int lines = ParseLines(node.dialogue).Count;
            if (lines > 0) ends += $"  -  {lines} line{(lines == 1 ? "" : "s")}";
            return $"<b>{tag}{(node.IsRoot ? "" : node.label)}</b>\n<size=75%><alpha=#99>{file}{ends}</size>";
        }

        // ---------- sidebar ----------

        private void RebuildSidebar()
        {
            var node = data.Get(selectedId);
            bool has = node != null, link = has && node.IsLink;
            selectedTitle.text = !has ? "Nothing selected" : link ? "Link: " + node.label : node.IsRoot ? "Start clip" : node.label;
            selectedFile.text = !has ? "Import clips to begin." :
                link ? "Jumps to " + Describe(data.Get(node.linkId)) : Path.GetFileName(node.clip);
            labelCaption.text = has && node.IsRoot
                ? "<alpha=#88>The start clip plays first, so it has no choice text."
                : "Choice text (what the player clicks):";
            labelInput.gameObject.SetActive(has && !node.IsRoot);
            labelInput.SetTextWithoutNotify(has ? node.label : "");
            dialogueInput.interactable = has && !link;
            dialogueInput.SetTextWithoutNotify(has && !link ? node.dialogue ?? "" : "");
            playHereButton.interactable = has;
            removeButton.interactable = has;
            RuntimeUI.LabelOf(removeButton).text = !has ? "Remove" : node.IsRoot ? "Clear tree" : link ? "Remove link" : "Remove branch";
            linkButton.interactable = has;
            RuntimeUI.LabelOf(linkButton).text = IsLinking ? "Cancel linking  (Esc)" :
                link ? "Change where this link jumps..." : "Link to a clip already in the tree...";

            RuntimeUI.ClearChildren(poolContent);
            foreach (var clip in data.pool)
            {
                string c = clip;
                bool exists = File.Exists(ClipLibrary.Resolve(c));
                var b = RuntimeUI.MakeButton("Pool Clip", poolContent,
                    (exists ? "+  " : "<color=#FF8888>missing</color>  ") + Path.GetFileName(c),
                    () => AddFromPool(c), 22f, TextAlignmentOptions.MidlineLeft);
                RuntimeUI.Size(b, preferredHeight: 46f);
            }
        }

        private void RenameSelected(string text)
        {
            var node = data.Get(selectedId);
            if (node == null || node.IsRoot) return;
            text = text.Trim();
            var target = data.Resolve(node);
            node.label = !string.IsNullOrEmpty(text) ? text : node.IsLink ? target?.label ?? "Go back" : ClipTreeData.PrettyName(node.clip);
            Save();
            // Update in place: a full rebuild here would destroy the button the user is clicking on.
            if (nodeLabels.TryGetValue(node.id, out var label) && label != null) label.text = NodeText(node);
            selectedTitle.text = node.IsLink ? "Link: " + node.label : node.label;
            labelInput.SetTextWithoutNotify(node.label);
        }

        private void SetDialogue(string text)
        {
            var node = data.Get(selectedId);
            if (node == null || node.IsLink) return;
            node.dialogue = text.Trim();
            Save();
            if (nodeLabels.TryGetValue(node.id, out var label) && label != null) label.text = NodeText(node);
        }

        private void RemoveSelected()
        {
            var node = data.Get(selectedId);
            if (node == null) return;
            bool big = node.IsRoot || data.Children(node.id).Count > 0 || data.nodes.Exists(n => n.linkId == node.id);
            if (big && Time.unscaledTime > removeArmedUntil)
            {
                removeArmedUntil = Time.unscaledTime + 3f;
                Toast(node.IsRoot ? "Click again to clear the whole tree (the pool stays)." :
                    "Click again to remove this clip, everything under it, and links that jump to it.");
                return;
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
            if (IsLinking) CancelLink();
            var root = data.Root;
            if (root == null)
            {
                selectedId = data.Add(-1, clip).id;
                Toast("Start clip set. Now add choices under it.");
            }
            else
            {
                var parent = SelectedClip ?? root;
                var node = data.Add(parent.id, clip);
                selectedId = parent.id;
                Toast($"Added \"{node.label}\" as a choice after {Describe(parent)}.");
            }
            Save();
            Refresh();
        }

        private void TidyPool()
        {
            data.pool.RemoveAll(p => !data.nodes.Exists(n => n.clip == p));
            Save();
            Refresh();
            Toast("Removed pool clips that aren't in the tree.");
        }

        // ---------- links (rejoining branches) ----------

        private void ToggleLink()
        {
            if (IsLinking)
            {
                CancelLink();
                return;
            }
            var node = data.Get(selectedId);
            if (node == null) return;
            if (node.IsLink) linkRetargetId = node.id;
            else linkParentId = node.id;
            Refresh();
        }

        private void CancelLink()
        {
            if (!IsLinking) return;
            linkParentId = linkRetargetId = -1;
            if (treeContent != null) Refresh();
        }

        private void CompleteLink(int targetId)
        {
            var target = data.Resolve(data.Get(targetId));
            if (target == null) return;
            if (linkRetargetId >= 0)
            {
                var link = data.Get(linkRetargetId);
                if (link != null) link.linkId = target.id;
                selectedId = linkRetargetId;
                Toast($"That choice now jumps to {Describe(target)}.");
            }
            else
            {
                var parent = data.Get(linkParentId);
                if (parent == null) { CancelLink(); return; }
                var link = data.AddLink(parent.id, target);
                selectedId = link.id;
                Toast($"Added a choice after {Describe(parent)} that jumps to {Describe(target)}. Edit its text on the right.");
            }
            linkParentId = linkRetargetId = -1;
            Save();
            Refresh();
        }

        // ---------- import ----------

        private void OpenBrowser()
        {
            CancelLink();
            SetMode(Mode.Browsing);
            browser.Open(data.lastFolder, ImportFiles);
        }

        private void CloseBrowser()
        {
            browser.Close();
            SetMode(Mode.Tree);
        }

        /// <summary>Windows Explorer "Open" dialog: Ctrl/Shift-click to pick several clips.</summary>
        private void PickFiles()
        {
            CancelLink();
            var files = NativeFileDialog.PickVideos("Pick video clips", data.lastFolder);
            if (files.Count == 0) return; // cancelled
            ImportFiles(Path.GetDirectoryName(files[0]), files);
        }

        private void ImportFiles(string folder, List<string> files)
        {
            data.lastFolder = folder;
            StartCoroutine(CopyThenAdd(files));
        }

        /// <summary>Copies the clips into the clip library on a worker thread, then adds them to the story.</summary>
        private IEnumerator CopyThenAdd(List<string> files)
        {
            SetMode(Mode.Busy);
            busyOverlay.SetActive(true);
            busyOverlay.transform.SetAsLastSibling();
            string libraryDir = ClipLibrary.Dir;
            var names = new List<string>();
            int failed = 0;
            for (int i = 0; i < files.Count; i++)
            {
                string src = files[i];
                busyLabel.text = $"Copying clips into the game  {i + 1} / {files.Count}\n<size=70%><alpha=#99>{Path.GetFileName(src)}";
                var task = Task.Run(() => ClipLibrary.Import(src, libraryDir));
                while (!task.IsCompleted) yield return null;
                if (task.IsFaulted || task.IsCanceled)
                {
                    failed++;
                    Debug.LogWarning($"[ClipTree] Could not copy {src}: {task.Exception?.GetBaseException().Message}");
                }
                else names.Add(task.Result);
            }
            busyOverlay.SetActive(false);
            SetMode(Mode.Tree);

            if (names.Count == 0)
            {
                Toast("Couldn't copy any of those clips. See the Console for why.", 4f);
                yield break;
            }
            AddImported(names, failed);
        }

        private void AddImported(List<string> clips, int failed)
        {
            int newToPool = data.AddToPool(clips);
            int branched = 0;

            var root = data.Root;
            if (root == null)
            {
                // First import: the first clip is the start, the rest are its choices.
                root = data.Add(-1, clips[0]);
                for (int i = 1; i < clips.Count; i++) { data.Add(root.id, clips[i]); branched++; }
                selectedId = root.id;
            }
            else
            {
                // Later imports: the clips become choices under the selected clip.
                var parent = SelectedClip ?? root;
                var existing = data.Children(parent.id);
                foreach (var c in clips)
                {
                    if (c == parent.clip || existing.Exists(n => n.clip == c)) continue;
                    data.Add(parent.id, c);
                    branched++;
                }
                selectedId = parent.id;
            }

            Save();
            Refresh();
            Toast($"Copied {clips.Count} clip{(clips.Count == 1 ? "" : "s")} ({newToPool} new to the pool), " +
                  $"{branched} added as choices." + (failed > 0 ? $"  {failed} failed to copy." : ""), 4f);
        }
    }
}
