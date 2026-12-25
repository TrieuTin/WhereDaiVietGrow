using System.Collections.Generic;
using UnityEngine;
using WhereKingdomsGrow.Core.Model;
using WhereKingdomsGrow.Runtime.Profiles;

namespace WhereKingdomsGrow.Runtime.Controllers
{
    /// <summary>
    /// Cozy Procedural Audio & Swappable AudioManager!
    /// Uses AudioLibrarySO custom clips when assigned, otherwise synthesizes gentle breeze,
    /// wood chop, Vietnamese pentatonic chimes (C-D-E-G-A), village drum, and bow twang procedurally.
    /// </summary>
    public class AmbientAudioController : MonoBehaviour
    {
        public AudioLibrarySO Library;
        public bool Muted { get; private set; }

        private AudioSource _ambientSource;
        private AudioSource _musicSource;
        private AudioSource _sfxSource;
        private readonly Dictionary<string, AudioClip> _proceduralSfx = new Dictionary<string, AudioClip>();
        private AudioClip _windLoop;
        private AudioClip _rainLoop;
        private float _lastSfxTime;

        public void Initialize(AudioLibrarySO library)
        {
            Library = library;

            _ambientSource = gameObject.AddComponent<AudioSource>();
            _ambientSource.loop = true;
            _ambientSource.volume = 0.16f;

            _musicSource = gameObject.AddComponent<AudioSource>();
            _musicSource.loop = true;
            _musicSource.volume = 0.25f;

            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.volume = 0.36f;

            _windLoop = Library != null && Library.AmbientWindLoop != null
                ? Library.AmbientWindLoop
                : SynthesizeWindLoop(4.0f);
            _rainLoop = Library != null && Library.AmbientRainLoop != null
                ? Library.AmbientRainLoop
                : SynthesizeRainLoop(3.5f);

            // Synthesize gentle Vietnamese pentatonic chimes & cozy SFX
            _proceduralSfx["chop"] = SynthesizeThud(0.11f, 160f, 80f, 0.35f);
            _proceduralSfx["gather"] = SynthesizeRustle(0.14f, 0.22f);
            _proceduralSfx["craft"] = SynthesizeThud(0.12f, 260f, 140f, 0.25f);
            _proceduralSfx["harvest"] = SynthesizeRustle(0.22f, 0.28f);
            _proceduralSfx["place_road"] = SynthesizeThud(0.09f, 220f, 110f, 0.28f);
            _proceduralSfx["build_complete"] = SynthesizePentatonicChime(new[] { 523.25f, 659.25f, 783.99f }, 0.12f);
            _proceduralSfx["tier_up"] = SynthesizePentatonicChime(new[] { 392.00f, 440.00f, 523.25f, 659.25f, 783.99f }, 0.14f);
            _proceduralSfx["event_chime"] = SynthesizePentatonicChime(new[] { 440.00f, 523.25f, 659.25f }, 0.15f);
            _proceduralSfx["rally_drum"] = SynthesizeDrumTriple();
            _proceduralSfx["arrow"] = SynthesizeThud(0.12f, 480f, 180f, 0.22f);

            _ambientSource.clip = _windLoop;
            _ambientSource.Play();

            if (Library != null && Library.CozyVillageMusic != null)
            {
                _musicSource.clip = Library.CozyVillageMusic;
                _musicSource.Play();
            }
        }

        public void SetMuted(bool muted)
        {
            Muted = muted;
            if (_ambientSource != null) _ambientSource.mute = muted;
            if (_musicSource != null) _musicSource.mute = muted;
            if (_sfxSource != null) _sfxSource.mute = muted;
        }

        public void SyncWeather(WeatherType weather)
        {
            if (_ambientSource == null) return;
            AudioClip desired = weather == WeatherType.Rain ? _rainLoop : _windLoop;
            if (_ambientSource.clip != desired && desired != null)
            {
                _ambientSource.clip = desired;
                _ambientSource.Play();
            }
        }

        public void PlaySfx(string key)
        {
            if (Muted || _sfxSource == null) return;
            // Gentle throttle so chopping/harvesting stays pleasant, never noisy
            if ((key == "chop" || key == "gather" || key == "craft") && Time.unscaledTime - _lastSfxTime < 0.35f)
                return;
            _lastSfxTime = Time.unscaledTime;

            AudioClip clip = GetOverrideClip(key);
            if (clip == null)
                _proceduralSfx.TryGetValue(key, out clip);

            if (clip != null)
                _sfxSource.PlayOneShot(clip, key == "chop" || key == "gather" ? 0.45f : 0.85f);
        }

