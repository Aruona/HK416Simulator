using System.Collections.Generic;
using UnityEngine;

namespace HK416Simulator.Simulation
{
    public enum SfxType
    {
        ShotUnsuppressed,
        ShotSuppressed,
        DryFire,
        SelectorClick,
        MagOut,
        MagIn,
        BoltPull,
        BoltRelease,
        BrassClink,
        PinPop,
        PartDetach,
        PartAttach
    }

    /// <summary>
    /// 8-voice pooled audio controller playing mastered HK416 WAVs from Resources/Audio/
    /// with slow-motion pitch scaling and zero GC allocations during 850 RPM bursts.
    /// </summary>
    public class HK416AudioController : MonoBehaviour
    {
        public bool Muted { get; set; }
        public float SlowMoTimeScale { get; set; } = 1.0f;

        private readonly Dictionary<SfxType, AudioClip> _clips = new Dictionary<SfxType, AudioClip>();
        private readonly List<AudioSource> _pool = new List<AudioSource>();
        private int _nextVoice;

        private void Awake()
        {
            LoadClip(SfxType.ShotUnsuppressed, "Audio/hk416_shot_unsuppressed");
            LoadClip(SfxType.ShotSuppressed, "Audio/hk416_shot_suppressed");
            LoadClip(SfxType.DryFire, "Audio/hk416_dry_fire");
            LoadClip(SfxType.SelectorClick, "Audio/hk416_selector_click");
            LoadClip(SfxType.MagOut, "Audio/hk416_mag_out");
            LoadClip(SfxType.MagIn, "Audio/hk416_mag_in");
            LoadClip(SfxType.BoltPull, "Audio/hk416_bolt_pull");
            LoadClip(SfxType.BoltRelease, "Audio/hk416_bolt_release");
            LoadClip(SfxType.BrassClink, "Audio/hk416_brass_clink");
            LoadClip(SfxType.PinPop, "Audio/hk416_pin_pop");
            LoadClip(SfxType.PartDetach, "Audio/hk416_part_detach");
            LoadClip(SfxType.PartAttach, "Audio/hk416_part_attach");

            for (int i = 0; i < 8; i++)
            {
                var src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 0f;
                src.priority = 64;
                _pool.Add(src);
            }
        }

        private void LoadClip(SfxType type, string resourcePath)
        {
            var clip = Resources.Load<AudioClip>(resourcePath);
            if (clip != null)
                _clips[type] = clip;
            else
                Debug.LogWarning("[HK416Audio] Missing clip at Resources/" + resourcePath);
        }

        public void Play(SfxType type, float volume = 0.92f, float pitchJitter = 0.04f, bool scaleWithSlowMo = true)
        {
            if (Muted) return;
            if (!_clips.TryGetValue(type, out AudioClip clip) || clip == null) return;

            AudioSource src = _pool[_nextVoice];
            _nextVoice = (_nextVoice + 1) % _pool.Count;

            float basePitch = scaleWithSlowMo ? Mathf.Lerp(0.45f, 1.0f, SlowMoTimeScale) : 1.0f;
            src.pitch = Mathf.Clamp(basePitch + Random.Range(-pitchJitter, pitchJitter), 0.35f, 1.35f);
            src.volume = Mathf.Clamp01(volume);
            src.clip = clip;
            src.Play();
        }
    }
}