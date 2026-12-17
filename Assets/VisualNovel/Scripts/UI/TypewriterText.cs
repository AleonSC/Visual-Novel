using System.Collections;
using TMPro;
using UnityEngine;

namespace NightShift.UI
{
    /// <summary>
    /// Reveals a TMP text character by character. Rich-text tags are respected
    /// because it drives maxVisibleCharacters instead of slicing the string.
    /// Punctuation adds small pauses for slow, breathy pacing.
    /// </summary>
    [RequireComponent(typeof(TMP_Text))]
    public class TypewriterText : MonoBehaviour
    {
        [SerializeField] private float charactersPerSecond = 34f;
        [SerializeField] private float commaPause = 0.08f;
        [SerializeField] private float sentencePause = 0.28f;
        [SerializeField] private float ellipsisPause = 0.45f;

        private TMP_Text label;
        private Coroutine routine;

        public bool IsTyping { get; private set; }

        private void Awake() => label = GetComponent<TMP_Text>();

        public void Play(string text)
        {
            if (label == null) label = GetComponent<TMP_Text>();
            if (routine != null) StopCoroutine(routine);
            label.text = text;
            label.maxVisibleCharacters = 0;
            label.ForceMeshUpdate();
            routine = StartCoroutine(TypeRoutine());
        }

        /// <summary>Show the whole line immediately.</summary>
        public void Complete()
        {
            if (routine != null) StopCoroutine(routine);
            routine = null;
            label.maxVisibleCharacters = int.MaxValue;
            IsTyping = false;
        }

        public void Clear()
        {
            if (routine != null) StopCoroutine(routine);
            routine = null;
            IsTyping = false;
            if (label == null) label = GetComponent<TMP_Text>();
            label.text = string.Empty;
        }

        private IEnumerator TypeRoutine()
        {
            IsTyping = true;
            var info = label.textInfo;
            int total = info.characterCount;
            float delay = 1f / Mathf.Max(1f, charactersPerSecond);

            for (int i = 0; i < total; i++)
            {
                label.maxVisibleCharacters = i + 1;
                char c = info.characterInfo[i].character;
                char prevChar = i > 0 ? info.characterInfo[i - 1].character : ' ';
                char nextChar = i + 1 < total ? info.characterInfo[i + 1].character : ' ';

                float wait = delay;
                if (c == ',' || c == ';')
                    wait += commaPause;
                else if (c == '.' && nextChar == '.')
                    wait += 0f; // middle of "..."
                else if (c == '.' && prevChar == '.')
                    wait += ellipsisPause; // end of "..."
                else if ((c == '.' || c == '!' || c == '?') && char.IsWhiteSpace(nextChar))
                    wait += sentencePause;

                yield return new WaitForSeconds(wait);
            }

            label.maxVisibleCharacters = int.MaxValue;
            IsTyping = false;
            routine = null;
        }
    }
}
