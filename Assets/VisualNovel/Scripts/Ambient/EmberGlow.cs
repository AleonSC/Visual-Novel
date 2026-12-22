using System.Collections;
using NightShift.Util;
using UnityEngine;

namespace NightShift.Ambient
{
    /// <summary>
    /// The cigarette's lit end: a glowing ember (hot core + halo) that sits on the holder's cigarette anchor.
    /// If the holder's sprite doesn't draw a cigarette, a paper stick is drawn behind the ember, pointing
    /// toward the other person. Lighting it shows a lighter flame first; handing
    /// it over glides it between hands; a drag (Inhale) makes the tip flare. Drives the smoke trail.
    /// The stick, ember and flame are generated at runtime, so no art is needed.
    /// </summary>
    public class EmberGlow : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer core;
        [SerializeField] private SpriteRenderer halo;
        [SerializeField] private SmokeEffect smoke;
        [SerializeField] private Color coreColor = new Color(1f, 0.55f, 0.18f);
        [SerializeField] private Color haloColor = new Color(1f, 0.42f, 0.12f);
        [Tooltip("Cigarette length in world units (the stage is 10 units tall).")]
        [SerializeField] private float length = 0.62f;
        [Tooltip("Degrees above horizontal the cigarette points.")]
        [SerializeField] private float tilt = 16f;
        [SerializeField] private float driftAmount = 0.03f;
        [SerializeField] private float driftSpeed = 0.22f;
        [SerializeField] private float handoffTime = 0.9f;
        [SerializeField] private int sortingOrder = 21;

        private Transform holder;
        private float side = 1f;           // +1 points right, -1 points left
        private float visibility, targetVisibility, boost;
        private float stickAlpha, targetStickAlpha;
        private float flame;
        private float seed;
        private Transform pivot;           // rotated + flipped; the stick runs along its +X
        private Transform tip;
        private SpriteRenderer stick, flameRenderer;
        private Coroutine motion;
        private bool gliding;

        public string HolderId { get; private set; } = "";

        /// <summary>A new cigarette with its own smoke, for a second person smoking at the same time.</summary>
        public static EmberGlow Create(string name)
        {
            var go = new GameObject(name);
            go.SetActive(false); // wire everything before Awake runs
            go.transform.position = new Vector3(0f, 0f, -1f);
            var smokeGo = new GameObject("Smoke", typeof(ParticleSystem));
            smokeGo.transform.SetParent(go.transform, false);
            var glow = go.AddComponent<EmberGlow>();
            glow.smoke = smokeGo.AddComponent<SmokeEffect>();
            go.SetActive(true);
            return glow;
        }

        private void Awake()
        {
            seed = Random.value * 100f;
            pivot = new GameObject("Cigarette").transform;
            pivot.SetParent(transform, false);

            stick = new GameObject("Stick").AddComponent<SpriteRenderer>();
            stick.transform.SetParent(pivot, false);
            stick.transform.localPosition = new Vector3(-length, 0f, 0f); // filter end back, lit end at the anchor
            stick.sprite = PlaceholderArt.CigaretteStick(length);
            stick.sortingOrder = sortingOrder;

            tip = new GameObject("Tip").transform;
            tip.SetParent(pivot, false);
            tip.localPosition = Vector3.zero;

            if (core == null) core = CreateSprite("Core", 0.16f, 0.75f, sortingOrder + 2);
            if (halo == null) halo = CreateSprite("Halo", 1.2f, 0f, sortingOrder + 1);
            core.transform.SetParent(tip, false);
            halo.transform.SetParent(tip, false);

            flameRenderer = CreateSprite("Lighter Flame", 1f, 0.35f, sortingOrder + 3);
            flameRenderer.transform.SetParent(tip, false);
            flameRenderer.transform.localPosition = new Vector3(0.02f, 0.07f, 0f);

            ApplySide();
            Refresh();
        }

        /// <summary>
        /// Hand the cigarette to someone. From nobody, it's lit with a lighter; from someone else, it glides
        /// over. Null/empty puts it out. <paramref name="facing"/> is +1 if it should point right, -1 for left.
        /// Returns how long the animation takes (0 when instant), so the story can wait for it.
        /// </summary>
        public float SetHolder(string id, Transform anchor, float facing = 1f, bool drawStick = true, bool instant = false)
        {
            bool wasHidden = holder == null || targetVisibility <= 0f;
            bool sameHolder = !wasHidden && anchor == holder;
            HolderId = anchor != null ? id : "";
            holder = anchor;
            if (motion != null) StopCoroutine(motion);
            motion = null;
            gliding = false;
            flame = 0f;

            if (anchor == null)
            {
                targetVisibility = 0f;
                targetStickAlpha = 0f;
                if (instant) { visibility = 0f; stickAlpha = 0f; }
                if (smoke) smoke.SetTrail(false);
                return 0f;
            }

            side = facing >= 0f ? 1f : -1f;
            ApplySide();
            targetStickAlpha = drawStick ? 1f : 0f;
            if (!drawStick) stickAlpha = 0f;
            if (instant || sameHolder || !isActiveAndEnabled)
            {
                transform.position = Target();
                visibility = targetVisibility = 1f;
                stickAlpha = targetStickAlpha;
                if (smoke) smoke.SetTrail(true);
                return 0f;
            }
            if (wasHidden)
            {
                transform.position = Target();
                motion = StartCoroutine(LightRoutine());
                return 1.5f;
            }
            motion = StartCoroutine(GlideRoutine(transform.position, targetStickAlpha));
            return handoffTime;
        }

