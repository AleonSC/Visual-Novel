using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace NightShift.Characters
{
    /// <summary>One shape in a character. Position/size are in stage units (stage is 600 x 800, origin at its centre).</summary>
    [Serializable]
    public class ShapePart
    {
        public string shape = "circle";
        public Vector2 position;
        public Vector2 size = new Vector2(120f, 120f);
        public float rotation;
        public Color color = Color.white;

        public ShapePart Clone() => (ShapePart)MemberwiseClone();
    }

    /// <summary>A character built from shapes. Parts are drawn in list order (last on top).</summary>
    [Serializable]
    public class CharacterData
    {
        public static readonly Vector2 StageSize = new Vector2(600f, 800f);

        public int version = 1;
        public string id;
        public string name = "New character";
        public List<ShapePart> parts = new List<ShapePart>();

        /// <summary>A simple starting figure so a new character isn't a blank page.</summary>
        public static CharacterData Template(string name)
        {
            Color skin = new Color(0.96f, 0.78f, 0.64f), hair = new Color(0.3f, 0.2f, 0.16f),
                shirt = new Color(0.36f, 0.5f, 0.78f), ink = new Color(0.16f, 0.12f, 0.14f);
            var d = new CharacterData { name = name };
            d.parts.Add(new ShapePart { shape = "rounded", position = new Vector2(0f, -250f), size = new Vector2(380f, 330f), color = shirt });
            d.parts.Add(new ShapePart { shape = "square", position = new Vector2(0f, -90f), size = new Vector2(90f, 80f), color = skin });
            d.parts.Add(new ShapePart { shape = "circle", position = new Vector2(0f, 60f), size = new Vector2(290f, 310f), color = skin });
            d.parts.Add(new ShapePart { shape = "dome", position = new Vector2(0f, 150f), size = new Vector2(320f, 180f), color = hair });
            d.parts.Add(new ShapePart { shape = "circle", position = new Vector2(-55f, 60f), size = new Vector2(32f, 42f), color = ink });
            d.parts.Add(new ShapePart { shape = "circle", position = new Vector2(55f, 60f), size = new Vector2(32f, 42f), color = ink });
            d.parts.Add(new ShapePart { shape = "dome", position = new Vector2(0f, -15f), size = new Vector2(70f, 30f), rotation = 180f, color = ink });
            return d;
        }
    }

    /// <summary>Characters live at persistentDataPath/Characters/&lt;id&gt;.json.</summary>
    public static class CharacterStore
    {
        public static string Dir => Path.Combine(Application.persistentDataPath, "Characters");
        private static string FileFor(string id) => Path.Combine(Dir, id + ".json");

        public static List<CharacterData> LoadAll()
        {
            var list = new List<CharacterData>();
            if (!Directory.Exists(Dir)) return list;
            foreach (var f in Directory.GetFiles(Dir, "*.json"))
            {
                try
                {
                    var d = JsonUtility.FromJson<CharacterData>(File.ReadAllText(f));
                    if (d == null) continue;
                    d.id = Path.GetFileNameWithoutExtension(f);
                    if (d.parts == null) d.parts = new List<ShapePart>();
                    list.Add(d);
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[Characters] Could not read {f}: {e.Message}");
                }
            }
            return list.OrderBy(d => d.name, StringComparer.OrdinalIgnoreCase).ToList();
        }

        public static CharacterData Create(string name)
        {
            var d = CharacterData.Template(name);
            d.id = Guid.NewGuid().ToString("N").Substring(0, 12);
            Save(d);
            return d;
        }

        public static void Save(CharacterData d)
        {
            try
            {
                Directory.CreateDirectory(Dir);
                File.WriteAllText(FileFor(d.id), JsonUtility.ToJson(d, true));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Characters] Could not save '{d.name}': {e.Message}");
            }
        }

        public static void Delete(string id)
        {
            try { if (File.Exists(FileFor(id))) File.Delete(FileFor(id)); }
            catch (Exception e) { Debug.LogWarning($"[Characters] Could not delete: {e.Message}"); }
        }

        /// <summary>Name -> character (case-insensitive), for showing portraits next to dialogue.</summary>
        public static Dictionary<string, CharacterData> ByName()
        {
            var map = new Dictionary<string, CharacterData>(StringComparer.OrdinalIgnoreCase);
            foreach (var c in LoadAll())
                if (!string.IsNullOrWhiteSpace(c.name) && !map.ContainsKey(c.name.Trim())) map[c.name.Trim()] = c;
            return map;
        }
    }
}
