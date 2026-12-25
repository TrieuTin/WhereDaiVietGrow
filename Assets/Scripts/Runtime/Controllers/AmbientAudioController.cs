using System.Collections.Generic;
using UnityEngine;
using WhereKingdomsGrow.Core.Model;
using WhereKingdomsGrow.Runtime.Profiles;

namespace WhereKingdomsGrow.Runtime.Controllers
{
    /// <summary>
    /// Cozy Procedural Audio & Swappable AudioManager!
    /// Uses AudioLibrarySO custom clips when assigned, otherwise synthesizes gentle breeze,
    /// rain, 4-season + festival Vietnamese pentatonic folk loops (đàn tranh + sáo trúc),
    /// wood chop, pentatonic chimes, village drum, and bow twang procedurally.
    /// </summary>
    public class AmbientAudioController : MonoBehaviour
    {
        public AudioLibrarySO Library;
        public bool Muted { get; private set; }
        public AudioClip CurrentMusicClip => _musicSource != null ? _musicSource.clip : null;
        public Season ActiveMusicSeason { get; private set; } = Season.Spring;
        public bool IsFestivalMusicPlaying { get; private set; }

        private AudioSource _ambientSource;
        private AudioSource _musicSource;
        private AudioSource _musicCrossfadeSource;
        private AudioSource _sfxSource;

        private readonly Dictionary<string, AudioClip> _proceduralSfx = new Dictionary<string, AudioClip>();
        private readonly Dictionary<Season, AudioClip> _proceduralSeasonMusic = new Dictionary<Season, AudioClip>();
        private readonly List<AudioClip> _generatedClips = new List<AudioClip>();
        private AudioClip _proceduralFestivalMusic;
        private AudioClip _windLoop;
        private AudioClip _rainLoop;
        private float _lastSfxTime;

        private const int FolkSampleRate = 22050;
        private const float FolkLoopSeconds = 6.4f;
        private const float MusicCrossfadeDuration = 1.25f;

        private const float BaseAmbientVolume = 0.20f;
        private const float BaseMusicVolume = 0.35f;
        private const float BaseSfxVolume = 0.40f;

        private float _masterVolume = 1.0f;
        private float _musicVolume = 0.7f;
        private float _ambientVolume = 0.8f;
        private float _sfxVolume = 0.9f;

        private float _musicFadeAlpha = 1.0f;
        private float _outgoingFadeAlpha = 0.0f;

        private float TargetMusicVolume => BaseMusicVolume * _masterVolume * _musicVolume;

