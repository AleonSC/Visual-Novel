using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace NightShift.ClipTree
{
    /// <summary>
    /// One entry in the tree. The root has parentId -1; everything else is a choice under its parent.
    /// A link (linkId > 0) has no clip of its own: choosing it jumps to another clip already in the tree,
    /// so branches can rejoin or loop back.
    /// </summary>
    [Serializable]
    public class ClipNode
    {
        public int id;
        public int parentId = -1;
        [Tooltip("File name in the clip library, or an absolute path (trees made before the library existed).")]
        public string clip;
        [Tooltip("Choice text the player clicks to play this clip.")]
        public string label;
        [Tooltip("Shown after the clip ends, before its choices. One text box per line; \"Name: text\" adds a speaker.")]
        [TextArea] public string dialogue;
        [Tooltip("If > 0, this choice jumps to that node instead of playing a clip of its own.")]
        public int linkId;

        public bool IsRoot => parentId < 0;
        public bool IsLink => linkId > 0;
        public string FullPath => ClipLibrary.Resolve(clip);
        public bool FileExists => IsLink || (!string.IsNullOrEmpty(clip) && File.Exists(FullPath));
    }

    /// <summary>One story: its clip pool plus the branching tree built from it. Saved as JSON.</summary>
    [Serializable]
    public class ClipTreeData
    {
        public int version = 2;
        public string id;
        public string title = "Untitled story";
        public int nextId = 1;
        public string lastFolder;
        public List<string> pool = new List<string>();
        public List<ClipNode> nodes = new List<ClipNode>();

        public ClipNode Root => nodes.Find(n => n.IsRoot);
        public ClipNode Get(int id) => nodes.Find(n => n.id == id);
        public List<ClipNode> Children(int id) => nodes.FindAll(n => n.parentId == id && n.id != id);
        public int ClipCount => nodes.Count(n => !n.IsLink);

        /// <summary>The node a link points at, or the node itself.</summary>
        public ClipNode Resolve(ClipNode node) => node != null && node.IsLink ? Get(node.linkId) : node;

        public ClipNode Add(int parentId, string clip)
        {
            var node = new ClipNode { id = nextId++, parentId = parentId, clip = clip, label = PrettyName(clip) };
            nodes.Add(node);
            return node;
        }

        public ClipNode AddLink(int parentId, ClipNode target)
        {
            target = Resolve(target);
            var node = new ClipNode
            {
                id = nextId++, parentId = parentId, linkId = target.id,
                label = target.IsRoot ? "Start over" : target.label,
            };
            nodes.Add(node);
            return node;
        }

        /// <summary>Removes the node, every branch under it, and any links that pointed into what was removed.</summary>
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
            var alive = new HashSet<int>(nodes.Select(n => n.id));
            nodes.RemoveAll(n => n.IsLink && !alive.Contains(n.linkId));
        }

        /// <summary>Adds clips to the pool, skipping ones already there. Returns how many were new.</summary>
        public int AddToPool(IEnumerable<string> clips)
        {
            int added = 0;
            foreach (var c in clips)
                if (!pool.Contains(c)) { pool.Add(c); added++; }
            return added;
        }

        /// <summary>"night_walk-02.mp4" -> "night walk 02"</summary>
        public static string PrettyName(string path)
        {
            if (string.IsNullOrEmpty(path)) return "(no clip)";
            return Path.GetFileNameWithoutExtension(path).Replace('_', ' ').Replace('-', ' ').Trim();
        }
    }

    /// <summary>
    /// The game's own copy of imported clips, at persistentDataPath/ClipLibrary, shared by every story.
    /// Copying means stories keep working if the originals are moved or deleted.
    /// </summary>
    public static class ClipLibrary
    {
        public static string Dir => Path.Combine(Application.persistentDataPath, "ClipLibrary");

        /// <summary>Library file name -> full path. Absolute paths (older trees) pass through.</summary>
        public static string Resolve(string clip)
        {
            if (string.IsNullOrEmpty(clip)) return "";
            return Path.IsPathRooted(clip) ? clip : Path.Combine(Dir, clip);
        }

        /// <summary>
        /// Copies a file into the library and returns its library name. Thread-safe (no Unity API):
        /// call it from a worker thread for big files. A same-named file of the same size is reused.
        /// </summary>
        public static string Import(string source, string libraryDir)
        {
            Directory.CreateDirectory(libraryDir);
            string full = Path.GetFullPath(source);
            if (string.Equals(Path.GetDirectoryName(full), Path.GetFullPath(libraryDir), StringComparison.OrdinalIgnoreCase))
                return Path.GetFileName(full); // already in the library

            string name = Path.GetFileName(full);
            string stem = Path.GetFileNameWithoutExtension(name), ext = Path.GetExtension(name);
            long size = new FileInfo(full).Length;
            for (int n = 2; ; n++)
            {
                string dest = Path.Combine(libraryDir, name);
                if (!File.Exists(dest))
                {
                    string tmp = dest + ".part";
                    File.Copy(full, tmp, true);
                    File.Move(tmp, dest);
                    return name;
                }
                if (new FileInfo(dest).Length == size) return name; // same clip imported before
                name = $"{stem} ({n}){ext}";
            }
        }
    }

    /// <summary>Which story the ClipTree scene should open (set by the main menu before loading it).</summary>
    public static class ClipTreeLaunch
    {
        public static string TreeId;
        public static bool PlayOnStart;
    }

    /// <summary>Stories live at persistentDataPath/ClipTrees/&lt;id&gt;.json.</summary>
    public static class ClipTreeStore
    {
        private const string LastKey = "ClipTree.LastOpened";

        public static string Dir => Path.Combine(Application.persistentDataPath, "ClipTrees");
        private static string LegacyFile => Path.Combine(Application.persistentDataPath, "clip_tree.json");
        private static string FileFor(string id) => Path.Combine(Dir, id + ".json");

        public static string LastOpened
        {
            get => PlayerPrefs.GetString(LastKey, "");
            set { PlayerPrefs.SetString(LastKey, value ?? ""); PlayerPrefs.Save(); }
        }

        /// <summary>All stories, sorted by title.</summary>
        public static List<ClipTreeData> LoadAll()
        {
            MigrateLegacy();
            var list = new List<ClipTreeData>();
            if (!Directory.Exists(Dir)) return list;
            foreach (var f in Directory.GetFiles(Dir, "*.json"))
            {
                var d = Read(f);
                if (d != null) list.Add(d);
            }
            return list.OrderBy(d => d.title, StringComparer.OrdinalIgnoreCase).ToList();
        }

        public static ClipTreeData Load(string id)
        {
            MigrateLegacy();
            return string.IsNullOrEmpty(id) ? null : Read(FileFor(id));
        }

        public static ClipTreeData Create(string title)
        {
            var d = new ClipTreeData { id = Guid.NewGuid().ToString("N").Substring(0, 12), title = title };
            Save(d);
            return d;
        }

        public static void Save(ClipTreeData data)
        {
            try
            {
                Directory.CreateDirectory(Dir);
                string path = FileFor(data.id), tmp = path + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(data, true));
                if (File.Exists(path)) File.Delete(path);
                File.Move(tmp, path);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[ClipTree] Could not save story '{data.title}': {e.Message}");
            }
        }

        public static void Delete(string id)
        {
            try { if (File.Exists(FileFor(id))) File.Delete(FileFor(id)); }
            catch (Exception e) { Debug.LogWarning($"[ClipTree] Could not delete story: {e.Message}"); }
        }

        private static ClipTreeData Read(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                var d = JsonUtility.FromJson<ClipTreeData>(File.ReadAllText(path));
                if (d == null) return null;
                d.id = Path.GetFileNameWithoutExtension(path); // the file name is the id
                if (d.pool == null) d.pool = new List<string>();
                if (d.nodes == null) d.nodes = new List<ClipNode>();
                if (string.IsNullOrEmpty(d.title)) d.title = "Untitled story";
                return d;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[ClipTree] Could not read {path}: {e.Message}");
                return null;
            }
        }

        /// <summary>The single clip_tree.json from before multiple stories becomes the first story.</summary>
        private static void MigrateLegacy()
        {
            try
            {
                if (!File.Exists(LegacyFile)) return;
                Directory.CreateDirectory(Dir);
                var d = JsonUtility.FromJson<ClipTreeData>(File.ReadAllText(LegacyFile));
                if (d != null && d.nodes != null && d.nodes.Count + (d.pool?.Count ?? 0) > 0)
                {
                    d.id = "first_story";
                    d.title = "My first story";
                    if (!File.Exists(FileFor(d.id))) File.WriteAllText(FileFor(d.id), JsonUtility.ToJson(d, true));
                }
                string done = LegacyFile + ".migrated";
                if (File.Exists(done)) File.Delete(done);
                File.Move(LegacyFile, done);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[ClipTree] Could not migrate clip_tree.json: {e.Message}");
            }
        }
    }
}
