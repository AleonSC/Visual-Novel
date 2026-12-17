using System.Collections;
using NightShift.Util;
using UnityEngine;

namespace NightShift.Ambient
{
    /// <summary>
    /// Cigarette smoke. Configures its own ParticleSystem in code (so it needs no setup):
    /// a thin, curling trail from the ember, plus Exhale() for a slow puff from someone's mouth.
    /// Particles simulate in world space, so the trail lags naturally as the ember drifts.
    /// </summary>
    [RequireComponent(typeof(ParticleSystem))]
    public class SmokeEffect : MonoBehaviour
    {
        [SerializeField] private bool configureInCode = true;
        [Tooltip("Optional. Defaults to Sprites/Default with a generated soft-circle texture.")]
        [SerializeField] private Material material;
        [SerializeField] private float trailRate = 6f;
        [SerializeField] private int sortingOrder = 20;

        private ParticleSystem ps;

        private void Awake()
        {
            ps = GetComponent<ParticleSystem>();
            if (configureInCode) Configure();
            SetTrail(false);
        }

        public void SetTrail(bool on)
        {
            var emission = ps.emission;
            emission.enabled = on;
            if (on && !ps.isPlaying) ps.Play();
        }

        /// <summary>A slow exhale from a world position, drifting in a direction.</summary>
        public void Exhale(Vector3 worldPos, Vector2 direction, float duration = 1.2f)
        {
            if (!ps.isPlaying) ps.Play();
            StartCoroutine(ExhaleRoutine(worldPos, direction.normalized, duration));
        }

        private IEnumerator ExhaleRoutine(Vector3 pos, Vector2 dir, float duration)
        {
            for (float t = 0; t < duration; t += 0.05f)
            {
                float strength = Mathf.Sin(t / duration * Mathf.PI); // swell then fade
                var ep = new ParticleSystem.EmitParams
                {
                    position = pos + (Vector3)(Random.insideUnitCircle * 0.03f),
                    applyShapeToPosition = false,
                    velocity = (Vector3)(dir * Random.Range(0.25f, 0.5f) * (0.4f + strength)) + new Vector3(0f, 0.05f, 0f),
                    startSize = Random.Range(0.18f, 0.32f),
                    startLifetime = Random.Range(3f, 4.5f),
                    startColor = new Color(0.85f, 0.85f, 0.9f, 0.32f * (0.5f + strength)),
                    rotation = Random.Range(0f, 360f)
                };
                ps.Emit(ep, 1);
                yield return new WaitForSeconds(0.05f);
            }
        }

        private void Configure()
        {
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.duration = 5f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 5.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.12f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(0.82f, 0.82f, 0.88f, 0.28f);
            main.gravityModifier = -0.015f; // warm smoke rises
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 400;

            var emission = ps.emission;
            emission.rateOverTime = trailRate;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 6f;
            shape.radius = 0.01f;
            shape.rotation = new Vector3(-90f, 0f, 0f); // point the cone up (+Y)

            // All three axes must use the same curve mode.
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.03f, 0.06f);
            vel.y = new ParticleSystem.MinMaxCurve(0.12f, 0.22f);
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.22f;
            noise.frequency = 0.35f;
            noise.scrollSpeed = 0.15f;
            noise.damping = true;
            noise.quality = ParticleSystemNoiseQuality.Medium;

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.6f), new Keyframe(0.4f, 2.2f), new Keyframe(1f, 4.5f)));

            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(new Color(0.9f, 0.88f, 0.86f), 0f), new GradientColorKey(new Color(0.6f, 0.62f, 0.7f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.08f), new GradientAlphaKey(0.45f, 0.5f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var r = GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sortingOrder = sortingOrder;
            if (material == null)
            {
                material = new Material(Shader.Find("Sprites/Default")) { name = "Smoke (generated)" };
                material.mainTexture = PlaceholderArt.SoftCircleTexture(64);
            }
            r.sharedMaterial = material;
        }
    }
}
