using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NightShift.ClipTree
{
    /// <summary>One clip placed in the tree. The root has parentId -1; everything else is a choice under its parent.</summary>
    [Serializable]
    public class ClipNode
    {
        public int id;
        public int parentId = -1;
        [Tooltip("Absolute path to the video file.")]
        public string clip;
        [Tooltip("Choice text the player clicks to play this clip.")]
        public string label;
        [Tooltip("Shown after the clip ends, before its choices. One text box per line; \"Name: text\" adds a speaker.")]
        [TextArea] public string dialogue;

        public bool IsRoot => parentId < 0;
        public bool FileExists => !string.IsNullOrEmpty(clip) && File.Exists(clip);
    }

    /// <summary>The clip pool plus the branching tree built from it. Saved as JSON.</summary>
    [Serializable]
    public class ClipTreeData
    {
        public int version = 1;
        public int nextId = 1;
        public string lastFolder;
        public List<string> pool = new List<string>();
        public List<ClipNode> nodes = new List<ClipNode>();

        public ClipNode Root => nodes.Find(n => n.IsRoot);
        public ClipNode Get(int id) => nodes.Find(n => n.id == id);
        public List<ClipNode> Children(int id) => nodes.FindAll(n => n.parentId == id && n.id != id);

        public ClipNode Add(int parentId, string clip)
        {
            var node = new ClipNode { id = nextId++, parentId = parentId, clip = clip, label = PrettyName(clip) };
            nodes.Add(node);
            return node;
        }

        /// <summary>Removes the node and every branch under it.</summary>
        public void Remove(int id)
        {
            var doomed = new HashSet<int> { id };
            bool grew = true;
            while (grew)
            {
                grew = false;
                foreach (var n in nodes)
                    if (!doomed.Contains(n.id) && doomed.Contains(n.parentId)) { doomed.Add(n.id); grew = true; }
            }
            nodes.RemoveAll(n => doomed.Contains(n.id));
        }

        /// <summary>Adds files to the pool, skipping ones already there. Returns how many were new.</summary>
        public int AddToPool(IEnumerable<string> files)
        {
            int added = 0;
            foreach (var f in files)
                if (!pool.Contains(f)) { pool.Add(f); added++; }
            return added;
        }

        /// <summary>"night_walk-02.mp4" -> "night walk 02"</summary>
        public static string PrettyName(string path)
        {
            if (string.IsNullOrEmpty(path)) return "(no clip)";
            return Path.GetFileNameWithoutExtension(path).Replace('_', ' ').Replace('-', ' ').Trim();
        }
    }

    /// <summary>Reads/writes the tree at Application.persistentDataPath/clip_tree.json.</summary>
    public static class ClipTreeStore
    {
        public static string FilePath => Path.Combine(Application.persistentDataPath, "clip_tree.json");

        public static ClipTreeData Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    var data = JsonUtility.FromJson<ClipTreeData>(File.ReadAllText(FilePath));
                    if (data != null)
                    {
                        if (data.pool == null) data.pool = new List<string>();
                        if (data.nodes == null) data.nodes = new List<ClipNode>();
                        return data;
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[ClipTree] Could not read {FilePath}: {e.Message}. Starting empty.");
            }
            return new ClipTreeData();
        }

        public static void Save(ClipTreeData data)
        {
            try
            {
                string tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(data, true));
                if (File.Exists(FilePath)) File.Delete(FilePath);
                File.Move(tmp, FilePath);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[ClipTree] Could not save {FilePath}: {e.Message}");
            }
        }
    }
}
