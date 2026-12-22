using System.Collections.Generic;
using UnityEngine;

namespace NightShift.Characters
{
    /// <summary>
    /// Basic shapes drawn into white, anti-aliased sprites at runtime (tint them with Image.color).
    /// Textures stay readable so Image.alphaHitTestMinimumThreshold works (clicks pass through empty corners).
    /// </summary>
    public static class ShapeSprites
    {
        public static readonly string[] All =
            { "circle", "square", "rounded", "triangle", "dome", "ring", "star", "heart", "diamond" };

        private const int Size = 256;
        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache() => Cache.Clear();

        public static Sprite Get(string shape)
        {
            if (string.IsNullOrEmpty(shape) || System.Array.IndexOf(All, shape) < 0) shape = "square";
            if (Cache.TryGetValue(shape, out var s) && s != null) return s;

            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
            {
                name = "Shape_" + shape, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
            };
            var px = new Color32[Size * Size];
            float pixel = 2f / Size; // one texel in shape units ([-1, 1] across the texture)
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                // 3% margin so anti-aliased edges aren't clipped by the texture border
                float u = ((x + 0.5f) / Size * 2f - 1f) * 1.03f;
                float v = ((y + 0.5f) / Size * 2f - 1f) * 1.03f;
                float d = Distance(shape, u, v);
                byte a = (byte)(Mathf.Clamp01(0.5f - d / pixel) * 255f);
                px[y * Size + x] = new Color32(255, 255, 255, a);
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            s = Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), 100f);
            s.name = tex.name;
            Cache[shape] = s;
            return s;
        }

        /// <summary>Signed distance (negative inside) for a shape filling the [-1, 1] box.</summary>
        private static float Distance(string shape, float x, float y)
        {
            switch (shape)
            {
                case "circle":
                    return Mathf.Sqrt(x * x + y * y) - 1f;
                case "square":
                    return Mathf.Max(Mathf.Abs(x), Mathf.Abs(y)) - 1f;
                case "rounded":
                {
                    const float r = 0.35f;
                    float qx = Mathf.Abs(x) - (1f - r), qy = Mathf.Abs(y) - (1f - r);
                    float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude;
                    return outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
                }
                case "triangle":
                {
                    const float inv = 0.4472136f; // 1/sqrt(5)
                    float right = (2f * (x - 1f) + (y + 1f)) * inv;
                    float left = (-2f * (x + 1f) + (y + 1f)) * inv;
                    return Mathf.Max(Mathf.Max(right, left), -(y + 1f));
                }
                case "dome": // half ellipse, flat side down
                {
                    float ey = (y + 1f) * 0.5f;
                    return Mathf.Max(Mathf.Sqrt(x * x + ey * ey) - 1f, -(y + 1f));
                }
                case "ring":
                    return Mathf.Abs(Mathf.Sqrt(x * x + y * y) - 0.76f) - 0.24f;
                case "star":
                    return Star(x, y + 0.1f, 1f, 0.45f);
                case "heart":
                    return Heart(x * 0.62f, (y + 1f) * 0.55f - 0.02f) / 0.6f;
                case "diamond":
                    return (Mathf.Abs(x) + Mathf.Abs(y) - 1f) * 0.7071068f;
                default:
                    return Mathf.Max(Mathf.Abs(x), Mathf.Abs(y)) - 1f;
            }
        }

        // Inigo Quilez's exact 2D distance functions (iquilezles.org/articles/distfunctions2d).
        private static float Star(float px, float py, float r, float rf)
        {
            var k1 = new Vector2(0.809016994f, -0.587785252f);
            var k2 = new Vector2(-k1.x, k1.y);
            var p = new Vector2(Mathf.Abs(px), py);
            p -= 2f * Mathf.Max(Vector2.Dot(k1, p), 0f) * k1;
            p -= 2f * Mathf.Max(Vector2.Dot(k2, p), 0f) * k2;
            p.x = Mathf.Abs(p.x);
            p.y -= r;
            var ba = rf * new Vector2(-k1.y, k1.x) - new Vector2(0f, 1f);
            float h = Mathf.Clamp(Vector2.Dot(p, ba) / Vector2.Dot(ba, ba), 0f, r);
            return (p - ba * h).magnitude * Mathf.Sign(p.y * ba.x - p.x * ba.y);
        }

        private static float Heart(float px, float py)
        {
            var p = new Vector2(Mathf.Abs(px), py);
            if (p.y + p.x > 1f) return (p - new Vector2(0.25f, 0.75f)).magnitude - 0.35355339f;
            float a = (p - new Vector2(0f, 1f)).sqrMagnitude;
            float m = 0.5f * Mathf.Max(p.x + p.y, 0f);
            float b = (p - new Vector2(m, m)).sqrMagnitude;
            return Mathf.Sqrt(Mathf.Min(a, b)) * Mathf.Sign(p.x - p.y);
        }
    }
}
