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

    /// <summary>A short smoking movement: frames from the normal pose to the action, and where the lit end is in each.</summary>
    [Serializable]
    public class SmokingAction
    {
        public string name;
        public Sprite[] frames = new Sprite[0];
        [Tooltip("Lit end of the cigarette in each frame, from the bottom-centre (0,0 = none).")]
        public Vector2[] tips = new Vector2[0];
    }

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

        [Header("Smoking actions (optional): pack, light, drag, offer, reach")]
        [SerializeField] private List<SmokingAction> actions = new List<SmokingAction>();
        [SerializeField] private float actionFrameTime = 0.09f;

        [Header("Motion")]
        [SerializeField] private float slideDistance = 40f;
        [SerializeField] private float dimmedBrightness = 0.62f;

        private RectTransform rect;
        private RectTransform tipAnchor;
        private Image ghost;
        private SmokingAction current;
        private int frame = -1;
        private Coroutine actionRoutine;
        private Vector2 handBase, mouthBase;
        private float brightness = 1f, targetBrightness = 1f;
        private Color expressionTint = Color.white;
        private Coroutine motion;

        public bool IsVisible { get; private set; }
        public string CurrentExpression { get; private set; } = "neutral";
        public string CurrentPosition { get; private set; } = "center";
        public CigarettePose Cigarette { get; private set; }

        /// <summary>The smoking action being shown (or lowered), or "" for none.</summary>
        public string Action => current != null ? current.name : "";

        /// <summary>
        /// Where the lit end of the cigarette is right now. One object per character that moves with the
        /// pose and every action frame, so the ember just follows it.
        /// </summary>
        public RectTransform CigaretteAnchor => tipAnchor;

        public bool HasAction(string action) => Find(action) != null;

        private SmokingAction Find(string action) =>
            string.IsNullOrEmpty(action) ? null : actions.Find(a => a.name == action && a.frames != null && a.frames.Length > 0 && a.frames[0] != null);

        /// <summary>
        /// Moves into a smoking action ("" = back to the normal pose), frame by frame; a different action
        /// first lowers the current one. snap: jump straight to its last frame. Returns how long it takes.
        /// </summary>
        public float SetAction(string action, bool snap = false)
        {
            var target = Find(action);
            if (!string.IsNullOrEmpty(action) && target == null) return 0f;
            if (target == current && (target == null || frame == target.frames.Length - 1)) return 0f;
            if (actionRoutine != null) StopCoroutine(actionRoutine);
            actionRoutine = null;
            if (snap || !IsVisible || !isActiveAndEnabled)
            {
                if (IsVisible && isActiveAndEnabled && ghost) StartFade(image.sprite);
                current = target;
                frame = target != null ? target.frames.Length - 1 : -1;
                ApplyExpression(CurrentExpression);
                return 0f;
            }
            int steps = (current != null && current != target ? frame + 1 : 0) + (target != null ? target.frames.Length - (current == target ? frame + 1 : 0) : 0);
            actionRoutine = StartCoroutine(PlayAction(target));
            return steps * actionFrameTime;
        }

        private IEnumerator PlayAction(SmokingAction target)
        {
            var wait = new WaitForSeconds(actionFrameTime);
            if (current != null && current != target)
            {
                for (int i = frame - 1; i >= -1; i--)   // lower it back to the normal pose
                {
                    ShowFrame(current, i);
                    yield return wait;
                }
                current = null;
                frame = -1;
            }
            if (target != null)
            {
                for (int i = current == target ? frame + 1 : 0; i < target.frames.Length; i++)
                {
                    ShowFrame(target, i);
                    yield return wait;
                }
            }
            actionRoutine = null;
        }

        private void ShowFrame(SmokingAction a, int i)
        {
            if (ghost) StartFade(image.sprite);
            current = i >= 0 ? a : null;
            frame = i;
            ApplyExpression(CurrentExpression);
        }

        /// <summary>True when the current pose's sprite already draws the cigarette.</summary>
        public bool HasSmokingArt
        {
            get
            {
                if (current != null) return true; // action frames draw the cigarette (or none)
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
            tipAnchor = (RectTransform)new GameObject("CigaretteTip", typeof(RectTransform)).transform;
            tipAnchor.SetParent(transform, false);
            tipAnchor.anchorMin = tipAnchor.anchorMax = new Vector2(0.5f, 0f);
            // Old pose fading out on top of the new one when an action starts or ends.
            ghost = new GameObject("PoseCrossfade", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            var grt = ghost.rectTransform;
            grt.SetParent(image.transform, false);
            grt.anchorMin = Vector2.zero; grt.anchorMax = Vector2.one;
            grt.offsetMin = grt.offsetMax = Vector2.zero;
            ghost.raycastTarget = false;
            ghost.preserveAspect = true;
            ghost.enabled = false;
            group.alpha = 0f;
            ApplyExpression(CurrentExpression);
        }

        private void Update()
        {
            brightness = Mathf.MoveTowards(brightness, targetBrightness, Time.deltaTime * 2.5f);
            var c = baseColor * expressionTint;
            image.color = new Color(c.r * brightness, c.g * brightness, c.b * brightness, 1f);
            if (ghost && ghost.enabled) ghost.color = new Color(image.color.r, image.color.g, image.color.b, ghost.color.a);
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
            if (actionRoutine != null) StopCoroutine(actionRoutine);
            actionRoutine = null;
            current = null;
            frame = -1;
            if (ghost) ghost.enabled = false;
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
            PlaceTip();
        }

        private void ApplyExpression(string expression)
        {
            CurrentExpression = expression;
            var entry = expressions.Find(e => e.name == expression) ?? expressions.Find(e => e.name == "neutral");
            Sprite art = current != null && frame >= 0 ? current.frames[Mathf.Min(frame, current.frames.Length - 1)] : null;
            if (art == null && entry != null)
            {
                if (Cigarette == CigarettePose.Lips) art = entry.lipsSprite;
                if (art == null && Cigarette != CigarettePose.None) art = entry.smokingSprite;
                if (art == null) art = entry.sprite;
            }
            image.sprite = art != null ? art : PlaceholderArt.Silhouette(placeholderHair);
            PlaceTip();
            image.preserveAspect = true;
            expressionTint = entry != null ? entry.tint : Color.white;
            bool placeholder = art == null;
            if (placeholderLabel)
            {
                placeholderLabel.gameObject.SetActive(placeholder);
                placeholderLabel.text = $"{displayName}\n<size=70%>({expression})</size>";
            }
        }

        /// <summary>Puts the cigarette anchor on the lit end in the current pose / action frame.</summary>
        private void PlaceTip()
        {
            if (!tipAnchor) return;
            float side = CurrentPosition == "right" ? -1f : 1f;
            Vector2 p;
            if (current != null && frame >= 0 && frame < current.tips.Length && current.tips[frame] != Vector2.zero)
                p = current.tips[frame];
            else if (Cigarette == CigarettePose.Lips && HasLipsArt)
                p = lipsCigaretteTip;
            else
                p = handAnchor ? new Vector2(Mathf.Abs(handAnchor.anchoredPosition.x), handAnchor.anchoredPosition.y) : lipsCigaretteTip;
            tipAnchor.anchoredPosition = new Vector2(Mathf.Abs(p.x) * side, p.y);
        }

        private Coroutine fadeRoutine;

        private void StartFade(Sprite from)
        {
            if (fadeRoutine != null) StopCoroutine(fadeRoutine);
            fadeRoutine = StartCoroutine(Crossfade(from));
        }

        private IEnumerator Crossfade(Sprite from)
        {
            if (from == null) yield break;
            ghost.sprite = from;
            ghost.enabled = true;
            // The image is mirrored for the right-hand side by the art itself, so the ghost needs no flip.
            const float duration = 0.14f;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                var c = image.color;
                ghost.color = new Color(c.r, c.g, c.b, 1f - t / duration);
                yield return null;
            }
            ghost.enabled = false;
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