        public void Initialize(AudioLibrarySO library)
        {
            Library = library;

            if (_ambientSource == null)
            {
                _ambientSource = gameObject.AddComponent<AudioSource>();
                _ambientSource.loop = true;
            }
            if (_musicSource == null)
            {
                _musicSource = gameObject.AddComponent<AudioSource>();
                _musicSource.loop = true;
            }
            if (_musicCrossfadeSource == null)
            {
                _musicCrossfadeSource = gameObject.AddComponent<AudioSource>();
                _musicCrossfadeSource.loop = true;
            }
            if (_sfxSource == null)
            {
                _sfxSource = gameObject.AddComponent<AudioSource>();
            }

            ReleaseGeneratedClips();
            _proceduralSfx.Clear();
            _proceduralSeasonMusic.Clear();

            UpdateSourceVolumes();

            _windLoop = Library != null && Library.AmbientWindLoop != null
                ? Library.AmbientWindLoop
                : RegisterGeneratedClip(SynthesizeWindLoop(4.0f));
            _rainLoop = Library != null && Library.AmbientRainLoop != null
                ? Library.AmbientRainLoop
                : RegisterGeneratedClip(SynthesizeRainLoop(3.5f));

            // Synthesize 5 gentle Vietnamese pentatonic folk music tracks (4 seasons + festival)
            _proceduralSeasonMusic[Season.Spring] = RegisterGeneratedClip(SynthesizeSpringFolkTrack());
            _proceduralSeasonMusic[Season.Summer] = RegisterGeneratedClip(SynthesizeSummerFolkTrack());
            _proceduralSeasonMusic[Season.Autumn] = RegisterGeneratedClip(SynthesizeAutumnFolkTrack());
            _proceduralSeasonMusic[Season.Winter] = RegisterGeneratedClip(SynthesizeWinterFolkTrack());
            _proceduralFestivalMusic = RegisterGeneratedClip(SynthesizeFestivalFolkTrack());

            // Synthesize gentle Vietnamese pentatonic chimes & cozy SFX
            _proceduralSfx["chop"] = RegisterGeneratedClip(SynthesizeThud(0.11f, 160f, 80f, 0.35f));
            _proceduralSfx["gather"] = RegisterGeneratedClip(SynthesizeRustle(0.14f, 0.22f));
            _proceduralSfx["craft"] = RegisterGeneratedClip(SynthesizeThud(0.12f, 260f, 140f, 0.25f));
            _proceduralSfx["harvest"] = RegisterGeneratedClip(SynthesizeRustle(0.22f, 0.28f));
            _proceduralSfx["place_road"] = RegisterGeneratedClip(SynthesizeThud(0.09f, 220f, 110f, 0.28f));
            _proceduralSfx["build_complete"] = RegisterGeneratedClip(SynthesizePentatonicChime(new[] { 523.25f, 659.25f, 783.99f }, 0.12f));
            _proceduralSfx["tier_up"] = RegisterGeneratedClip(SynthesizePentatonicChime(new[] { 392.00f, 440.00f, 523.25f, 659.25f, 783.99f }, 0.14f));
            _proceduralSfx["event_chime"] = RegisterGeneratedClip(SynthesizePentatonicChime(new[] { 440.00f, 523.25f, 659.25f }, 0.15f));
            _proceduralSfx["rally_drum"] = RegisterGeneratedClip(SynthesizeDrumTriple());
            _proceduralSfx["arrow"] = RegisterGeneratedClip(SynthesizeThud(0.12f, 480f, 180f, 0.22f));

            _ambientSource.clip = _windLoop;
            _ambientSource.Play();

            // Start Spring Vietnamese folk music cleanly
            _musicSource.clip = null;
            SyncSeasonMusic(Season.Spring, isFestival: false);
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f) return;

            bool changed = false;
            float step = dt / MusicCrossfadeDuration;

            if (_musicFadeAlpha < 1f)
            {
                _musicFadeAlpha = Mathf.Min(1f, _musicFadeAlpha + step);
                changed = true;
            }

            if (_outgoingFadeAlpha > 0f)
            {
                _outgoingFadeAlpha = Mathf.Max(0f, _outgoingFadeAlpha - step);
                changed = true;
                if (_outgoingFadeAlpha <= 0f && _musicCrossfadeSource != null)
                {
                    _musicCrossfadeSource.Stop();
                    _musicCrossfadeSource.clip = null;
                }
            }

            if (changed)
                UpdateSourceVolumes();
        }

        private void OnDestroy()
        {
            ReleaseGeneratedClips();
        }

        public void SetMuted(bool muted)
        {
            Muted = muted;
            if (_ambientSource != null) _ambientSource.mute = muted;
            if (_musicSource != null) _musicSource.mute = muted;
            if (_musicCrossfadeSource != null) _musicCrossfadeSource.mute = muted;
            if (_sfxSource != null) _sfxSource.mute = muted;
        }

        public void ApplyVolumeSettings(float master, float music, float ambient, float sfx)
        {
            _masterVolume = Mathf.Clamp01(master);
            _musicVolume = Mathf.Clamp01(music);
            _ambientVolume = Mathf.Clamp01(ambient);
            _sfxVolume = Mathf.Clamp01(sfx);
            UpdateSourceVolumes();
        }

