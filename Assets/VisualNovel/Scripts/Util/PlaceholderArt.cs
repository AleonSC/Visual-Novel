using System.Collections.Generic;
using UnityEngine;

namespace NightShift.Util
{
    /// <summary>
    /// Generates placeholder sprites at runtime so the demo runs with zero art.
    /// Every generator is cached; replace with real sprites in the inspector whenever you have them.
    /// </summary>
    public static class PlaceholderArt
    {
        public enum HairStyle { Bob, Ponytail }

        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        // ---------- Characters ----------

        /// <summary>White, softly shaded bust silhouette. Tint it with Image.color.</summary>
        public static Sprite Silhouette(HairStyle hair)
        {
            string key = "sil_" + hair;
            if (TryGetCached(key, out var cached)) return cached;

            const int w = 512, h = 820;
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = x / (float)w, v = y / (float)h;
                float a = 0f;
                a = Mathf.Max(a, Ellipse(u, v, 0.5f, 0.10f, 0.46f, 0.42f, 0.012f));      // shoulders/torso
                a = Mathf.Max(a, Box(u, v, 0.5f, 0.55f, 0.065f, 0.08f, 0.01f));          // neck
                a = Mathf.Max(a, Ellipse(u, v, 0.5f, 0.72f, 0.125f, 0.105f, 0.01f));     // head
                if (hair == HairStyle.Bob)
                    a = Mathf.Max(a, Ellipse(u, v, 0.5f, 0.71f, 0.155f, 0.125f, 0.012f) * (v > 0.62f ? 1f : 0f));
                else
                {
                    a = Mathf.Max(a, Ellipse(u, v, 0.5f, 0.74f, 0.135f, 0.11f, 0.012f));
                    a = Mathf.Max(a, Ellipse(u, v, 0.37f, 0.80f, 0.05f, 0.05f, 0.01f)); // tied hair
                }
                if (v < 0.005f) a = 0f;

                // Vertical shading plus a cool rim on one side for a bit of depth.
                float shade = Mathf.Lerp(0.62f, 1f, v);
                float rim = Mathf.SmoothStep(0.0f, 1f, Mathf.InverseLerp(0.62f, 0.95f, u)) * 0.15f;
                float c = Mathf.Clamp01(shade + rim);
                px[y * w + x] = new Color(c, c, c, a);
            }
            return Cache[key] = MakeSprite(px, w, h, new Vector2(0.5f, 0f), key);
        }

        // ---------- Backgrounds ----------