        /// <summary>The tip flares as someone takes a drag.</summary>
        public void Inhale(float duration = 1.4f)
        {
            if (holder != null && isActiveAndEnabled) StartCoroutine(InhaleRoutine(duration));
        }

        // ---------- animations ----------

        private IEnumerator LightRoutine()
        {
            visibility = targetVisibility = 0f;
            if (smoke) smoke.SetTrail(false);
            // Lighter flame flickers at the tip...
            for (float t = 0f; t < 0.9f; t += Time.deltaTime)
            {
                flame = Mathf.Clamp01(t / 0.15f) * (0.8f + 0.2f * Mathf.PerlinNoise(seed, t * 18f));
                yield return null;
            }
            // ...the tip catches and flares as she draws on it, and the flame goes out.
            targetVisibility = 1f;
            if (smoke) smoke.SetTrail(true);
            for (float t = 0f; t < 0.6f; t += Time.deltaTime)
            {
                flame = 1f - t / 0.6f;
                boost = Mathf.Sin(t / 0.6f * Mathf.PI) * 1.2f;
                yield return null;
            }
            flame = 0f;
            boost = 0f;
            motion = null;
        }

        private IEnumerator GlideRoutine(Vector3 from, float stickAfter)
        {
            gliding = true;
            // The whole cigarette is seen crossing over, not just the ember.
            stickAlpha = targetStickAlpha = 1f;
            if (smoke) smoke.SetTrail(true);
            for (float t = 0f; t < handoffTime; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / handoffTime);
                var to = Target();
                var p = Vector3.Lerp(from, to, k);
                p.y += Mathf.Sin(k * Mathf.PI) * 0.12f; // a slight arc between hands
                transform.position = p;
                yield return null;
            }
            stickAlpha = targetStickAlpha = stickAfter;
            gliding = false;
            motion = null;
        }

        private IEnumerator InhaleRoutine(float duration)
        {
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                boost = Mathf.Sin(t / duration * Mathf.PI) * 1.3f;
                yield return null;
            }
            boost = 0f;
        }

        // ---------- per frame ----------

        private Vector3 Target()
        {
            var p = holder != null ? holder.position : transform.position;
            float t = Time.time * driftSpeed;
            p.x += (Mathf.PerlinNoise(seed, t) - 0.5f) * 2f * driftAmount;
            p.y += (Mathf.PerlinNoise(seed + 13f, t) - 0.5f) * 2f * driftAmount;
            p.z = -1f; // in front of the stage canvas
            return p;
        }

        private void ApplySide()
        {
            if (pivot == null) return;
            pivot.localScale = new Vector3(side, 1f, 1f);
            pivot.localRotation = Quaternion.Euler(0f, 0f, tilt * side);
        }

        private void Update()
        {
            if (holder != null && !gliding)
            {
                // Follow the tip smoothly as it drifts, but keep up when the pose changes (a hand moving frame to frame).
                var target = Target();
                transform.position = (target - transform.position).sqrMagnitude > 0.08f * 0.08f
                    ? target
                    : Vector3.Lerp(transform.position, target, 1f - Mathf.Exp(-6f * Time.deltaTime));
            }
            visibility = Mathf.MoveTowards(visibility, targetVisibility, Time.deltaTime * 2.5f);
            stickAlpha = Mathf.MoveTowards(stickAlpha, targetStickAlpha, Time.deltaTime * 4f);
            Refresh();
            // The smoke trail rises from the lit tip.
            if (smoke && tip) smoke.transform.position = tip.position;
        }

        private void Refresh()
        {
            float flicker = 0.85f + 0.3f * Mathf.PerlinNoise(seed + 50f, Time.time * 3f);
            float intensity = visibility * (flicker + boost);
            core.color = new Color(coreColor.r, coreColor.g + boost * 0.25f, coreColor.b + boost * 0.1f, Mathf.Clamp01(intensity));
            halo.color = new Color(haloColor.r, haloColor.g, haloColor.b, Mathf.Clamp01(0.3f * intensity));
            core.transform.localScale = Vector3.one * 0.16f * (1f + boost * 0.3f);
            halo.transform.localScale = Vector3.one * 1.2f * (1f + boost * 0.4f);
            if (stick) stick.color = new Color(1f, 1f, 1f, stickAlpha);
            if (flameRenderer)
            {
                float f = flame * (0.85f + 0.3f * Mathf.PerlinNoise(seed + 7f, Time.time * 20f));
                flameRenderer.color = new Color(1f, 0.82f, 0.45f, Mathf.Clamp01(f));
                flameRenderer.transform.localScale = new Vector3(0.16f, 0.3f, 1f) * (0.6f + 0.4f * f);
            }
        }

        private SpriteRenderer CreateSprite(string name, float scale, float hardness, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localScale = Vector3.one * scale;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = PlaceholderArt.SoftCircle(64, hardness);
            sr.sortingOrder = order;
            return sr;
        }
    }
}
