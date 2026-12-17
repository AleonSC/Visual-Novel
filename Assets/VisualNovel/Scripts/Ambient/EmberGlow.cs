using System.Collections;
using NightShift.Util;
using UnityEngine;

namespace NightShift.Ambient
{
    /// <summary>
    /// The cigarette's ember: a small hot core plus a faint halo that "lights" the air around it.
    /// It follows whoever holds the cigarette, drifts slowly with Perlin noise, flickers,
    /// and flares brighter on Inhale(). Drives the smoke trail.
    /// </summary>
    public class EmberGlow : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer core;
        [SerializeField] private SpriteRenderer halo;
        [SerializeField] private SmokeEffect smoke;
        [SerializeField] private Color coreColor = new Color(1f, 0.55f, 0.18f);
        [SerializeField] private Color haloColor = new Color(1f, 0.42f, 0.12f);
        [SerializeField] private float driftAmount = 0.05f;
        [SerializeField] private float driftSpeed = 0.22f;
        [SerializeField] private float followSpeed = 2.5f;
        [SerializeField] private int sortingOrder = 21;

        private Transform holder;
        private float visibility, targetVisibility, boost;
        private float seed;

        public string HolderId { get; private set; } = "";

        private void Awake()
        {
            seed = Random.value * 100f;
            if (core == null) core = CreateSprite("Core", 0.22f, 0.6f);
            if (halo == null) halo = CreateSprite("Halo", 1.6f, 0f);
            Refresh();
        }

        /// <summary>Hand the cigarette to someone (glides there). Null/empty hides it.</summary>
        public void SetHolder(string id, Transform anchor, bool instant = false)
        {
            HolderId = anchor != null ? id : "";
            bool wasHidden = holder == null || targetVisibility <= 0f;
            holder = anchor;
            targetVisibility = anchor != null ? 1f : 0f;
            if (anchor != null && (instant || wasHidden)) transform.position = Target();
            if (instant) visibility = targetVisibility;
            if (smoke) smoke.SetTrail(anchor != null);
        }

        public void Inhale(float duration = 1.4f)
        {
            if (holder != null && isActiveAndEnabled) StartCoroutine(InhaleRoutine(duration));
        }

        private IEnumerator InhaleRoutine(float duration)
        {
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                boost = Mathf.Sin(t / duration * Mathf.PI) * 1.1f;
                yield return null;
            }
            boost = 0f;
        }

        private Vector3 Target()
        {
            var p = holder != null ? holder.position : transform.position;
            float t = Time.time * driftSpeed;
            p.x += (Mathf.PerlinNoise(seed, t) - 0.5f) * 2f * driftAmount;
            p.y += (Mathf.PerlinNoise(seed + 13f, t) - 0.5f) * 2f * driftAmount;
            p.z = -1f; // in front of the stage canvas
            return p;
        }

        private void Update()
        {
            if (holder != null)
                transform.position = Vector3.Lerp(transform.position, Target(), 1f - Mathf.Exp(-followSpeed * Time.deltaTime));
            visibility = Mathf.MoveTowards(visibility, targetVisibility, Time.deltaTime * 1.5f);
            Refresh();
        }

        private void Refresh()
        {
            float flicker = 0.85f + 0.3f * Mathf.PerlinNoise(seed + 50f, Time.time * 3f);
            float intensity = visibility * (flicker + boost);
            core.color = new Color(coreColor.r, coreColor.g + boost * 0.2f, coreColor.b, Mathf.Clamp01(intensity));
            halo.color = new Color(haloColor.r, haloColor.g, haloColor.b, Mathf.Clamp01(0.16f * intensity));
            core.transform.localScale = Vector3.one * 0.22f * (1f + boost * 0.25f);
            halo.transform.localScale = Vector3.one * 1.6f * (1f + boost * 0.35f);
        }

        private SpriteRenderer CreateSprite(string name, float scale, float hardness)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localScale = Vector3.one * scale;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = PlaceholderArt.SoftCircle(64, hardness);
            sr.sortingOrder = sortingOrder;
            return sr;
        }
    }
}
