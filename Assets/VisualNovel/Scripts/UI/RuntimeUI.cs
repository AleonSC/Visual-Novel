using System;
using NightShift.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace NightShift.UI
{
    /// <summary>
    /// Builds plain uGUI pieces from code. Used by screens that construct themselves at runtime
    /// (main menu, Clip Tree), so their scenes need nothing but one component.
    /// </summary>
    public static class RuntimeUI
    {
        public static readonly Color Backdrop = new Color(0.03f, 0.032f, 0.045f, 1f);
        public static readonly Color PanelColor = new Color(0.06f, 0.065f, 0.085f, 0.96f);
        public static readonly Color ButtonColor = new Color(0.14f, 0.15f, 0.2f, 0.96f);
        public static readonly Color Accent = new Color(1f, 0.62f, 0.3f);
        public static readonly Color Dim = new Color(1f, 1f, 1f, 0.55f);

        // ---------- scene plumbing ----------

        /// <summary>Adds a black camera and an EventSystem if the scene has none.</summary>
        public static void EnsureCameraAndEventSystem()
        {
            if (Object.FindObjectOfType<Camera>() == null)
            {
                var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
                var cam = camGo.AddComponent<Camera>();
                cam.orthographic = true;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.black;
                camGo.transform.position = new Vector3(0f, 0f, -10f);
                camGo.AddComponent<AudioListener>();
            }
            if (Object.FindObjectOfType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
                es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
                es.AddComponent<StandaloneInputModule>();
#endif
            }
        }

        public static Canvas MakeCanvas(string name, int order)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            return canvas;
        }

        // ---------- elements ----------

        public static RectTransform MakeRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static Image MakeImage(string name, Transform parent, Color color, bool raycast = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = raycast;
            return img;
        }

        public static TextMeshProUGUI MakeText(string name, Transform parent, string text, float size,
            TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.text = text;
            t.fontSize = size;
            t.alignment = align;
            t.color = Color.white;
            t.raycastTarget = false;
            return t;
        }

        public static Button MakeButton(string name, Transform parent, string label, Action onClick,
            float fontSize = 26f, TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            var img = MakeImage(name, parent, ButtonColor, true);
            var button = img.gameObject.AddComponent<Button>();
            var colors = button.colors;
            colors.normalColor = new Color(0.78f, 0.78f, 0.82f);
            colors.highlightedColor = Color.white;
            colors.selectedColor = new Color(0.78f, 0.78f, 0.82f);
            colors.pressedColor = new Color(0.85f, 0.7f, 0.55f);
            colors.disabledColor = new Color(0.4f, 0.4f, 0.45f, 0.6f);
            colors.fadeDuration = 0.12f;
            button.colors = colors;

            var text = MakeText("Label", img.transform, label, fontSize, align);
            Stretch(text.rectTransform, 18f, 4f, 18f, 4f);
            text.overflowMode = TextOverflowModes.Ellipsis;
            if (onClick != null)
                button.onClick.AddListener(() =>
                {
                    VNInput.ClearSelection();
                    onClick();
                });
            return button;
        }

        public static TMP_Text LabelOf(Button button) => button.GetComponentInChildren<TMP_Text>(true);

        public static TMP_InputField MakeInput(string name, Transform parent, string placeholder, float size = 26f,
            bool multiline = false)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.SetActive(false); // wire everything before TMP_InputField.OnEnable runs
            go.transform.SetParent(parent, false);
            var bg = go.AddComponent<Image>();
            bg.color = new Color(0.02f, 0.02f, 0.03f, 0.95f);

            var area = MakeRect("Text Area", go.transform);
            Stretch(area, 16f, multiline ? 10f : 4f, 16f, multiline ? 10f : 4f);
            area.gameObject.AddComponent<RectMask2D>();

            var align = multiline ? TextAlignmentOptions.TopLeft : TextAlignmentOptions.MidlineLeft;
            var text = MakeText("Text", area, "", size, align);
            Stretch(text.rectTransform);
            var ph = MakeText("Placeholder", area, placeholder, size, align);
            Stretch(ph.rectTransform);
            ph.color = new Color(1f, 1f, 1f, 0.3f);
            ph.fontStyle = FontStyles.Italic;

            var input = go.AddComponent<TMP_InputField>();
            input.targetGraphic = bg;
            input.textViewport = area;
            input.textComponent = text;
            input.placeholder = ph;
            input.lineType = multiline ? TMP_InputField.LineType.MultiLineNewline : TMP_InputField.LineType.SingleLine;
            go.SetActive(true);
            return input;
        }

        /// <summary>A horizontal slider with a label on its left. <paramref name="onChange"/> gets the new value.</summary>
        public static Slider MakeSlider(string name, Transform parent, string label, float min, float max,
            Action<float> onChange, float labelWidth = 120f)
        {
            var row = MakeRect(name, parent);
            var text = MakeText("Label", row, label, 22);
            Anchor(text.rectTransform, 0f, 0f, 0f, 1f);
            text.rectTransform.sizeDelta = new Vector2(labelWidth, 0f);
            text.rectTransform.pivot = new Vector2(0f, 0.5f);
            text.rectTransform.anchoredPosition = Vector2.zero;
            text.color = Dim;

            var go = new GameObject("Slider", typeof(RectTransform));
            go.SetActive(false);
            go.transform.SetParent(row, false);
            Stretch((RectTransform)go.transform, labelWidth + 8f, 0f, 6f, 0f);

            var bg = MakeImage("Background", go.transform, new Color(0f, 0f, 0f, 0.5f), true);
            Anchor(bg.rectTransform, 0f, 0.4f, 1f, 0.6f);
            var fillArea = MakeRect("Fill Area", go.transform);
            Anchor(fillArea, 0f, 0.4f, 1f, 0.6f, 4f, 0f, 12f, 0f);
            var fill = MakeImage("Fill", fillArea, new Color(Accent.r, Accent.g, Accent.b, 0.7f));
            fill.rectTransform.sizeDelta = new Vector2(8f, 0f);
            var handleArea = MakeRect("Handle Slide Area", go.transform);
            Stretch(handleArea, 10f, 0f, 10f, 0f);
            var handle = MakeImage("Handle", handleArea, Color.white, true);
            handle.rectTransform.sizeDelta = new Vector2(20f, 0f);
            handle.rectTransform.anchorMin = new Vector2(0f, 0.15f);
            handle.rectTransform.anchorMax = new Vector2(0f, 0.85f);

            var slider = go.AddComponent<Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = min;
            slider.maxValue = max;
            if (onChange != null) slider.onValueChanged.AddListener(v => onChange(v));
            go.SetActive(true);
            return slider;
        }

        /// <summary>A scroll area. With <paramref name="list"/>, content is a vertical auto-sized list.</summary>
        public static ScrollRect MakeScroll(string name, Transform parent, out RectTransform content, bool list,
            bool horizontal = false)
        {
            var root = MakeImage(name, parent, new Color(0f, 0f, 0f, 0.25f), true);
            var scroll = root.gameObject.AddComponent<ScrollRect>();
            var viewport = MakeRect("Viewport", root.transform);
            Stretch(viewport);
            viewport.gameObject.AddComponent<RectMask2D>();

            content = MakeRect("Content", viewport);
            content.pivot = new Vector2(0f, 1f);
            if (list)
            {
                content.anchorMin = new Vector2(0f, 1f);
                content.anchorMax = new Vector2(1f, 1f);
                content.offsetMin = content.offsetMax = Vector2.zero;
                var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
                layout.padding = new RectOffset(8, 8, 8, 8);
                layout.spacing = 8f;
                layout.childControlWidth = true;
                layout.childControlHeight = true;
                layout.childForceExpandWidth = true;
                layout.childForceExpandHeight = false;
                var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
                fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            }
            else
            {
                content.anchorMin = content.anchorMax = new Vector2(0f, 1f);
                content.anchoredPosition = Vector2.zero;
            }

            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = horizontal;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;
            return scroll;
        }

        public static VerticalLayoutGroup VerticalLayout(Component c, int padding, float spacing,
            TextAnchor align = TextAnchor.UpperLeft)
        {
            var l = c.gameObject.AddComponent<VerticalLayoutGroup>();
            l.padding = new RectOffset(padding, padding, padding, padding);
            l.spacing = spacing;
            l.childAlignment = align;
            l.childControlWidth = true;
            l.childControlHeight = true;
            l.childForceExpandWidth = true;
            l.childForceExpandHeight = false;
            return l;
        }

        public static HorizontalLayoutGroup HorizontalLayout(Component c, int padding, float spacing,
            TextAnchor align = TextAnchor.MiddleLeft)
        {
            var l = c.gameObject.AddComponent<HorizontalLayoutGroup>();
            l.padding = new RectOffset(padding, padding, padding, padding);
            l.spacing = spacing;
            l.childAlignment = align;
            l.childControlWidth = true;
            l.childControlHeight = true;
            l.childForceExpandWidth = false;
            l.childForceExpandHeight = true;
            return l;
        }

        /// <summary>Sets layout sizes. Pass a negative value to leave one alone.</summary>
        public static LayoutElement Size(Component c, float preferredWidth = -1f, float preferredHeight = -1f,
            float flexibleWidth = -1f, float flexibleHeight = -1f)
        {
            var le = c.GetComponent<LayoutElement>();
            if (le == null) le = c.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = preferredWidth;
            le.preferredHeight = preferredHeight;
            if (preferredHeight >= 0f) le.minHeight = preferredHeight;
            le.flexibleWidth = flexibleWidth;
            le.flexibleHeight = flexibleHeight;
            return le;
        }

        // ---------- rect helpers ----------

        public static void Stretch(RectTransform rt) => Stretch(rt, 0f, 0f, 0f, 0f);

        /// <summary>Fill the parent, inset by left/bottom/right/top.</summary>
        public static void Stretch(RectTransform rt, float left, float bottom, float right, float top) =>
            Anchor(rt, 0f, 0f, 1f, 1f, left, bottom, right, top);

        /// <summary>Anchor to a fraction of the parent, inset by left/bottom/right/top.</summary>
        public static void Anchor(RectTransform rt, float minX, float minY, float maxX, float maxY,
            float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
        {
            rt.anchorMin = new Vector2(minX, minY);
            rt.anchorMax = new Vector2(maxX, maxY);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        /// <summary>Destroys all children (hidden first, so layout groups ignore them this frame).</summary>
        public static void ClearChildren(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--)
            {
                var child = t.GetChild(i).gameObject;
                child.SetActive(false);
                Object.Destroy(child);
            }
        }
    }
}
