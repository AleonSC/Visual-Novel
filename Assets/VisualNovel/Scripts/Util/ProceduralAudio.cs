using UnityEngine;

namespace NightShift.Util
{
    /// <summary>
    /// Placeholder sounds synthesized at startup, so the ambient layer works before you
    /// have real recordings. Loops are cross-faded at the seam so they repeat without clicks.
    /// </summary>
    public static class ProceduralAudio
    {
        private const int Rate = 44100;

        /// <summary>Mains hum + fluorescent buzz.</summary>
        public static AudioClip Hum(float seconds = 8f)
        {
            int n = (int)(seconds * Rate);
            int fade = Rate / 2;
            var data = new float[n + fade];
            var rng = new System.Random(1);
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                float s = 0.50f * Mathf.Sin(2 * Mathf.PI * 60f * t)
                        + 0.22f * Mathf.Sin(2 * Mathf.PI * 120f * t)
                        + 0.10f * Mathf.Sin(2 * Mathf.PI * 180f * t)
                        + 0.04f * Mathf.Sign(Mathf.Sin(2 * Mathf.PI * 120f * t)); // ballast buzz
                s *= 1f + 0.08f * Mathf.Sin(2 * Mathf.PI * 0.25f * t);
                s += ((float)rng.NextDouble() * 2f - 1f) * 0.01f;
                data[i] = s * 0.35f;
            }
            return Make("Hum (procedural)", Loop(data, n, fade));
        }

        /// <summary>Distant traffic: filtered brown noise with slow swells like cars passing.</summary>
        public static AudioClip Traffic(float seconds = 16f)
        {
            int n = (int)(seconds * Rate);
            int fade = Rate;
            var data = new float[n + fade];
            var rng = new System.Random(7);
            float brown = 0f, lp = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                brown = (brown + ((float)rng.NextDouble() * 2f - 1f) * 0.02f) * 0.998f;
                lp += (brown - lp) * 0.08f;
                float swell = 0.55f
                    + 0.25f * Mathf.Sin(2 * Mathf.PI * (1f / seconds) * t + 0.3f)
                    + 0.20f * Mathf.Sin(2 * Mathf.PI * (3f / seconds) * t + 1.7f)
                    + 0.12f * Mathf.Sin(2 * Mathf.PI * (5f / seconds) * t + 4.1f);
                data[i] = lp * swell;
            }
            Normalize(data, 0.6f);
            return Make("Traffic (procedural)", Loop(data, n, fade));
        }

        /// <summary>Surf: waves rolling in and washing back, each a swell of filtered noise with a hiss on the break.</summary>
        public static AudioClip Waves(float seconds = 24f)
        {
            int n = (int)(seconds * Rate);
            int fade = Rate * 2;
            var data = new float[n + fade];
            var rng = new System.Random(11);
            float low = 0f, mid = 0f;
            // wave starts (s) and lengths, irregular like real surf
            float[] starts = { 0f, 5.2f, 9.6f, 15.1f, 19.4f, 24.6f };
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                float white = (float)rng.NextDouble() * 2f - 1f;
                low += (white - low) * 0.02f;   // the deep roar
                mid += (white - mid) * 0.25f;   // the hiss of foam
                float roar = 0f, hiss = 0f;
                foreach (float s in starts)
                {
                    float u = t - s;
                    if (u < 0f || u > 7f) continue;
                    roar += Mathf.Sin(Mathf.Clamp01(u / 3.2f) * Mathf.PI) * 0.9f;                     // builds and breaks
                    hiss += u > 2.4f ? Mathf.Exp(-(u - 2.4f) * 0.9f) * Mathf.Min(1f, (u - 2.4f) * 6f) : 0f; // wash up the sand
                }
                data[i] = low * (0.35f + roar) * 2.2f + mid * hiss * 0.35f;
            }
            Normalize(data, 0.55f);
            return Make("Waves (procedural)", Loop(data, n, fade));
        }

        /// <summary>Lighter: flint click, scrape, soft whoosh of the flame.</summary>
        public static AudioClip Lighter()
        {
            int n = (int)(0.7f * Rate);
            var data = new float[n];
            var rng = new System.Random(3);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float noise = (float)rng.NextDouble() * 2f - 1f;
                float click = t < 0.012f ? (1f - t / 0.012f) : 0f;
                float scrape = t > 0.01f && t < 0.09f ? 0.35f * Mathf.Sin(Mathf.PI * (t - 0.01f) / 0.08f) : 0f;
                float whoosh = t > 0.07f ? 0.25f * Mathf.Exp(-(t - 0.07f) * 5f) * Mathf.Min(1f, (t - 0.07f) * 40f) : 0f;
                data[i] = noise * (click + scrape + whoosh);
            }
            // Soften the whoosh with a simple low-pass.
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                lp += (data[i] - lp) * (t < 0.09f ? 0.9f : 0.15f);
                data[i] = lp;
            }
            Normalize(data, 0.7f);
            return Make("Lighter (procedural)", data);
        }

        /// <summary>Phone vibrating on a pocket: two short buzzes.</summary>
        public static AudioClip PhoneBuzz()
        {
            int n = (int)(0.9f * Rate);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                bool on = (t < 0.3f) || (t > 0.45f && t < 0.75f);
                float s = Mathf.Sign(Mathf.Sin(2 * Mathf.PI * 160f * t)) * 0.3f + Mathf.Sin(2 * Mathf.PI * 320f * t) * 0.2f;
                data[i] = on ? s * 0.5f : 0f;
            }
            float lp = 0f;
            for (int i = 0; i < n; i++) { lp += (data[i] - lp) * 0.2f; data[i] = lp; }
            return Make("Phone buzz (procedural)", data);
        }

        // ---------- helpers ----------

        private static float[] Loop(float[] data, int length, int fade)
        {
            var output = new float[length];
            System.Array.Copy(data, output, length);
            for (int i = 0; i < fade; i++)
            {
                float k = i / (float)fade;
                output[i] = data[i] * k + data[length + i] * (1f - k);
            }
            return output;
        }

        private static void Normalize(float[] data, float peak)
        {
            float max = 0.0001f;
            foreach (var s in data) max = Mathf.Max(max, Mathf.Abs(s));
            float g = peak / max;
            for (int i = 0; i < data.Length; i++) data[i] *= g;
        }

        private static AudioClip Make(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
