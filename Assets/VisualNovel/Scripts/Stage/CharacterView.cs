using System;
using System.Collections;
using System.Collections.Generic;
using NightShift.Util;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NightShift.Stage
{
    /// <summary>Where a character has the cigarette.</summary>
    public enum CigarettePose { None, Hand, Lips }

    [Serializable]
    public class CharacterExpression
    {
        public string name = "neutral";
        [Tooltip("Leave empty to use the placeholder silhouette.")]
        public Sprite sprite;
        [Tooltip("Shown while this character holds the cigarette. Leave empty to keep the normal sprite.")]
        public Sprite smokingSprite;
        [Tooltip("Shown while the cigarette hangs from this character's lips. Leave empty to use the smoking sprite.")]
        public Sprite lipsSprite;
        public Color tint = Color.white;
    }

    /// <summary>
    /// One on-screen character: show/hide with a soft slide, expression swaps,
    /// and dimming when someone else is talking. Works with no art (generated silhouette).
    /// </summary>
    public class CharacterView : MonoBehaviour
    {
        [Header("Identity")]
        public string characterId = "maya";
        public string displayName = "Maya";
        public Color nameColor = new Color(0.95f, 0.62f, 0.45f);

        [Header("Look")]
        [SerializeField] private Image image;
        [SerializeField] private CanvasGroup group;
        [SerializeField] private Color baseColor = new Color(0.75f, 0.45f, 0.38f);
        [SerializeField] private PlaceholderArt.HairStyle placeholderHair = PlaceholderArt.HairStyle.Bob;
        [SerializeField] private TMP_Text placeholderLabel;
        [SerializeField] private List<CharacterExpression> expressions = new List<CharacterExpression>();

        [Header("Anchors (for the cigarette and the smoke)")]
        public RectTransform handAnchor;
        public RectTransform mouthAnchor;
        [Tooltip("Lit end of the cigarette in the *_lips sprites, from the bottom-centre.")]
        [SerializeField] private Vector2 lipsCigaretteTip = new Vector2(47f, 580f);

        [Header("Motion")]
        [SerializeField] private float slideDistance = 40f;
        [SerializeField] private float dimmedBrightness = 0.62f;

        private RectTransform rect;
        private RectTransform lipsAnchor;
        private Vector2 handBase, mouthBase;
        private float brightness = 1f, targetBrightness = 1f;
        private Color expressionTint = Color.white;
        private Coroutine motion;

        public bool IsVisible { get; private set; }
        public string CurrentExpression { get; private set; } = "neutral";
        public string CurrentPosition { get; private set; } = "center";
        public CigarettePose Cigarette { get; private set; }

        /// <summary>Where the lit end of the cigarette is in the current pose.</summary>
        public RectTransform CigaretteAnchor => Cigarette == CigarettePose.Lips && HasLipsArt ? lipsAnchor : handAnchor;

        /// <summary>True when the current pose's sprite already draws the cigarette.</summary>
        public bool HasSmokingArt
        {
            get
            {
                var e = expressions.Find(x => x.name == CurrentExpression) ?? expressions.Find(x => x.name == "neutral");
                return e != null && (e.smokingSprite != null || (Cigarette == CigarettePose.Lips && e.lipsSprite != null));
            }
        }

        private bool HasLipsArt => expressions.Exists(e => e.lipsSprite != null);

        private void Awake()
        {
            rect = (RectTransform)transform;
            if (handAnchor) handBase = handAnchor.anchoredPosition;
            if (mouthAnchor) mouthBase = mouthAnchor.anchoredPosition;
            lipsAnchor = (RectTransform)new GameObject("LipsAnchor", typeof(RectTransform)).transform;
            lipsAnchor.SetParent(transform, false);
            lipsAnchor.anchorMin = lipsAnchor.anchorMax = new Vector2(0.5f, 0f);
            lipsAnchor.anchoredPosition = lipsCigaretteTip;
            group.alpha = 0f;
            ApplyExpression(CurrentExpression);
        }

        private void Update()
        {
            brightness = Mathf.MoveTowards(brightness, targetBrightness, Time.deltaTime * 2.5f);
            var c = baseColor * expressionTint;
            image.color = new Color(c.r * brightness, c.g * brightness, c.b * brightness, 1f);
        }

        public void Show(string position, string expression, float duration)
        {
            if (!string.IsNullOrEmpty(expression)) ApplyExpression(expression);
            SetPosition(position);
            IsVisible = true;
            Run(Fade(1f, duration, slideIn: true));
        }

        public void Hide(float duration)
        {
            IsVisible = false;
            Run(Fade(0f, duration, slideIn: false));
        }

        public void SetExpression(string expression)
        {
            if (string.IsNullOrEmpty(expression) || expression == CurrentExpression) return;
            ApplyExpression(expression);
            if (IsVisible && isActiveAndEnabled) StartCoroutine(Bob());
        }

        /// <summary>Switches between the relaxed pose, cigarette in hand and cigarette in the lips.</summary>
        public void SetCigarette(CigarettePose pose)
        {
            if (Cigarette == pose) return;
            Cigarette = pose;
            ApplyExpression(CurrentExpression);
        }

        public void SetHighlighted(bool speaking) => targetBrightness = speaking ? 1f : dimmedBrightness;

        /// <summary>Restore without animation (used by Load).</summary>
        public void ApplyInstant(bool visible, string position, string expression)
        {
            if (motion != null) StopCoroutine(motion);
            ApplyExpression(string.IsNullOrEmpty(expression) ? "neutral" : expression);
            SetPosition(position);
            IsVisible = visible;
            group.alpha = visible ? 1f : 0f;
            rect.anchoredPosition = Vector2.zero;
        }

        private void SetPosition(string position)
        {
            CurrentPosition = string.IsNullOrEmpty(position) ? CurrentPosition : position;
            float x = CurrentPosition == "left" ? 0.27f : CurrentPosition == "right" ? 0.73f : 0.5f;
            rect.anchorMin = rect.anchorMax = new Vector2(x, 0f);
            rect.pivot = new Vector2(0.5f, 0f);

            // Mirror hand/mouth anchors so the cigarette is always on the side facing the other person.
            float side = CurrentPosition == "right" ? -1f : 1f;
            if (handAnchor) handAnchor.anchoredPosition = new Vector2(Mathf.Abs(handBase.x) * side, handBase.y);
            if (mouthAnchor) mouthAnchor.anchoredPosition = new Vector2(Mathf.Abs(mouthBase.x) * side, mouthBase.y);
            if (lipsAnchor) lipsAnchor.anchoredPosition = new Vector2(Mathf.Abs(lipsCigaretteTip.x) * side, lipsCigaretteTip.y);
        }

        private void ApplyExpression(string expression)
        {
            CurrentExpression = expression;
            var entry = expressions.Find(e => e.name == expression) ?? expressions.Find(e => e.name == "neutral");
            Sprite art = null;
            if (entry != null)
            {
                if (Cigarette == CigarettePose.Lips) art = entry.lipsSprite;
                if (art == null && Cigarette != CigarettePose.None) art = entry.smokingSprite;
                if (art == null) art = entry.sprite;
            }
            image.sprite = art != null ? art : PlaceholderArt.Silhouette(placeholderHair);
            image.preserveAspect = true;
            expressionTint = entry != null ? entry.tint : Color.white;
            bool placeholder = art == null;
            if (placeholderLabel)
            {
                placeholderLabel.gameObject.SetActive(placeholder);
                placeholderLabel.text = $"{displayName}\n<size=70%>({expression})</size>";
            }
        }

        private void Run(IEnumerator routine)
        {
            if (motion != null) StopCoroutine(motion);
            if (!isActiveAndEnabled) return;
            motion = StartCoroutine(routine);
        }

        private IEnumerator Fade(float to, float duration, bool slideIn)
        {
            float from = group.alpha;
            float dir = CurrentPosition == "right" ? 1f : -1f;
            var start = slideIn && from < 0.01f ? new Vector2(slideDistance * dir, 0f) : rect.anchoredPosition;
            var end = slideIn ? Vector2.zero : new Vector2(slideDistance * dir * 0.5f, 0f);
            duration = Mathf.Max(0.01f, duration);
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0, 1, t / duration);
                group.alpha = Mathf.Lerp(from, to, k);
                rect.anchoredPosition = Vector2.Lerp(start, end, k);
                yield return null;
            }
            group.alpha = to;
            rect.anchoredPosition = slideIn ? Vector2.zero : end;
            motion = null;
        }

        private IEnumerator Bob()
        {
            var basePos = rect.anchoredPosition;
            for (float t = 0; t < 0.25f; t += Time.deltaTime)
            {
                rect.anchoredPosition = basePos + new Vector2(0f, Mathf.Sin(t / 0.25f * Mathf.PI) * 6f);
                yield return null;
            }
            rect.anchoredPosition = basePos;
        }
    }
}
