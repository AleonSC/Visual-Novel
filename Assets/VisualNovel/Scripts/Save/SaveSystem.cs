using System;
using System.IO;
using UnityEngine;

namespace NightShift.Save
{
    /// <summary>Plain JSON files in Application.persistentDataPath (one per slot).</summary>
    public static class SaveSystem
    {
        public static string PathFor(int slot) =>
            Path.Combine(Application.persistentDataPath, $"nightshift_save_{slot}.json");

        public static bool Exists(int slot = 0) => File.Exists(PathFor(slot));

        public static void Write(SaveData data, int slot = 0)
        {
            data.savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            string path = PathFor(slot);
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, JsonUtility.ToJson(data, true)); // write-then-swap: no half-written saves
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
            Debug.Log($"[Save] slot {slot} -> {path}");
        }

        public static SaveData Read(int slot = 0)
        {
            string path = PathFor(slot);
            if (!File.Exists(path)) return null;
            try
            {
                return JsonUtility.FromJson<SaveData>(File.ReadAllText(path));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Save] Could not read {path}: {e.Message}");
                return null;
            }
        }

        public static void Delete(int slot = 0)
        {
            if (Exists(slot)) File.Delete(PathFor(slot));
        }
    }
}