        public static Sprite Background(string id)
        {
            string key = "bg_" + id;
            if (TryGetCached(key, out var cached)) return cached;

            const int w = 640, h = 360;
            var px = new Color[w * h];
            switch (id)
            {
                case "alley":
                    Gradient(px, w, h, new Color(0.015f, 0.02f, 0.05f), new Color(0.07f, 0.065f, 0.08f));
                    Rect(px, w, h, 0f, 0f, 1f, 0.22f, new Color(0.05f, 0.05f, 0.06f), 1f);          // wet asphalt
                    Rect(px, w, h, 0f, 0.22f, 1f, 1f, new Color(0.09f, 0.07f, 0.07f), 0.55f);       // brick wall
                    Rect(px, w, h, 0.40f, 0.22f, 0.56f, 0.70f, new Color(0.03f, 0.03f, 0.035f), 1f); // back door
                    Rect(px, w, h, 0.06f, 0.22f, 0.30f, 0.42f, new Color(0.08f, 0.12f, 0.10f), 1f); // dumpster
                    Glow(px, w, h, 0.62f, 0.82f, 0.22f, new Color(1f, 0.58f, 0.22f), 0.75f);       // sodium lamp
                    Glow(px, w, h, 0.62f, 0.10f, 0.25f, new Color(1f, 0.50f, 0.20f), 0.25f);       // reflection on wet ground
                    Glow(px, w, h, 0.62f, 0.83f, 0.02f, new Color(1f, 0.85f, 0.6f), 1f);           // bulb
                    break;

                case "beach":
                    Gradient(px, w, h, new Color(0.20f, 0.24f, 0.45f), new Color(0.95f, 0.62f, 0.42f));   // sunset sky
                    Rect(px, w, h, 0f, 0.25f, 1f, 0.45f, new Color(0.25f, 0.30f, 0.48f), 1f);       // sea
                    Rect(px, w, h, 0f, 0f, 1f, 0.25f, new Color(0.80f, 0.55f, 0.36f), 1f);          // sand
                    Glow(px, w, h, 0.63f, 0.47f, 0.30f, new Color(1f, 0.78f, 0.45f), 0.8f);       // low sun
                    Glow(px, w, h, 0.63f, 0.47f, 0.04f, new Color(1f, 0.95f, 0.8f), 1f);
                    break;

                case "breakroom":
                default:
                    Gradient(px, w, h, new Color(0.30f, 0.34f, 0.33f), new Color(0.50f, 0.55f, 0.53f));
                    Rect(px, w, h, 0f, 0f, 1f, 0.25f, new Color(0.22f, 0.22f, 0.24f), 1f);           // floor
                    Rect(px, w, h, 0.25f, 0.96f, 0.75f, 0.985f, new Color(0.95f, 1f, 0.97f), 1f);   // fluorescent tube
                    Glow(px, w, h, 0.5f, 1f, 0.55f, new Color(0.85f, 1f, 0.95f), 0.25f);
                    Rect(px, w, h, 0.06f, 0.25f, 0.20f, 0.78f, new Color(0.16f, 0.18f, 0.22f), 1f); // vending machine
                    Rect(px, w, h, 0.08f, 0.45f, 0.18f, 0.74f, new Color(0.55f, 0.75f, 0.85f), 0.8f);
                    Glow(px, w, h, 0.13f, 0.6f, 0.12f, new Color(0.5f, 0.8f, 1f), 0.3f);
                    Rect(px, w, h, 0.62f, 0.45f, 0.90f, 0.80f, new Color(0.04f, 0.05f, 0.09f), 1f); // dark window
                    Rect(px, w, h, 0.30f, 0.25f, 0.55f, 0.38f, new Color(0.35f, 0.30f, 0.26f), 1f); // table
                    break;
            }
            return Cache[key] = MakeSprite(px, w, h, new Vector2(0.5f, 0.5f), key);
        }

        // ---------- Effects ----------

