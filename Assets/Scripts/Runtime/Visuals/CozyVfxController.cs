using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using WhereKingdomsGrow.Core.Model;
using WhereKingdomsGrow.Core.Systems;

namespace WhereKingdomsGrow.Runtime.Visuals
{
    /// <summary>
    /// Cozy URP Post-Processing (Bloom, ACES Tonemapping, Seasonal ColorAdjustments, soft Vignette)
    /// and lightweight chimney/hearth rising smoke ParticleSystem factory.
    /// Safe in both Graphical Unity Editor and Headless (-nographics) batchmode runs.
    /// </summary>
    public class CozyVfxController : MonoBehaviour
    {
        private static Material _sharedSmokeMaterial;
        private static Texture2D _sharedSmokeTexture;

        private VolumeProfile _runtimeProfile;
        private Bloom _bloom;
        private Tonemapping _tonemapping;
        private ColorAdjustments _colorAdjustments;
        private Vignette _vignette;

        public Volume GlobalVolume { get; private set; }
        public bool EffectsEnabled { get; set; } = true;

        /// <summary>
        /// Creates or configures the child global URP post-processing Volume with cozy Vietnamese defaults.
        /// </summary>
        public void Initialize()
        {
            if (GlobalVolume == null)
            {
                Transform existing = transform.Find("CozyGlobalVolume");
                GameObject volGo = existing != null ? existing.gameObject : new GameObject("CozyGlobalVolume");
                volGo.transform.SetParent(transform, false);
                GlobalVolume = volGo.GetComponent<Volume>() ?? volGo.AddComponent<Volume>();
            }

            GlobalVolume.isGlobal = true;
            GlobalVolume.priority = 10f;
            GlobalVolume.weight = 1f;

            if (_runtimeProfile == null)
            {
                _runtimeProfile = ScriptableObject.CreateInstance<VolumeProfile>();
                _runtimeProfile.name = "WKG_CozyRuntimeVolumeProfile";

                _bloom = _runtimeProfile.Add<Bloom>(overrides: true);
                _bloom.threshold.overrideState = true;
                _bloom.threshold.value = 0.95f;
                _bloom.intensity.overrideState = true;
                _bloom.intensity.value = 0.30f;
                _bloom.scatter.overrideState = true;
                _bloom.scatter.value = 0.65f;

                _tonemapping = _runtimeProfile.Add<Tonemapping>(overrides: true);
                _tonemapping.mode.overrideState = true;
                _tonemapping.mode.value = TonemappingMode.ACES;

                _colorAdjustments = _runtimeProfile.Add<ColorAdjustments>(overrides: true);
                _colorAdjustments.saturation.overrideState = true;
                _colorAdjustments.saturation.value = 8f;
                _colorAdjustments.postExposure.overrideState = true;
                _colorAdjustments.postExposure.value = 0.05f;
                _colorAdjustments.colorFilter.overrideState = true;
                _colorAdjustments.colorFilter.value = new Color(1.0f, 0.99f, 0.97f);

                _vignette = _runtimeProfile.Add<Vignette>(overrides: true);
                _vignette.intensity.overrideState = true;
                _vignette.intensity.value = 0.14f;
                _vignette.smoothness.overrideState = true;
                _vignette.smoothness.value = 0.45f;
            }

            GlobalVolume.sharedProfile = _runtimeProfile;
            GlobalVolume.profile = _runtimeProfile;
            GlobalVolume.enabled = EffectsEnabled;
        }

        /// <summary>
        /// Gently modulates Bloom intensity (richer lantern glow at dusk/night vs crisp midday)
        /// and seasonal ColorAdjustments grading (warm golden Autumn, crisp cool Winter, fresh Spring/Summer).
        /// </summary>
        public void SyncAtmosphere(TimeAndSeasonSystem time)
        {
            if (GlobalVolume == null)
                Initialize();

            GlobalVolume.enabled = EffectsEnabled;
            if (!EffectsEnabled || time == null)
                return;

            if (_bloom != null)
            {
                float t = time.TimeOfDay;
                float targetBloom;
                if (time.AreLanternsLit)
                {
                    targetBloom = 0.42f;
                }
                else
                {
                    // Gentle warm transition right near sunrise/sunset, crisp 0.24f through midday
                    float dawnBlend = Mathf.Clamp01(1f - Mathf.Abs(t - 6.2f) / 1.1f);
                    float duskBlend = Mathf.Clamp01(1f - Mathf.Abs(t - 17.6f) / 1.1f);
                    float golden = Mathf.Max(dawnBlend, duskBlend);
                    targetBloom = Mathf.Lerp(0.24f, 0.34f, golden);
                }

                _bloom.intensity.value = targetBloom;
                _bloom.tint.overrideState = true;
                _bloom.tint.value = time.AreLanternsLit
                    ? new Color(1.0f, 0.94f, 0.84f)
                    : Color.white;
            }

            if (_colorAdjustments != null)
            {
                Color freshBase = time.CurrentSeason == Season.Summer
                    ? new Color(1.01f, 1.00f, 0.96f)
                    : new Color(0.99f, 1.01f, 0.98f);
                Color autumnTint = new Color(1.05f, 0.97f, 0.88f);
                Color winterTint = new Color(0.91f, 0.96f, 1.05f);

                Color seasonFilter = Color.Lerp(freshBase, autumnTint, Mathf.Clamp01(time.AutumnBlend));
                seasonFilter = Color.Lerp(seasonFilter, winterTint, Mathf.Clamp01(time.WinterBlend));

                if (time.AreLanternsLit)
                    seasonFilter = Color.Lerp(seasonFilter, new Color(0.94f, 0.96f, 1.03f), 0.22f);

                _colorAdjustments.colorFilter.value = seasonFilter;

                float targetSat = Mathf.Lerp(8f, 11f, Mathf.Clamp01(time.AutumnBlend));
                targetSat = Mathf.Lerp(targetSat, 2f, Mathf.Clamp01(time.WinterBlend));
                _colorAdjustments.saturation.value = targetSat;

                float targetExp = time.AreLanternsLit ? 0.08f : (time.CurrentSeason == Season.Winter ? 0.03f : 0.05f);
                _colorAdjustments.postExposure.value = targetExp;
            }
        }