        private void UpdateSourceVolumes()
        {
            if (_ambientSource != null) _ambientSource.volume = BaseAmbientVolume * _masterVolume * _ambientVolume;
            if (_musicSource != null) _musicSource.volume = TargetMusicVolume * _musicFadeAlpha;
            if (_musicCrossfadeSource != null) _musicCrossfadeSource.volume = TargetMusicVolume * _outgoingFadeAlpha;
            if (_sfxSource != null) _sfxSource.volume = BaseSfxVolume * _masterVolume * _sfxVolume;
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

        public void SyncSeasonMusic(Season season, bool isFestival)
        {
            ActiveMusicSeason = season;
            IsFestivalMusicPlaying = isFestival;

            if (_musicSource == null) return;

            AudioClip desired = ResolveSeasonMusicClip(season, isFestival);
            if (desired == null) return;

            if (_musicSource.clip == desired)
            {
                if (!_musicSource.isPlaying)
                    _musicSource.Play();
                return;
            }

            bool hasActiveTrack = _musicSource.clip != null && _musicSource.isPlaying;
            if (hasActiveTrack && _musicCrossfadeSource != null)
            {
                _musicCrossfadeSource.clip = _musicSource.clip;
                float safeTime = _musicSource.clip.length > 0.04f
                    ? Mathf.Clamp(_musicSource.time, 0f, _musicSource.clip.length - 0.02f)
                    : 0f;
                _musicCrossfadeSource.time = safeTime;
                _musicCrossfadeSource.mute = Muted;
                _outgoingFadeAlpha = Mathf.Max(_musicFadeAlpha, 0.05f);
                _musicCrossfadeSource.Play();

                _musicSource.clip = desired;
                _musicSource.time = 0f;
                _musicSource.mute = Muted;
                _musicFadeAlpha = 0f;
                UpdateSourceVolumes();
                _musicSource.Play();
            }
            else
            {
                if (_musicCrossfadeSource != null)
                {
                    _musicCrossfadeSource.Stop();
                    _musicCrossfadeSource.clip = null;
                }
                _musicSource.clip = desired;
                _musicSource.time = 0f;
                _musicSource.mute = Muted;
                _musicFadeAlpha = 1f;
                _outgoingFadeAlpha = 0f;
                UpdateSourceVolumes();
                _musicSource.Play();
            }
        }

        private AudioClip ResolveSeasonMusicClip(Season season, bool isFestival)
        {
            if (isFestival)
            {
                if (Library != null && Library.FestivalMusic != null)
                    return Library.FestivalMusic;
                return _proceduralFestivalMusic;
            }

            if (Library != null)
            {
                AudioClip seasonalOverride = season switch
                {
                    Season.Spring => Library.SpringFolkMusic,
                    Season.Summer => Library.SummerFolkMusic,
                    Season.Autumn => Library.AutumnFolkMusic,
                    Season.Winter => Library.WinterFolkMusic,
                    _ => null
                };
                if (seasonalOverride != null)
                    return seasonalOverride;

                if (Library.CozyVillageMusic != null)
                    return Library.CozyVillageMusic;
            }

            return _proceduralSeasonMusic.TryGetValue(season, out AudioClip clip)
                ? clip
                : null;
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

        private AudioClip RegisterGeneratedClip(AudioClip clip)
        {
            if (clip != null)
                _generatedClips.Add(clip);
            return clip;
        }

        private void ReleaseGeneratedClips()
        {
            for (int i = 0; i < _generatedClips.Count; i++)
            {
                if (_generatedClips[i] == null) continue;
                if (Application.isPlaying)
                    Destroy(_generatedClips[i]);
                else
                    DestroyImmediate(_generatedClips[i]);
            }
            _generatedClips.Clear();
        }

        // ==================== 4-Season & Festival Vietnamese Pentatonic Folk Tracks ====================

        /// <summary>
        /// Spring (Xuân): bright, hopeful ascending Vietnamese pentatonic motif (C5-D5-E5-G5-A5).
        /// </summary>
        private static AudioClip SynthesizeSpringFolkTrack()
        {
            int len = Mathf.RoundToInt(FolkSampleRate * FolkLoopSeconds);
            var data = new float[len];

            const float c4 = 261.63f, e4 = 329.63f, g4 = 392.00f;
            const float c5 = 523.25f, d5 = 587.33f, e5 = 659.25f, g5 = 783.99f, a5 = 880.00f;

            // Warm sustained bamboo-flute harmony bed (4 phrases x 1.6s = 6.4s)
            AddBambooFlutePhrase(data, FolkSampleRate, 0.0f, c4, 1.65f, 0.070f);
            AddBambooFlutePhrase(data, FolkSampleRate, 1.6f, g4, 1.65f, 0.068f);
            AddBambooFlutePhrase(data, FolkSampleRate, 3.2f, e4, 1.65f, 0.070f);
            AddBambooFlutePhrase(data, FolkSampleRate, 4.8f, g4, 1.65f, 0.068f);

            // Bright hopeful ascending đàn-tranh motif (16 steps x 0.4s = 6.4s)
            float[] melody =
            {
                c5, d5, e5, g5,
                a5, g5, e5, d5,
                c5, e5, g5, a5,
                g5, e5, d5, e5
            };
            for (int i = 0; i < melody.Length; i++)
            {
                float t = i * 0.4f;
                float amp = (i % 4 == 0) ? 0.165f : 0.130f;
                AddDanTranhPluck(data, FolkSampleRate, t, melody[i], 0.95f, amp, 0.0022f);
            }

            // Delicate spring grace plucks on phrase crests
            AddDanTranhPluck(data, FolkSampleRate, 1.40f, e5, 0.65f, 0.075f, 0.0018f);
            AddDanTranhPluck(data, FolkSampleRate, 3.00f, c5, 0.65f, 0.075f, 0.0018f);
            AddDanTranhPluck(data, FolkSampleRate, 4.60f, e5, 0.65f, 0.075f, 0.0018f);
            AddDanTranhPluck(data, FolkSampleRate, 6.20f, d5, 0.65f, 0.070f, 0.0018f);

            ApplyWarmthAndNormalize(data, 0.27f);
            var clip = AudioClip.Create("ProceduralFolk_Spring", len, 1, FolkSampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>
        /// Summer (Hạ): lively pastoral riverside rhythm (G4-A4-C5-D5-E5).
        /// </summary>
        private static AudioClip SynthesizeSummerFolkTrack()
        {
            int len = Mathf.RoundToInt(FolkSampleRate * FolkLoopSeconds);
            var data = new float[len];

            const float d4 = 293.66f, g4 = 392.00f, a4 = 440.00f;
            const float c5 = 523.25f, d5 = 587.33f, e5 = 659.25f;

            // Pastoral bamboo-flute breeze across the rice fields
            AddBambooFlutePhrase(data, FolkSampleRate, 0.0f, g4, 1.60f, 0.065f);
            AddBambooFlutePhrase(data, FolkSampleRate, 1.6f, d4, 1.60f, 0.068f);
            AddBambooFlutePhrase(data, FolkSampleRate, 3.2f, g4, 1.60f, 0.065f);
            AddBambooFlutePhrase(data, FolkSampleRate, 4.8f, a4, 1.60f, 0.062f);

            // Lively riverside swaying đàn-tranh main steps
            float[] mainNotes =
            {
                g4, a4, c5, d5,
                e5, d5, c5, a4,
                g4, c5, d5, e5,
                d5, c5, a4, g4
            };
            for (int i = 0; i < mainNotes.Length; i++)
            {
                float t = i * 0.4f;
                float amp = (i % 4 == 0) ? 0.160f : 0.125f;
                AddDanTranhPluck(data, FolkSampleRate, t, mainNotes[i], 0.80f, amp, 0.0020f);
            }

            // Lilting off-beat riverside ripple notes
            float[] rippleTimes = { 0.6f, 1.4f, 2.2f, 3.0f, 3.8f, 4.6f, 5.4f, 6.2f };
            float[] rippleNotes = { c5, e5, d5, c5, d5, e5, c5, a4 };
            for (int i = 0; i < rippleTimes.Length; i++)
            {
                AddDanTranhPluck(data, FolkSampleRate, rippleTimes[i], rippleNotes[i], 0.55f, 0.082f, 0.0016f);
            }

            ApplyWarmthAndNormalize(data, 0.27f);
            var clip = AudioClip.Create("ProceduralFolk_Summer", len, 1, FolkSampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>
        /// Autumn (Thu): warm golden harvest melody (D4-E4-G4-A4-C5).
        /// </summary>
        private static AudioClip SynthesizeAutumnFolkTrack()
        {
            int len = Mathf.RoundToInt(FolkSampleRate * FolkLoopSeconds);
            var data = new float[len];

            const float a3 = 220.00f;
            const float d4 = 293.66f, e4 = 329.63f, g4 = 392.00f, a4 = 440.00f, c5 = 523.25f;

            // Golden mellow bamboo-flute counter-melody
            AddBambooFlutePhrase(data, FolkSampleRate, 0.0f, d4, 1.75f, 0.075f);
            AddBambooFlutePhrase(data, FolkSampleRate, 1.6f, a3, 1.75f, 0.078f);
            AddBambooFlutePhrase(data, FolkSampleRate, 3.2f, g4, 1.75f, 0.070f);
            AddBambooFlutePhrase(data, FolkSampleRate, 4.8f, e4, 1.75f, 0.072f);

            // Singing lyrical harvest phrases with warm nhấn-nhá vibrato
            float[] times = { 0.0f, 0.4f, 0.8f, 1.4f, 1.8f, 2.4f, 2.8f, 3.2f, 3.6f, 4.0f, 4.6f, 5.2f, 5.6f, 6.0f };
            float[] notes = { d4,   e4,   g4,   a4,   c5,   a4,   g4,   e4,   g4,   a4,   g4,   e4,   d4,   e4   };
            float[] durs  = { 1.0f, 0.9f, 1.2f, 1.0f, 1.3f, 1.1f, 1.0f, 1.1f, 1.0f, 1.3f, 1.1f, 1.0f, 1.2f, 1.0f };
            for (int i = 0; i < times.Length; i++)
            {
                float amp = (i == 0 || i == 4 || i == 9) ? 0.165f : 0.132f;
                AddDanTranhPluck(data, FolkSampleRate, times[i], notes[i], durs[i], amp, 0.0034f);
            }

            ApplyWarmthAndNormalize(data, 0.26f);
            var clip = AudioClip.Create("ProceduralFolk_Autumn", len, 1, FolkSampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>
        /// Winter (Đông): slow tranquil fireside lullaby (A3-C4-D4-E4-G4).
        /// </summary>
        private static AudioClip SynthesizeWinterFolkTrack()
        {
            int len = Mathf.RoundToInt(FolkSampleRate * FolkLoopSeconds);
            var data = new float[len];

            const float a3 = 220.00f, c4 = 261.63f, d4 = 293.66f, e4 = 329.63f, g4 = 392.00f;

            // Slow fireside bamboo-flute drone & lullaby breath
            AddBambooFlutePhrase(data, FolkSampleRate, 0.0f, a3, 3.25f, 0.082f);
            AddBambooFlutePhrase(data, FolkSampleRate, 3.2f, e4, 1.70f, 0.068f);
            AddBambooFlutePhrase(data, FolkSampleRate, 4.8f, d4, 1.70f, 0.072f);

            // Spacious 8-note hearthside lullaby (0.8s spacing, long gentle resonance)
            float[] lullabyNotes = { a3, c4, e4, d4, c4, g4, e4, c4 };
            for (int i = 0; i < lullabyNotes.Length; i++)
            {
                float t = i * 0.8f;
                float amp = (i % 2 == 0) ? 0.150f : 0.118f;
                AddDanTranhPluck(data, FolkSampleRate, t, lullabyNotes[i], 1.75f, amp, 0.0030f);
            }

            // Quiet tender harmonic echo on winter pause
            AddDanTranhPluck(data, FolkSampleRate, 2.0f, c4, 1.25f, 0.065f, 0.0025f);
            AddDanTranhPluck(data, FolkSampleRate, 5.2f, d4, 1.25f, 0.065f, 0.0025f);

            ApplyWarmthAndNormalize(data, 0.24f);
            var clip = AudioClip.Create("ProceduralFolk_Winter", len, 1, FolkSampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>
        /// Festival (Đêm Hội): cheerful celebratory Vietnamese pentatonic melody with soft distant wooden drum pulse.
        /// </summary>
        private static AudioClip SynthesizeFestivalFolkTrack()
        {
            int len = Mathf.RoundToInt(FolkSampleRate * FolkLoopSeconds);
            var data = new float[len];

            const float g4 = 392.00f, a4 = 440.00f;
            const float c5 = 523.25f, d5 = 587.33f, e5 = 659.25f, g5 = 783.99f, a5 = 880.00f, c6 = 1046.50f;

            // Soaring joyful bamboo-flute line
            AddBambooFlutePhrase(data, FolkSampleRate, 0.0f, g4, 1.60f, 0.068f);
            AddBambooFlutePhrase(data, FolkSampleRate, 1.6f, c5, 1.60f, 0.070f);
            AddBambooFlutePhrase(data, FolkSampleRate, 3.2f, a4, 1.60f, 0.068f);
            AddBambooFlutePhrase(data, FolkSampleRate, 4.8f, g4, 1.60f, 0.068f);

            // Celebratory lantern-festival đàn-tranh melody
            float[] melody =
            {
                c5, e5, g5, a5,
                g5, e5, g5, c6,
                a5, g5, e5, d5,
                e5, g5, a5, g5
            };
            for (int i = 0; i < melody.Length; i++)
            {
                float t = i * 0.4f;
                float amp = (i % 4 == 0 || i == 7) ? 0.165f : 0.130f;
                AddDanTranhPluck(data, FolkSampleRate, t, melody[i], 0.85f, amp, 0.0022f);
            }

            // Sparkle grace notes
            AddDanTranhPluck(data, FolkSampleRate, 1.0f, g5, 0.50f, 0.075f, 0.0015f);
            AddDanTranhPluck(data, FolkSampleRate, 2.6f, a5, 0.50f, 0.075f, 0.0015f);
            AddDanTranhPluck(data, FolkSampleRate, 4.2f, g5, 0.50f, 0.075f, 0.0015f);
            AddDanTranhPluck(data, FolkSampleRate, 5.8f, e5, 0.50f, 0.075f, 0.0015f);

            // Soft distant village festival drum (trống hội) & gentle wooden mõ pulse
            float[] drumBeats = { 0.0f, 0.8f, 1.6f, 2.4f, 2.8f, 3.2f, 4.0f, 4.8f, 5.6f, 6.0f };
            for (int i = 0; i < drumBeats.Length; i++)
            {
                bool accent = (i == 0 || i == 5);
                AddSoftWoodenDrum(data, FolkSampleRate, drumBeats[i], 132f, 70f, 0.24f, accent ? 0.145f : 0.105f);
            }

            float[] woodBlockBeats = { 0.4f, 1.2f, 2.0f, 3.6f, 4.4f, 5.2f };
            for (int i = 0; i < woodBlockBeats.Length; i++)
            {
                AddSoftWoodenDrum(data, FolkSampleRate, woodBlockBeats[i], 580f, 490f, 0.075f, 0.048f);
            }

            ApplyWarmthAndNormalize(data, 0.29f);
            var clip = AudioClip.Create("ProceduralFolk_Festival", len, 1, FolkSampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static void AddDanTranhPluck(
            float[] buffer,
            int sr,
            float startSec,
            float freqHz,
            float durSec,
            float amp,
            float vibratoDepth)
        {
            int len = buffer.Length;
            int startIdx = Mathf.RoundToInt(startSec * sr);
            int durSamples = Mathf.RoundToInt(durSec * sr);
            float phase = 0f;
            float twoPiOverSr = Mathf.PI * 2f / sr;

            for (int i = 0; i < durSamples; i++)
            {
                float t = i / (float)sr;
                float norm = i / (float)durSamples;

                float attack = Mathf.Min(1f, t / 0.006f);
                float tailFade = norm > 0.86f ? Mathf.Clamp01((1f - norm) / 0.14f) : 1f;
                float vibEnv = Mathf.Min(1f, t * 2.5f);
                float instFreq = freqHz * (1f + Mathf.Sin(2f * Mathf.PI * 4.8f * t) * vibratoDepth * vibEnv);
                phase += instFreq * twoPiOverSr;

                float h1 = Mathf.Sin(phase) * Mathf.Exp(-t * 2.35f);
                float h2 = 0.36f * Mathf.Sin(phase * 2f) * Mathf.Exp(-t * 4.20f);
                float h3 = 0.14f * Mathf.Sin(phase * 3f) * Mathf.Exp(-t * 6.80f);
                float h4 = 0.05f * Mathf.Sin(phase * 4f) * Mathf.Exp(-t * 10.50f);

                float sample = (h1 + h2 + h3 + h4) * attack * tailFade * amp;
                int idx = (startIdx + i) % len;
                if (idx < 0) idx += len;
                buffer[idx] += sample;
            }
        }

        private static void AddBambooFlutePhrase(
            float[] buffer,
            int sr,
            float startSec,
            float freqHz,
            float durSec,
            float amp)
        {
            int len = buffer.Length;
            int startIdx = Mathf.RoundToInt(startSec * sr);
            int durSamples = Mathf.RoundToInt(durSec * sr);
            float phase = 0f;
            float twoPiOverSr = Mathf.PI * 2f / sr;
            float attackSec = Mathf.Min(0.26f, durSec * 0.25f);
            float releaseSec = Mathf.Min(0.36f, durSec * 0.30f);

            for (int i = 0; i < durSamples; i++)
            {
                float t = i / (float)sr;
                float env = 1f;
                if (t < attackSec)
                {
                    env = 0.5f - 0.5f * Mathf.Cos(Mathf.PI * (t / attackSec));
                }
                else if (t > durSec - releaseSec)
                {
                    float r = Mathf.Clamp01((durSec - t) / releaseSec);
                    env = 0.5f - 0.5f * Mathf.Cos(Mathf.PI * r);
                }

                float vib = Mathf.Sin(2f * Mathf.PI * 4.5f * t) * 0.0032f * Mathf.Min(1f, t * 2.0f);
                phase += freqHz * (1f + vib) * twoPiOverSr;

                float tone = Mathf.Sin(phase) + 0.11f * Mathf.Sin(phase * 2f) + 0.03f * Mathf.Sin(phase * 3f);
                int idx = (startIdx + i) % len;
                if (idx < 0) idx += len;
                buffer[idx] += tone * env * amp;
            }
        }

        private static void AddSoftWoodenDrum(
            float[] buffer,
            int sr,
            float startSec,
            float fStart,
            float fEnd,
            float durSec,
            float amp)
        {
            int len = buffer.Length;
            int startIdx = Mathf.RoundToInt(startSec * sr);
            int durSamples = Mathf.RoundToInt(durSec * sr);
            float phase = 0f;
            float twoPiOverSr = Mathf.PI * 2f / sr;

            for (int i = 0; i < durSamples; i++)
            {
                float t = i / (float)sr;
                float norm = i / (float)durSamples;
                float freq = Mathf.Lerp(fStart, fEnd, norm);
                phase += freq * twoPiOverSr;

                float attack = Mathf.Min(1f, t / 0.004f);
                float decay = Mathf.Exp(-norm * 5.8f) * (1f - norm);
                float sample = (Mathf.Sin(phase) + 0.15f * Mathf.Sin(phase * 1.58f)) * attack * decay * amp;

                int idx = (startIdx + i) % len;
                if (idx < 0) idx += len;
                buffer[idx] += sample;
            }
        }

        private static void ApplyWarmthAndNormalize(float[] buffer, float targetPeak)
        {
            int len = buffer.Length;
            if (len == 0) return;

            // Circular one-pole low-pass warmth filter so the loop seam stays click-free
            float lp = 0f;
            const float alpha = 0.44f;
            int warmup = Mathf.Min(64, len);
            for (int i = len - warmup; i < len; i++)
                lp += (buffer[i] - lp) * alpha;

            float peak = 0f;
            for (int i = 0; i < len; i++)
            {
                lp += (buffer[i] - lp) * alpha;
                buffer[i] = lp;
                float abs = Mathf.Abs(lp);
                if (abs > peak) peak = abs;
            }

            if (peak > 0.0001f)
            {
                float scale = targetPeak / peak;
                for (int i = 0; i < len; i++)
                    buffer[i] *= scale;
            }
        }

        // ==================== Ambient & SFX Procedural Synthesis ====================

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
