using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NightShift.Dialogue
{
    /// <summary>
    /// Your own rewrites of story lines, made in-game with the line editor (F2).
    /// Stored per story in persistentDataPath/LineEdits/&lt;storyId&gt;.json and applied whenever the line is shown.
    /// A line with closeness variants is edited per variant (the one you saw).
    /// </summary>
    public static class LineEdits
    {
        [Serializable] private class Entry { public string key; public string text; }
        [Serializable] private class FileData { public List<Entry> edits = new List<Entry>(); }

        private static readonly Dictionary<string, Dictionary<string, string>> Cache = new Dictionary<string, Dictionary<string, string>>();

        private static string Dir => Path.Combine(Application.persistentDataPath, "LineEdits");
        private static string PathFor(string storyId) => Path.Combine(Dir, Safe(storyId) + ".json");

        /// <summary>variant: index into the line's variants, or -1 for its main text.</summary>
        public static string Key(string lineId, int variant) => variant < 0 ? lineId : $"{lineId}#v{variant}";

        public static bool TryGet(string storyId, string key, out string text) => Load(storyId).TryGetValue(key, out text);

        public static void Set(string storyId, string key, string text)
        {
            Load(storyId)[key] = text;
            Write(storyId);
        }

        public static void Remove(string storyId, string key)
        {
            if (Load(storyId).Remove(key)) Write(storyId);
        }

        public static int Count(string storyId) => Load(storyId).Count;

        public static void Clear(string storyId)
        {
            Load(storyId).Clear();
            Write(storyId);
        }

        private static Dictionary<string, string> Load(string storyId)
        {
            storyId ??= "";
            if (Cache.TryGetValue(storyId, out var map)) return map;
            map = new Dictionary<string, string>();
            string path = PathFor(storyId);
            try
            {
                if (File.Exists(path))
                    foreach (var e in JsonUtility.FromJson<FileData>(File.ReadAllText(path)).edits)
                        if (!string.IsNullOrEmpty(e.key)) map[e.key] = e.text ?? "";
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[LineEdits] Could not read {path}: {ex.Message}");
            }
            Cache[storyId] = map;
            return map;
        }

        private static void Write(string storyId)
        {
            var data = new FileData();
            foreach (var kv in Load(storyId)) data.edits.Add(new Entry { key = kv.Key, text = kv.Value });
            try
            {
                Directory.CreateDirectory(Dir);
                File.WriteAllText(PathFor(storyId), JsonUtility.ToJson(data, true));
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[LineEdits] Could not save: {ex.Message}");
            }
        }

        private static string Safe(string s)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            return string.IsNullOrEmpty(s) ? "story" : s;
        }
    }
}