        /// <summary>Soft round blob: white RGB, alpha falls off to the edge. Used for smoke and glow.</summary>
        public static Texture2D SoftCircleTexture(int size = 64, float hardness = 0f)
        {
            string key = "soft_" + size + "_" + hardness;
            if (TryGetCached(key, out var s)) return s.texture;
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - d);
                a = Mathf.Lerp(a * a, Mathf.SmoothStep(0, 1, a * 4f), hardness);
                px[y * size + x] = new Color(1, 1, 1, a);
            }
            var sprite = MakeSprite(px, size, size, new Vector2(0.5f, 0.5f), key);
            Cache[key] = sprite;
            return sprite.texture;
        }

        public static Sprite SoftCircle(int size = 64, float hardness = 0f)
        {
            SoftCircleTexture(size, hardness);
            return Cache["soft_" + size + "_" + hardness];
        }

        /// <summary>
        /// A cigarette lying along +X: tan filter at the pivot end (held in the fingers), white paper,
        /// and a short grey ash end where the ember sits. <paramref name="worldLength"/> sets its size.
        /// </summary>
        public static Sprite CigaretteStick(float worldLength = 0.62f)
        {
            const int w = 192, h = 22;
            string key = "cigarette_" + worldLength;
            if (TryGetCached(key, out var cached)) return cached;
            var filter = new Color(0.86f, 0.6f, 0.36f);
            var paper = new Color(0.96f, 0.95f, 0.92f);
            var ash = new Color(0.52f, 0.5f, 0.48f);
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float v = (y + 0.5f) / h * 2f - 1f;                   // -1..1 across the stick
                float edge = Mathf.Clamp01((0.82f - Mathf.Abs(v)) * h * 0.5f); // anti-aliased round edge
                float u = (float)x / w;
                Color c = u < 0.3f ? filter : u < 0.31f ? new Color(0.78f, 0.66f, 0.42f) : u < 0.94f ? paper : ash;
                if (u < 0.3f && ((x * 7 + y * 13) % 11) == 0) c *= 0.9f;   // cork speckle
                if (u >= 0.94f) c = Color.Lerp(c, new Color(0.3f, 0.28f, 0.27f), Mathf.InverseLerp(0.94f, 1f, u));
                float shade = 1f - 0.22f * Mathf.Max(0f, -v) + 0.06f * Mathf.Max(0f, v); // lit from above
                c = new Color(c.r * shade, c.g * shade, c.b * shade, edge);
                px[y * w + x] = c;
            }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = key, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            tex.SetPixels(px);
            tex.Apply();
            var sprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0f, 0.5f), w / Mathf.Max(0.05f, worldLength));
            sprite.name = key;
            Cache[key] = sprite;
            return sprite;
        }

        // Sprites made during Play mode are destroyed when Play mode ends. If domain reload is off
        // (Enter Play Mode Options), this static cache survives, so drop dead entries and rebuild them.
        private static bool TryGetCached(string key, out Sprite sprite)
        {
            if (Cache.TryGetValue(key, out sprite) && sprite != null && sprite.texture != null) return true;
            Cache.Remove(key);
            sprite = null;
            return false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache() => Cache.Clear();

        // ---------- helpers ----------

        private static Sprite MakeSprite(Color[] px, int w, int h, Vector2 pivot, string name)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            tex.SetPixels(px);
            tex.Apply();
            var sprite = Sprite.Create(tex, new Rect(0, 0, w, h), pivot, 100f);
            sprite.name = name;
            return sprite;
        }

        private static float Ellipse(float u, float v, float cx, float cy, float rx, float ry, float soft)
        {
            float dx = (u - cx) / rx, dy = (v - cy) / ry;
            float d = Mathf.Sqrt(dx * dx + dy * dy);
            return Mathf.Clamp01((1f - d) / (soft / Mathf.Min(rx, ry)));
        }

        private static float Box(float u, float v, float cx, float cy, float hx, float hy, float soft)
        {
            float dx = Mathf.Abs(u - cx) - hx, dy = Mathf.Abs(v - cy) - hy;
            return Mathf.Clamp01(-Mathf.Max(dx, dy) / soft);
        }

        private static void Gradient(Color[] px, int w, int h, Color top, Color bottom)
        {
            for (int y = 0; y < h; y++)
            {
                var c = Color.Lerp(bottom, top, y / (float)h);
                for (int x = 0; x < w; x++) px[y * w + x] = c;
            }
        }

        private static void Rect(Color[] px, int w, int h, float x0, float y0, float x1, float y1, Color c, float alpha)
        {
            for (int y = (int)(y0 * h); y < Mathf.Min(h, (int)(y1 * h)); y++)
            for (int x = (int)(x0 * w); x < Mathf.Min(w, (int)(x1 * w)); x++)
                px[y * w + x] = Color.Lerp(px[y * w + x], c, alpha);
        }

        private static void Glow(Color[] px, int w, int h, float cx, float cy, float radius, Color c, float intensity)
        {
            float aspect = w / (float)h;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dx = (x / (float)w - cx) * aspect, dy = y / (float)h - cy;
                float d = Mathf.Sqrt(dx * dx + dy * dy) / radius;
                if (d >= 1f) continue;
                float k = (1f - d) * (1f - d) * intensity;
                var p = px[y * w + x];
                px[y * w + x] = new Color(p.r + c.r * k, p.g + c.g * k, p.b + c.b * k, 1f);
            }
        }
    }
}
