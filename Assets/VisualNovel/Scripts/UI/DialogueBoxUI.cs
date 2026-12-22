using System.Collections;
using TMPro;
using UnityEngine;

namespace NightShift.UI
{
    /// <summary>The bottom text box: speaker name tag, typewriter body, and a blinking "continue" marker.</summary>
    public class DialogueBoxUI : MonoBehaviour
    {
        [SerializeField] private CanvasGroup group;
        [SerializeField] private GameObject nameBox;
        [SerializeField] private TMP_Text nameLabel;
        [SerializeField] private TMP_Text bodyLabel;
        [SerializeField] private TypewriterText typewriter;
        [SerializeField] private CanvasGroup continueIndicator;
        [SerializeField] private Color dialogueColor = new Color(0.94f, 0.92f, 0.88f);
        [SerializeField] private Color narrationColor = new Color(0.72f, 0.74f, 0.80f);

        private bool indicatorOn;
        private Coroutine fade;

        public TypewriterText Typewriter => typewriter;
        public bool IsShown => group.alpha > 0.5f;

        public void SetSpeaker(string displayName, Color nameColor)
        {
            nameBox.SetActive(true);
            nameLabel.text = displayName;
            nameLabel.color = nameColor;
            bodyLabel.fontStyle = FontStyles.Normal;
            bodyLabel.color = dialogueColor;
        }

        public void SetNarration()
        {
            nameBox.SetActive(false);
            bodyLabel.fontStyle = FontStyles.Italic;
            bodyLabel.color = narrationColor;
        }

        public void ShowIndicator(bool on)
        {
            indicatorOn = on;
            if (!on && continueIndicator != null) continueIndicator.alpha = 0f;
        }

        public void SetVisible(bool visible, float duration = 0.25f)
        {
            if (fade != null) StopCoroutine(fade);
            if (!isActiveAndEnabled || duration <= 0f) { group.alpha = visible ? 1f : 0f; return; }
            fade = StartCoroutine(FadeRoutine(visible ? 1f : 0f, duration));
        }

        private IEnumerator FadeRoutine(float to, float duration)
        {
            float from = group.alpha;
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                group.alpha = Mathf.Lerp(from, to, t / duration);
                yield return null;
            }
            group.alpha = to;
        }

        private void Update()
        {
            if (indicatorOn && continueIndicator != null)
                continueIndicator.alpha = 0.35f + 0.65f * Mathf.Abs(Mathf.Sin(Time.time * 2.2f));
        }
    }
}
