using System;

namespace NightShift.Dialogue
{
    public enum StageCommandType
    {
        Background,     // target = background id, duration = fade time
        ShowCharacter,  // target = character id, position = left/center/right, value = expression
        HideCharacter,  // target = character id
        Expression,     // target = character id, value = expression
        Ambient,        // target = ambient profile id
        Ember,          // target = character id holding the cigarette, or "off"; value = "lips" to hang it from the mouth
        Puff,           // target = character id who takes a drag / exhales
        Sfx,            // target = sfx id
        Wait,           // duration = seconds
        FadeOut,        // fade to black
        FadeIn,         // fade from black
        Closeness,      // value = "+2" / "-1"
        Light           // target = character id lighting their own cigarette; value = "hand" / "lips" / "off"
    }

    /// <summary>A staging instruction that runs when a DialogueLine starts, before its text types out.</summary>
    [Serializable]
    public class StageCommand
    {
        public StageCommandType type;
        public string target;
        public string value;
        public string position;
        public float duration = -1f; // < 0 means "use the default"

        public float DurationOr(float fallback) => duration >= 0f ? duration : fallback;

        public override string ToString() => $"{type} {target} {position} {value} {(duration >= 0 ? duration.ToString() : "")}".Trim();
    }
}