        private AudioClip GetOverrideClip(string key)
        {
            if (Library == null) return null;
            return key switch
            {
                "chop" => Library.WoodChopSfx,
                "gather" => Library.GatherSfx,
                "craft" => Library.CraftSfx,
                "harvest" => Library.HarvestSfx,
                "build_complete" => Library.BuildCompleteSfx,
                "place_road" => Library.PlaceRoadSfx,
                "tier_up" => Library.TierUpChimeSfx,
                "event_chime" => Library.EventChimeSfx,
                "rally_drum" => Library.RallyDrumSfx,
                "arrow" => Library.ArrowShotSfx,
                _ => null
            };
        }

        private static AudioClip SynthesizeWindLoop(float seconds)
        {
            int sr = 22050;
            int len = Mathf.RoundToInt(sr * seconds);
            var data = new float[len];
            float lp = 0f;
            var rng = new System.Random(17);
            for (int i = 0; i < len; i++)
            {
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.985f + noise * 0.015f;
                float mod = 0.65f + 0.35f * Mathf.Sin(i / (float)len * Mathf.PI * 2f);
                data[i] = lp * mod * 0.7f;
            }
            var clip = AudioClip.Create("ProceduralWind", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip SynthesizeRainLoop(float seconds)
        {
            int sr = 22050;
            int len = Mathf.RoundToInt(sr * seconds);
            var data = new float[len];
            float lp = 0f;
            var rng = new System.Random(42);
            for (int i = 0; i < len; i++)
            {
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.88f + noise * 0.12f;
                data[i] = lp * 0.35f;
            }
            var clip = AudioClip.Create("ProceduralRain", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip SynthesizeThud(float seconds, float fStart, float fEnd, float amp)
        {
            int sr = 22050;
            int len = Mathf.RoundToInt(sr * seconds);
            var data = new float[len];
            float phase = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)len;
                float freq = Mathf.Lerp(fStart, fEnd, t);
                phase += freq * Mathf.PI * 2f / sr;
                float env = Mathf.Pow(1f - t, 2.2f);
                data[i] = Mathf.Sin(phase) * env * amp;
            }
            var clip = AudioClip.Create("ProceduralThud", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip SynthesizeRustle(float seconds, float amp)
        {
            int sr = 22050;
            int len = Mathf.RoundToInt(sr * seconds);
            var data = new float[len];
            var rng = new System.Random(99);
            float lp = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)len;
                float env = Mathf.Sin(t * Mathf.PI);
                lp = lp * 0.78f + (float)(rng.NextDouble() * 2.0 - 1.0) * 0.22f;
                data[i] = lp * env * amp;
            }
            var clip = AudioClip.Create("ProceduralRustle", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip SynthesizePentatonicChime(float[] freqs, float noteGapSec)
        {
            int sr = 22050;
            float totalSec = freqs.Length * noteGapSec + 0.65f;
            int len = Mathf.RoundToInt(sr * totalSec);
            var data = new float[len];

            for (int n = 0; n < freqs.Length; n++)
            {
                int start = Mathf.RoundToInt(n * noteGapSec * sr);
                int dur = Mathf.RoundToInt(0.65f * sr);
                for (int i = 0; i < dur && start + i < len; i++)
                {
                    float t = i / (float)sr;
                    float env = Mathf.Exp(-t * 5.2f) * Mathf.Min(1f, t * 80f);
                    // Gentle bamboo xylophone / đàn tranh harmonic warmth
                    float sample = (Mathf.Sin(2f * Mathf.PI * freqs[n] * t) + 0.25f * Mathf.Sin(4f * Mathf.PI * freqs[n] * t)) * env * 0.22f;
                    data[start + i] += sample;
                }
            }
            var clip = AudioClip.Create("ProceduralPentatonicChime", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip SynthesizeDrumTriple()
        {
            int sr = 22050;
            int len = Mathf.RoundToInt(sr * 0.9f);
            var data = new float[len];
            float[] hits = { 0f, 0.26f, 0.52f };
            for (int h = 0; h < hits.Length; h++)
            {
                int start = Mathf.RoundToInt(hits[h] * sr);
                int dur = Mathf.RoundToInt(0.32f * sr);
                float phase = 0f;
                for (int i = 0; i < dur && start + i < len; i++)
                {
                    float t = i / (float)dur;
                    float freq = Mathf.Lerp(118f, 64f, t);
                    phase += freq * Mathf.PI * 2f / sr;
                    float env = Mathf.Exp(-t * 5.5f);
                    data[start + i] += Mathf.Sin(phase) * env * 0.42f;
                }
            }
            var clip = AudioClip.Create("ProceduralVillageDrum", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
