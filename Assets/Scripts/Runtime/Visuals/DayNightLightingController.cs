using UnityEngine;
using WhereKingdomsGrow.Core.Model;
using WhereKingdomsGrow.Core.Systems;

namespace WhereKingdomsGrow.Runtime.Visuals
{
    /// <summary>
    /// Smooth 24-hour golden-hour sun/moon lighting, cozy atmospheric fog,
    /// and gentle seasonal rain/snow particle systems following the camera.
    /// </summary>
    public class DayNightLightingController : MonoBehaviour
    {
        public Light SunLight;
        public bool WeatherEffectsEnabled { get; set; } = true;
        private ParticleSystem _rainParticles;
        private ParticleSystem _snowParticles;

        public void Initialize()
        {
            if (SunLight == null)
            {
                SunLight = FindFirstObjectByType<Light>();
                if (SunLight == null || SunLight.type != LightType.Directional)
                {
                    var go = new GameObject("SunLight");
                    SunLight = go.AddComponent<Light>();
                    SunLight.type = LightType.Directional;
                }
            }
            SunLight.shadows = LightShadows.Soft;
            SunLight.shadowStrength = 0.65f;

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 75f;
            RenderSettings.fogEndDistance = 240f;

            _rainParticles = CreateWeatherParticles("RainParticles", new Color(0.75f, 0.85f, 0.96f, 0.55f), 0.14f, 16f, 220f);
            _snowParticles = CreateWeatherParticles("SnowParticles", new Color(0.96f, 0.98f, 1f, 0.85f), 0.22f, 2.4f, 140f);
        }

        private ParticleSystem CreateWeatherParticles(string objName, Color col, float size, float speed, float rate)
        {
            var go = new GameObject(objName);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = 4.5f;
            main.startSpeed = speed;
            main.startSize = size;
            main.startColor = col;
            main.maxParticles = 900;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = rate;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(70f, 1f, 70f);
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

            var rend = go.GetComponent<ParticleSystemRenderer>();
            Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit") ?? Shader.Find("Sprites/Default");
            var mat = new Material(s);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
            rend.sharedMaterial = mat;

            ps.Stop();
            return ps;
        }

        public void Sync(TimeAndSeasonSystem time, Camera cam)
        {
            if (SunLight == null) Initialize();

            float t = time.TimeOfDay; // 0..24
            // Sun rises ~06:00, peaks ~12:30, sets ~19:00
            bool isDay = t >= 5.5f && t <= 19.5f;
            float pitch = isDay ? Mathf.Clamp(Mathf.Sin(Mathf.Clamp01((t - 5.5f) / 14f) * Mathf.PI) * 68f + 12f, 10f, 76f) : 42f;
            float yaw = isDay ? Mathf.Lerp(-75f, 105f, Mathf.Clamp01((t - 5.5f) / 14f)) : 145f;
            SunLight.transform.rotation = Quaternion.Euler(pitch, yaw, 0f);

            // Warm golden-hour color palette
            Color daySun = time.CurrentSeason == Season.Winter
                ? new Color(0.95f, 0.96f, 1.0f)
                : new Color(1.0f, 0.95f, 0.84f);
            Color duskSun = new Color(1.0f, 0.62f, 0.34f);
            Color moonLight = new Color(0.45f, 0.58f, 0.84f);

            float dayFactor = Mathf.Clamp01(Mathf.Sin(Mathf.Clamp01((t - 5.5f) / 14f) * Mathf.PI) * 1.6f);
            float goldenFactor = Mathf.Clamp01(1f - Mathf.Abs(t - 6.5f) * 0.65f) + Mathf.Clamp01(1f - Mathf.Abs(t - 18.2f) * 0.65f);
            goldenFactor = Mathf.Clamp01(goldenFactor);

            Color sunCol = Color.Lerp(moonLight, Color.Lerp(daySun, duskSun, goldenFactor * 0.8f), dayFactor);
            if (time.CurrentWeather == WeatherType.Rain || time.CurrentWeather == WeatherType.Cloudy)
                sunCol = Color.Lerp(sunCol, new Color(0.74f, 0.78f, 0.84f), 0.35f);

            SunLight.color = sunCol;
            SunLight.intensity = Mathf.Lerp(0.48f, time.CurrentWeather == WeatherType.Rain ? 1.15f : 1.55f, dayFactor);

            Color skyFog = Color.Lerp(
                new Color(0.09f, 0.13f, 0.22f),
                time.CurrentSeason == Season.Winter ? new Color(0.78f, 0.84f, 0.90f) : new Color(0.76f, 0.84f, 0.82f),
                dayFactor);
            skyFog = Color.Lerp(skyFog, new Color(0.92f, 0.68f, 0.48f), goldenFactor * 0.45f);

            RenderSettings.fogColor = skyFog;
            RenderSettings.ambientSkyColor = Color.Lerp(new Color(0.16f, 0.20f, 0.32f), new Color(0.58f, 0.66f, 0.70f), dayFactor);
            RenderSettings.ambientEquatorColor = Color.Lerp(new Color(0.12f, 0.14f, 0.20f), new Color(0.52f, 0.50f, 0.42f), dayFactor);
            RenderSettings.ambientGroundColor = Color.Lerp(new Color(0.08f, 0.08f, 0.10f), new Color(0.32f, 0.30f, 0.24f), dayFactor);

            if (cam != null)
            {
                cam.backgroundColor = skyFog;
                cam.clearFlags = CameraClearFlags.SolidColor;
                Vector3 weatherAnchor = cam.transform.position + cam.transform.forward * 22f;
                weatherAnchor.y = 32f;
                _rainParticles.transform.position = weatherAnchor;
                _snowParticles.transform.position = weatherAnchor;
            }

            ToggleParticles(_rainParticles, WeatherEffectsEnabled && time.CurrentWeather == WeatherType.Rain, clearWhenStopped: !WeatherEffectsEnabled);
            ToggleParticles(_snowParticles, WeatherEffectsEnabled && time.CurrentWeather == WeatherType.Snow, clearWhenStopped: !WeatherEffectsEnabled);
        }

        private static void ToggleParticles(ParticleSystem ps, bool active, bool clearWhenStopped = false)
        {
            if (ps == null) return;
            if (active && !ps.isPlaying) ps.Play();
            else if (!active && (ps.isPlaying || (clearWhenStopped && ps.particleCount > 0)))
            {
                ps.Stop(true, clearWhenStopped
                    ? ParticleSystemStopBehavior.StopEmittingAndClear
                    : ParticleSystemStopBehavior.StopEmitting);
            }
        }
    }
}
