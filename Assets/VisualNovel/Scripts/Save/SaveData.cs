using System;
using System.Collections.Generic;

namespace NightShift.Save
{
    [Serializable]
    public class CharacterSnapshot
    {
        public string id;
        public bool visible;
        public string position;
        public string expression;
    }

    /// <summary>Everything needed to rebuild the stage exactly as it looked.</summary>
    [Serializable]
    public class StageSnapshot
    {
        public string background;
        public string ambient;
        public string emberHolder;
        public bool emberInLips;
        public List<string> ownCigarettes = new List<string>(); // "maya" or "maya:lips"
        public List<CharacterSnapshot> characters = new List<CharacterSnapshot>();
    }

    [Serializable]
    public class SaveData
    {
        public int version = 1;
        public string storyId;
        public string lineId;
        public int closeness;
        public string savedAt;
        public StageSnapshot stage = new StageSnapshot();
    }
}
