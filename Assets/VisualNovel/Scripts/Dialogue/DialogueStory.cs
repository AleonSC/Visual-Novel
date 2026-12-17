using System.Collections.Generic;
using UnityEngine;

namespace NightShift.Dialogue
{
    /// <summary>A whole story: its first line plus an index of every line (for save/load lookups).</summary>
    [CreateAssetMenu(menuName = "Visual Novel/Dialogue Story", fileName = "Story")]
    public class DialogueStory : ScriptableObject
    {
        public string storyId = "night_shift";
        public DialogueLine startLine;
        public List<DialogueLine> lines = new List<DialogueLine>();

        private Dictionary<string, DialogueLine> lookup;

        public DialogueLine Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (lookup == null || lookup.Count != lines.Count)
            {
                lookup = new Dictionary<string, DialogueLine>();
                foreach (var l in lines)
                    if (l != null && !string.IsNullOrEmpty(l.id)) lookup[l.id] = l;
            }
            lookup.TryGetValue(id, out var line);
            return line;
        }

        private void OnValidate() => lookup = null;
    }
}
