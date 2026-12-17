using System;
using System.Collections;
using System.Collections.Generic;
using NightShift.Util;
using UnityEngine;

namespace NightShift.Ambient
{
    [Serializable]
    public class AmbientProfile
    {
        public string id;
        [Range(0, 1)] public float humVolume;
        [Range(0, 1)] public float trafficVolume;
        [Tooltip("Low-pass on traffic: low = muffled through walls, high = open air.")]
        public float trafficCutoff = 22000f;
    }

    [Serializable]
    public class SfxEntry
    {
        public string id;
        public AudioClip clip;
        [Range(0, 1)] public float volume = 0.8f;
    }

    /// <summary>
    /// Two looping beds (hum + distant traffic) that cross-fade between profiles,
    /// plus one-shot SFX. Missing clips are replaced by procedural placeholders.
    /// </summary>
    public class AmbientAudio : MonoBehaviour
    {
        [SerializeField] private AudioClip humClip;
        [SerializeField] private AudioClip trafficClip;
        [SerializeField] private List<AmbientProfile> profiles = new List<AmbientProfile>
        {
            new AmbientProfile { id = "silent", humVolume = 0f, trafficVolume = 0f },
            new AmbientProfile { id = "breakroom", humVolume = 0.30f, trafficVolume = 0.10f, trafficCutoff = 500f },
            new AmbientProfile { id = "alley", humVolume = 0.05f, trafficVolume = 0.45f, trafficCutoff = 4000f },
        };
        [SerializeField] private List<SfxEntry> sfx = new List<SfxEntry>
        {
            new SfxEntry { id = "lighter", volume = 0.8f },
            new SfxEntry { id = "phone", volume = 0.6f },
        };

        private AudioSource hum, traffic, oneShots;
        private AudioLowPassFilter trafficFilter;
        private Coroutine blend;

        public string CurrentProfile { get; private set; } = "silent";

        private void Awake()
        {
            hum = CreateSource("Hum", humClip != null ? humClip : ProceduralAudio.Hum(), true);
            traffic = CreateSource("Traffic", trafficClip != null ? trafficClip : ProceduralAudio.Traffic(), true);
            trafficFilter = traffic.gameObject.AddComponent<AudioLowPassFilter>();
            oneShots = CreateSource("SFX", null, false);
            hum.Play();
            traffic.Play();
            Apply(Find("silent"));
        }

        public void SetProfile(string id, float duration)
        {
            var p = Find(id);
            if (p == null) { Debug.LogWarning($"[Ambient] Unknown profile '{id}'"); return; }
            CurrentProfile = id;
            if (blend != null) StopCoroutine(blend);
            if (duration <= 0f || !isActiveAndEnabled) { Apply(p); return; }
            blend = StartCoroutine(Blend(p, duration));
        }

        public void PlaySfx(string id)
        {
            var e = sfx.Find(s => s.id == id);
            AudioClip clip = e?.clip;
            if (clip == null)
            {
                if (id == "lighter") clip = ProceduralAudio.Lighter();
                else if (id == "phone") clip = ProceduralAudio.PhoneBuzz();
                if (e != null) e.clip = clip; // cache
            }
            if (clip == null) { Debug.LogWarning($"[Ambient] No sfx '{id}'"); return; }
            oneShots.PlayOneShot(clip, e?.volume ?? 0.8f);
        }

        private AmbientProfile Find(string id) => profiles.Find(p => p.id == id);

        private void Apply(AmbientProfile p)
        {
            if (p == null) return;
            hum.volume = p.humVolume;
            traffic.volume = p.trafficVolume;
            trafficFilter.cutoffFrequency = p.trafficCutoff;
        }

        private IEnumerator Blend(AmbientProfile p, float duration)
        {
            float h0 = hum.volume, t0 = traffic.volume, c0 = trafficFilter.cutoffFrequency;
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                float k = t / duration;
                hum.volume = Mathf.Lerp(h0, p.humVolume, k);
                traffic.volume = Mathf.Lerp(t0, p.trafficVolume, k);
                // Lerp the cutoff in log space so the "door opening" sweep sounds even.
                trafficFilter.cutoffFrequency = Mathf.Exp(Mathf.Lerp(Mathf.Log(c0), Mathf.Log(p.trafficCutoff), k));
                yield return null;
            }
            Apply(p);
        }

        private AudioSource CreateSource(string name, AudioClip clip, bool loop)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.loop = loop;
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.volume = 0f;
            return src;
        }
    }
}
