using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NightShift.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NightShift.ClipTree
{
    /// <summary>
    /// In-game folder picker (works in builds, where there is no OS dialog).
    /// Browse folders, see which video clips are in the current one, then import them.
    /// </summary>
    public class FolderBrowser : MonoBehaviour
    {
        public static readonly string[] VideoExtensions =
            { ".mp4", ".m4v", ".mov", ".webm", ".avi", ".wmv", ".mpg", ".mpeg", ".ogv", ".asf", ".dv", ".vp8" };

        private const int MaxEntries = 400;

        private TMP_InputField pathInput;
        private ScrollRect listScroll;
        private RectTransform listContent;
        private TMP_Text info;
        private Button importButton;

        private string current = "";
        private List<string> currentVideos = new List<string>();
        private Action<string, List<string>> onChosen;

        public bool IsOpen => gameObject.activeSelf;

        public static bool IsVideo(string path) =>
            VideoExtensions.Contains(Path.GetExtension(path).ToLowerInvariant());

        /// <summary>Video files directly inside the folder, sorted by name.</summary>
        public static List<string> VideosIn(string folder)
        {
            try
            {
                return Directory.GetFiles(folder)
                    .Where(f => IsVideo(f) && !Path.GetFileName(f).StartsWith("."))
                    .OrderBy(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }
            catch (Exception)
            {
                return new List<string>();
            }
        }

        public static string DefaultFolder()
        {
            foreach (var special in new[] { Environment.SpecialFolder.MyVideos, Environment.SpecialFolder.UserProfile })
            {
                string p = Environment.GetFolderPath(special);
                if (!string.IsNullOrEmpty(p) && Directory.Exists(p)) return p;
            }
            return Application.persistentDataPath;
        }

        // ---------- open / close ----------

        public void Open(string startFolder, Action<string, List<string>> chosen)
        {
            onChosen = chosen;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            Navigate(!string.IsNullOrEmpty(startFolder) && Directory.Exists(startFolder) ? startFolder : DefaultFolder());
        }

        public void Close()
        {
            onChosen = null;
            gameObject.SetActive(false);
        }

        private void Import()
        {
            if (currentVideos.Count == 0) return;
            var callback = onChosen;
            string folder = current;
            var files = new List<string>(currentVideos);
            Close();
            callback?.Invoke(folder, files);
        }

        // ---------- navigation ----------

        private static bool IsWindows => Path.DirectorySeparatorChar == '\\';

        private void Navigate(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                ShowDrives();
                return;
            }

            string full;
            string[] dirs;
            try
            {
                full = Path.GetFullPath(path.Trim().Trim('"'));
                dirs = Directory.GetDirectories(full);
            }
            catch (Exception e)
            {
                info.text = $"<color=#FF7777>Can't open that folder:</color> {e.Message}";
                pathInput.SetTextWithoutNotify(current);
                return;
            }

            current = full;
            pathInput.SetTextWithoutNotify(full);
            RuntimeUI.ClearChildren(listContent);

            int shown = 0;
            foreach (var d in dirs.OrderBy(d => Path.GetFileName(d), StringComparer.OrdinalIgnoreCase))
            {
                string name = Path.GetFileName(d);
                if (name.StartsWith(".") || name.StartsWith("$")) continue;
                if (shown++ >= MaxEntries) break;
                string target = d;
                AddEntry($"<color=#FFB070>[folder]</color>  {name}", () => Navigate(target));
            }

            currentVideos = VideosIn(full);
            foreach (var v in currentVideos.Take(MaxEntries))
                AddEntry($"<alpha=#AA>[clip]  {Path.GetFileName(v)}", null);

            if (currentVideos.Count == 0)
                info.text = "No video clips in this folder. Open a folder that has some.\n" +
                            "<alpha=#77>Supported: " + string.Join(" ", VideoExtensions) + "  (what plays depends on your OS)";
            else
                info.text = $"{currentVideos.Count} clip{(currentVideos.Count == 1 ? "" : "s")} here. " +
                            "<alpha=#99>Importing adds them to your pool and, as choices, under the selected clip.";

            importButton.interactable = currentVideos.Count > 0;
            RuntimeUI.LabelOf(importButton).text = currentVideos.Count > 0
                ? $"Import {currentVideos.Count} clip{(currentVideos.Count == 1 ? "" : "s")}"
                : "Import";
            listScroll.verticalNormalizedPosition = 1f;
        }

        private void ShowDrives()
        {
            current = "";
            currentVideos.Clear();
            pathInput.SetTextWithoutNotify("");
            RuntimeUI.ClearChildren(listContent);
            foreach (var drive in Directory.GetLogicalDrives())
            {
                string target = drive;
                AddEntry($"<color=#FFB070>[drive]</color>  {drive}", () => Navigate(target));
            }
            info.text = "Pick a drive.";
            importButton.interactable = false;
            RuntimeUI.LabelOf(importButton).text = "Import";
        }

        private void Up()
        {
            if (string.IsNullOrEmpty(current)) return;
            var parent = Directory.GetParent(current);
            if (parent != null) Navigate(parent.FullName);
            else if (IsWindows) ShowDrives();
        }

        private void GoTo(Environment.SpecialFolder folder)
        {
            string p = Environment.GetFolderPath(folder);
            if (!string.IsNullOrEmpty(p)) Navigate(p);
        }

        private void AddEntry(string text, Action onClick)
        {
            var b = RuntimeUI.MakeButton("Entry", listContent, text, onClick, 24f, TextAlignmentOptions.MidlineLeft);
            RuntimeUI.Size(b, preferredHeight: 46f);
            if (onClick == null)
            {
                b.interactable = false;
                b.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0f);
            }
        }

        // ---------- UI ----------

        public static FolderBrowser Create(Transform parent)
        {
            var shade = RuntimeUI.MakeImage("Folder Browser", parent, new Color(0f, 0f, 0f, 0.75f), true);
            RuntimeUI.Stretch(shade.rectTransform);
            var browser = shade.gameObject.AddComponent<FolderBrowser>();

            var panel = RuntimeUI.MakeImage("Panel", shade.transform, RuntimeUI.PanelColor, true);
            RuntimeUI.Anchor(panel.rectTransform, 0.16f, 0.08f, 0.84f, 0.92f);
            RuntimeUI.VerticalLayout(panel, 30, 14f);

            var title = RuntimeUI.MakeText("Title", panel.transform, "Choose a folder of video clips", 38);
            title.fontStyle = FontStyles.Bold;
            RuntimeUI.Size(title, preferredHeight: 54f);

            browser.pathInput = RuntimeUI.MakeInput("Path", panel.transform, "Type or paste a folder path, then press Enter", 24f);
            RuntimeUI.Size(browser.pathInput, preferredHeight: 54f);
            browser.pathInput.onSubmit.AddListener(p => browser.Navigate(p));

            var row = RuntimeUI.MakeRect("Shortcuts", panel.transform);
            RuntimeUI.HorizontalLayout(row, 0, 10f);
            RuntimeUI.Size(row, preferredHeight: 50f);
            RuntimeUI.Size(RuntimeUI.MakeButton("Up", row, "Up a folder", browser.Up, 22f), preferredWidth: 180f);
            RuntimeUI.Size(RuntimeUI.MakeButton("Videos", row, "Videos", () => browser.GoTo(Environment.SpecialFolder.MyVideos), 22f), preferredWidth: 140f);
            RuntimeUI.Size(RuntimeUI.MakeButton("Desktop", row, "Desktop", () => browser.GoTo(Environment.SpecialFolder.DesktopDirectory), 22f), preferredWidth: 140f);
            RuntimeUI.Size(RuntimeUI.MakeButton("Home", row, "Home", () => browser.GoTo(Environment.SpecialFolder.UserProfile), 22f), preferredWidth: 140f);
            if (IsWindows)
                RuntimeUI.Size(RuntimeUI.MakeButton("Drives", row, "Drives", browser.ShowDrives, 22f), preferredWidth: 140f);
#if UNITY_EDITOR
            RuntimeUI.Size(RuntimeUI.MakeButton("System", row, "System dialog...", () =>
            {
                string picked = UnityEditor.EditorUtility.OpenFolderPanel("Folder of video clips", browser.current, "");
                if (!string.IsNullOrEmpty(picked)) browser.Navigate(picked);
            }, 22f), preferredWidth: 220f);
#endif

            browser.listScroll = RuntimeUI.MakeScroll("Folders", panel.transform, out browser.listContent, true);
            RuntimeUI.Size(browser.listScroll, flexibleHeight: 1f);

            browser.info = RuntimeUI.MakeText("Info", panel.transform, "", 24);
            browser.info.alignment = TextAlignmentOptions.TopLeft;
            RuntimeUI.Size(browser.info, preferredHeight: 70f);

            var bottom = RuntimeUI.MakeRect("Buttons", panel.transform);
            var bl = RuntimeUI.HorizontalLayout(bottom, 0, 14f, TextAnchor.MiddleRight);
            bl.childForceExpandWidth = false;
            RuntimeUI.Size(bottom, preferredHeight: 60f);
            RuntimeUI.Size(RuntimeUI.MakeButton("Cancel", bottom, "Cancel  (Esc)", browser.Close, 26f), preferredWidth: 220f);
            browser.importButton = RuntimeUI.MakeButton("Import", bottom, "Import", browser.Import, 26f);
            browser.importButton.GetComponent<Image>().color = new Color(0.55f, 0.33f, 0.16f, 1f);
            RuntimeUI.Size(browser.importButton, preferredWidth: 300f);

            shade.gameObject.SetActive(false);
            return browser;
        }
    }
}
