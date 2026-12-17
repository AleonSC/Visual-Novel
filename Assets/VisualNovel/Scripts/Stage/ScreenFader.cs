using System.Collections;
using TMPro;
using UnityEngine;

namespace NightShift.Stage
{
    /// <summary>Full-screen black overlay used for fades, plus a title card for endings.</summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class ScreenFader : MonoBehaviour
    {
        [SerializeField] private TMP_Text titleLabel;

        private CanvasGroup group;

        public float Alpha => Group.alpha;
        private CanvasGroup Group => group != null ? group : (group = GetComponent<CanvasGroup>());

        private void Awake()
        {
            Group.blocksRaycasts = false;
            Group.interactable = false;
            if (titleLabel) titleLabel.alpha = 0f;
        }

        public void SetInstant(float alpha) => Group.alpha = alpha;

        public IEnumerator FadeTo(float target, float duration)
        {
            float from = Group.alpha;
            if (Mathf.Approximately(from, target) || duration <= 0f) { Group.alpha = target; yield break; }
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                Group.alpha = Mathf.Lerp(from, target, Mathf.SmoothStep(0, 1, t / duration));
                yield return null;
            }
            Group.alpha = target;
        }

        public IEnumerator ShowTitle(string text, float duration = 1.5f)
        {
            if (!titleLabel) yield break;
            titleLabel.text = text;
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                titleLabel.alpha = t / duration;
                yield return null;
            }
            titleLabel.alpha = 1f;
        }

        public void HideTitle()
        {
            if (titleLabel) titleLabel.alpha = 0f;
        }
    }
}
