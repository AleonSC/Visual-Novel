using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using UnityEngine;

namespace NightShift.ClipTree
{
    /// <summary>
    /// The OS "Open" dialog for picking video files. On Windows (builds and Editor) this is the
    /// Windows Explorer dialog with multi-select (Ctrl/Shift-click). In the Editor on other OSes it
    /// falls back to Unity's single-file panel. Elsewhere it's unavailable: use the in-game folder browser.
    /// </summary>
    public static class NativeFileDialog
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        public static bool IsAvailable => true;
#elif UNITY_EDITOR
        public static bool IsAvailable => true;
#else
        public static bool IsAvailable => false;
#endif

        /// <summary>Shows the dialog and returns the picked files (empty if cancelled). Blocks until closed.</summary>
        public static List<string> PickVideos(string title, string startFolder)
        {
            var picked = new List<string>();
            try
            {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
                picked = ShowWindowsDialog(title, startFolder);
#elif UNITY_EDITOR
                string ext = string.Join(",", FolderBrowser.VideoExtensions.Select(e => e.TrimStart('.')));
                string one = UnityEditor.EditorUtility.OpenFilePanelWithFilters(title, startFolder ?? "",
                    new[] { "Video files", ext, "All files", "*" });
                if (!string.IsNullOrEmpty(one)) picked.Add(one);
#endif
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[ClipTree] File dialog failed: {e.Message}");
            }
            return picked
                .Where(File.Exists)
                .OrderBy(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct OpenFileName
        {
            public int lStructSize;
            public IntPtr hwndOwner;
            public IntPtr hInstance;
            public string lpstrFilter;
            public string lpstrCustomFilter;
            public int nMaxCustFilter;
            public int nFilterIndex;
            public IntPtr lpstrFile;
            public int nMaxFile;
            public string lpstrFileTitle;
            public int nMaxFileTitle;
            public string lpstrInitialDir;
            public string lpstrTitle;
            public int Flags;
            public short nFileOffset;
            public short nFileExtension;
            public string lpstrDefExt;
            public IntPtr lCustData;
            public IntPtr lpfnHook;
            public string lpTemplateName;
            public IntPtr pvReserved;
            public int dwReserved;
            public int FlagsEx;
        }

        [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool GetOpenFileNameW(ref OpenFileName ofn);

        [DllImport("user32.dll")]
        private static extern IntPtr GetActiveWindow();

        private const int OFN_NOCHANGEDIR = 0x8, OFN_ALLOWMULTISELECT = 0x200, OFN_PATHMUSTEXIST = 0x800,
            OFN_FILEMUSTEXIST = 0x1000, OFN_EXPLORER = 0x80000;
        private const int BufferChars = 65536; // room for a few hundred file names

        private static List<string> ShowWindowsDialog(string title, string startFolder)
        {
            string patterns = string.Join(";", FolderBrowser.VideoExtensions.Select(e => "*" + e));
            var result = new List<string>();
            IntPtr buffer = Marshal.AllocHGlobal(BufferChars * 2);
            try
            {
                Marshal.Copy(new byte[BufferChars * 2], 0, buffer, BufferChars * 2);
                var ofn = new OpenFileName
                {
                    lStructSize = Marshal.SizeOf(typeof(OpenFileName)),
                    hwndOwner = GetActiveWindow(),
                    lpstrFilter = $"Video files\0{patterns}\0All files\0*.*\0",
                    nFilterIndex = 1,
                    lpstrFile = buffer,
                    nMaxFile = BufferChars,
                    lpstrInitialDir = !string.IsNullOrEmpty(startFolder) && Directory.Exists(startFolder) ? startFolder : null,
                    lpstrTitle = title,
                    Flags = OFN_EXPLORER | OFN_ALLOWMULTISELECT | OFN_FILEMUSTEXIST | OFN_PATHMUSTEXIST | OFN_NOCHANGEDIR,
                };
                if (!GetOpenFileNameW(ref ofn)) return result; // cancelled

                // One file: "C:\dir\file.mp4\0\0". Several: "C:\dir\0a.mp4\0b.mp4\0\0".
                var parts = new List<string>();
                int offset = 0;
                while (true)
                {
                    string s = Marshal.PtrToStringUni(IntPtr.Add(buffer, offset * 2));
                    if (string.IsNullOrEmpty(s)) break;
                    parts.Add(s);
                    offset += s.Length + 1;
                }
                if (parts.Count == 1) result.Add(parts[0]);
                else for (int i = 1; i < parts.Count; i++) result.Add(Path.Combine(parts[0], parts[i]));
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
            return result;
        }
#endif
    }
}
