using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace NightShift.Characters
{
    /// <summary>
    /// Draws a CharacterData as UI Images. The character's 600 x 800 stage is scaled to fit
    /// (and sit at the bottom of) whatever rect it is put in.
    /// </summary>
    public class CharacterRenderer : MonoBehaviour
    {
        private RectTransform stage;
        private RectTransform Self => (RectTransform)transform;

        /// <summary>The stage the shapes live on (600 x 800 units, origin at its centre).</summary>
        public RectTransform Stage => stage;
        public float Scale => stage != null ? stage.localScale.x : 1f;
        public readonly List<Image> Images = new List<Image>();

        /// <summary>Adds a renderer filling <paramref name="parent"/>.</summary>
        public static CharacterRenderer Create(Transform parent, string name = "Character")
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var r = go.AddComponent<CharacterRenderer>();
            r.stage = new GameObject("Stage", typeof(RectTransform)).GetComponent<RectTransform>();
            r.stage.SetParent(rt, false);
            r.stage.anchorMin = r.stage.anchorMax = new Vector2(0.5f, 0f);
            r.stage.pivot = new Vector2(0.5f, 0f);
            r.stage.sizeDelta = CharacterData.StageSize;
            r.Fit();
            return r;
        }

        public void Show(CharacterData data, bool raycast = false)
        {
            for (int i = stage.childCount - 1; i >= 0; i--)
            {
                var c = stage.GetChild(i).gameObject;
                c.SetActive(false);
                Destroy(c);
            }
            Images.Clear();
            if (data == null) return;
            foreach (var part in data.parts) Images.Add(MakePart(part, raycast));
        }

        public static void Apply(Image img, ShapePart part)
        {
            img.sprite = ShapeSprites.Get(part.shape);
            img.color = part.color;
            var rt = img.rectTransform;
            rt.anchoredPosition = part.position;
            rt.sizeDelta = new Vector2(Mathf.Max(1f, part.size.x), Mathf.Max(1f, part.size.y));
            rt.localEulerAngles = new Vector3(0f, 0f, part.rotation);
        }

        private Image MakePart(ShapePart part, bool raycast)
        {
            var go = new GameObject(part.shape, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(stage, false);
            var img = go.GetComponent<Image>();
            img.raycastTarget = raycast;
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            Apply(img, part);
            if (raycast) img.alphaHitTestMinimumThreshold = 0.5f;
            return img;
        }

        private void LateUpdate() => Fit();

        private void Fit()
        {
            if (stage == null) return;
            var size = Self.rect.size;
            if (size.x <= 0f || size.y <= 0f) return;
            float s = Mathf.Min(size.x / CharacterData.StageSize.x, size.y / CharacterData.StageSize.y);
            stage.localScale = new Vector3(s, s, 1f);
        }
    }
}