        /// <summary>
        /// Attaches a lightweight, cozy rising smoke ParticleSystem (max 35 particles)
        /// using a shared URP Particles/Unlit material and soft radial puff texture.
        /// </summary>
        public static ParticleSystem AttachChimneySmoke(Transform parent, Vector3 localPos, bool isCampfire = false)
        {
            var go = new GameObject(isCampfire ? "CampfireSmokeVfx" : "ChimneySmokeVfx");
            if (parent != null)
                go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.maxParticles = 35;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = isCampfire
                ? new ParticleSystem.MinMaxCurve(2.2f, 3.4f)
                : new ParticleSystem.MinMaxCurve(3.2f, 4.8f);
            main.startSpeed = isCampfire
                ? new ParticleSystem.MinMaxCurve(0.45f, 0.85f)
                : new ParticleSystem.MinMaxCurve(0.32f, 0.62f);
            main.startSize = isCampfire
                ? new ParticleSystem.MinMaxCurve(0.28f, 0.54f)
                : new ParticleSystem.MinMaxCurve(0.34f, 0.68f);
            main.startColor = isCampfire
                ? new Color(0.86f, 0.78f, 0.68f, 0.42f)
                : new Color(0.88f, 0.88f, 0.90f, 0.36f);
            main.gravityModifier = -0.04f;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = isCampfire ? 6.5f : 4.2f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 12f;
            shape.radius = isCampfire ? 0.22f : 0.16f;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0.18f);
            vel.y = new ParticleSystem.MinMaxCurve(0.14f);
            vel.z = new ParticleSystem.MinMaxCurve(0.10f);

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            var sizeCurve = new AnimationCurve(
                new Keyframe(0.0f, 0.52f),
                new Keyframe(0.45f, 1.15f),
                new Keyframe(1.0f, 1.85f));
            sol.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(Color.white, 0f),
                    new GradientColorKey(new Color(0.92f, 0.92f, 0.94f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0.0f, 0.0f),
                    new GradientAlphaKey(0.85f, 0.18f),
                    new GradientAlphaKey(0.55f, 0.65f),
                    new GradientAlphaKey(0.0f, 1.0f)
                });
            col.color = new ParticleSystem.MinMaxGradient(grad);

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sharedMaterial = GetOrCreateSmokeMaterial();

            return ps;
        }

        private static Material GetOrCreateSmokeMaterial()
        {
            if (_sharedSmokeMaterial != null)
                return _sharedSmokeMaterial;

            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Particles/Standard Unlit")
                ?? Shader.Find("Sprites/Default");

            var mat = new Material(shader) { name = "WKG_CozySmokeMat" };
            Texture2D puffTex = GetOrCreateSoftSmokeTexture();
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", puffTex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", puffTex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);

            // Configure clean alpha transparency on URP Particles/Unlit
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;

            _sharedSmokeMaterial = mat;
            return _sharedSmokeMaterial;
        }

        private static Texture2D GetOrCreateSoftSmokeTexture()
        {
            if (_sharedSmokeTexture != null)
                return _sharedSmokeTexture;

            const int res = 32;
            var tex = new Texture2D(res, res, TextureFormat.RGBA32, mipChain: false)
            {
                name = "WKG_SoftSmokePuffTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            var pixels = new Color32[res * res];
            float half = (res - 1) * 0.5f;
            for (int y = 0; y < res; y++)
            {
                for (int x = 0; x < res; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - r);
                    a = a * a * (3f - 2f * a); // smoothstep soft falloff
                    pixels[y * res + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            _sharedSmokeTexture = tex;
            return _sharedSmokeTexture;
        }

        private void OnDestroy()
        {
            if (GlobalVolume != null)
            {
                GlobalVolume.profile = null;
                GlobalVolume.sharedProfile = null;
            }
            if (_runtimeProfile != null)
            {
                if (Application.isPlaying) Destroy(_runtimeProfile);
                else DestroyImmediate(_runtimeProfile);
                _runtimeProfile = null;
            }
        }
    }
}
