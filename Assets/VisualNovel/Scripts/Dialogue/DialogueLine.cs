using System;
using System.Collections.Generic;
using NightShift.Core;
using UnityEngine;

namespace NightShift.Dialogue
{
    [Serializable]
    public class TextVariant
    {
        public ClosenessCondition condition;
        [TextArea(2, 5)] public string text;
    }

    [Serializable]
    public class DialogueChoice
    {
        [TextArea(1, 3)] public string text;
        [Tooltip("Added to closeness when picked (can be negative).")]
        public int closenessDelta;
        public DialogueLine next;
        [Tooltip("Only offered when this is true. Leave on 'Always' for an unconditional choice.")]
        public ClosenessCondition requires;
    }

    [Serializable]
    public class AffinityRoute
    {
        public ClosenessCondition condition;
        public DialogueLine target;
    }

    /// <summary>
    /// One node of the story: who speaks, how they look, what they say, and where it goes next.
    /// Resolution order for "where next": choices -> routes (first match) -> next -> end of story.
    /// </summary>
    [CreateAssetMenu(menuName = "Visual Novel/Dialogue Line", fileName = "Line")]
    public class DialogueLine : ScriptableObject
    {
        [Tooltip("Unique id. Used by save files, so keep it stable.")]
        public string id;

        [Tooltip("Character id (\"maya\", \"dana\"). Empty = narration.")]
        public string speaker;

        [Tooltip("Expression applied to the speaker when this line starts. Empty = keep current.")]
        public string expression;

        [TextArea(2, 5)] public string text;

        [Tooltip("Alternate text picked by closeness. First match wins; falls back to Text.")]
        public List<TextVariant> variants = new List<TextVariant>();

        [Tooltip("Staging that runs before the text: backgrounds, characters, audio, smoke...")]
        public List<StageCommand> commands = new List<StageCommand>();

        [Header("Flow")]
        public DialogueLine next;
        public List<DialogueChoice> choices = new List<DialogueChoice>();
        public List<AffinityRoute> routes = new List<AffinityRoute>();

        [Tooltip("If set and this line has nowhere to go, the story ends with this title card.")]
        public string endingTitle;

        public bool IsNarration => string.IsNullOrEmpty(speaker);

        public string ResolveText(int closeness)
        {
            int i = ResolveVariant(closeness);
            return i < 0 ? text : variants[i].text;
        }

        /// <summary>Index of the variant shown at this closeness, or -1 for the main text.</summary>
        public int ResolveVariant(int closeness)
        {
            for (int i = 0; i < variants.Count; i++)
                if (variants[i].condition.Evaluate(closeness)) return i;
            return -1;
        }

        public List<DialogueChoice> AvailableChoices(int closeness)
        {
            var list = new List<DialogueChoice>();
            foreach (var c in choices)
                if (c.requires.Evaluate(closeness)) list.Add(c);
            return list;
        }

        public DialogueLine ResolveNext(int closeness)
        {
            foreach (var r in routes)
                if (r.target != null && r.condition.Evaluate(closeness)) return r.target;
            return next;
        }
    }
}
