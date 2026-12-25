using System.Collections.Generic;
using UnityEngine;
using WhereKingdomsGrow.Core.Model;
using WhereKingdomsGrow.Runtime.Profiles;

namespace WhereKingdomsGrow.Runtime.Visuals
{
    public class BuildingVisualHandle : MonoBehaviour
    {
        public int BuildingId;
        public BuildingType CurrentType;
        public int CurrentStage = -1;
        public GameObject ModelRoot;
        public Light WarmLight;
        public ParticleSystem SmokeVfx;
        public Transform CropLayer;
        public Renderer CropRenderer;
        public GameObject SelectionRing;
    }

    public class VillagerVisualHandle : MonoBehaviour
    {
        public int VillagerId;
        public Transform BodyRoot;
        public Transform CarriedBundle;
        public MeshRenderer CarriedRenderer;
        public Transform MilitiaSpear;
        public TextMesh EmotionBadge;
        public VillagerAnimatorBridge AnimatorBridge;
        public float WalkPhase;
    }

    /// <summary>
    /// Procedural Low-Poly Stylized Ancient Vietnamese 3D Factory!
    /// Checks VisualRegistrySO first so any custom user Prefab overrides procedural meshes seamlessly.
    /// </summary>
    public class VietnameseModelFactory : IVillageModelFactory
    {
        private readonly VisualRegistrySO _registry;
        private readonly bool _useCustomOverrides;
        private readonly Material _litMat;
        private readonly Material _windFoliageMat;
        private readonly Material _lanternGlowMat;
        private readonly Material _waterMat;
        private readonly Material _ringMat;
        private readonly Dictionary<string, Mesh> _meshCache = new Dictionary<string, Mesh>();

        // Authentic Warm Ancient Vietnamese Color Palette
        private static readonly Color ColTerracotta = new Color(0.71f, 0.27f, 0.18f);
        private static readonly Color ColDarkWood = new Color(0.32f, 0.20f, 0.12f);
        private static readonly Color ColWarmWood = new Color(0.54f, 0.36f, 0.20f);
        private static readonly Color ColPlaster = new Color(0.90f, 0.85f, 0.74f);
        private static readonly Color ColMudWall = new Color(0.76f, 0.65f, 0.47f);
        private static readonly Color ColThatch = new Color(0.78f, 0.64f, 0.35f);
        private static readonly Color ColBamboo = new Color(0.52f, 0.66f, 0.31f);
        private static readonly Color ColBambooDry = new Color(0.74f, 0.68f, 0.40f);
        private static readonly Color ColStone = new Color(0.56f, 0.54f, 0.50f);
        private static readonly Color ColIron = new Color(0.36f, 0.39f, 0.45f);
        private static readonly Color ColLeaf = new Color(0.24f, 0.50f, 0.22f);
        private static readonly Color ColLeafBright = new Color(0.35f, 0.64f, 0.26f);
        private static readonly Color ColGoldTrim = new Color(0.84f, 0.66f, 0.22f);
        private static readonly Color ColLanternRed = new Color(0.88f, 0.22f, 0.14f);
        private static readonly Color ColFire = new Color(1.00f, 0.58f, 0.12f);
        private static readonly Color ColNonLa = new Color(0.89f, 0.80f, 0.54f);
        private static readonly Color ColSkin = new Color(0.88f, 0.72f, 0.58f);

        public VietnameseModelFactory(VisualRegistrySO registry, bool useCustomOverrides = true)
        {
            _registry = registry;
            _useCustomOverrides = useCustomOverrides;

            Shader litShader = Shader.Find("WhereKingdomsGrow/URP/StylizedVertexLit") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Shader waterShader = Shader.Find("WhereKingdomsGrow/URP/StylizedWater") ?? litShader;

            _litMat = new Material(litShader) { name = "WKG_StylizedLitMat" };

            _windFoliageMat = new Material(litShader) { name = "WKG_WindFoliageMat" };
            if (_windFoliageMat.HasProperty("_WindStrength"))
                _windFoliageMat.SetFloat("_WindStrength", 0.14f);

            _lanternGlowMat = new Material(litShader) { name = "WKG_LanternGlowMat" };
            if (_lanternGlowMat.HasProperty("_EmissionColor"))
                _lanternGlowMat.SetColor("_EmissionColor", new Color(1.4f, 0.72f, 0.20f));

            _waterMat = new Material(waterShader) { name = "WKG_PaddyWaterMat" };

            _ringMat = new Material(litShader) { name = "WKG_SelectionRingMat" };
            if (_ringMat.HasProperty("_EmissionColor"))
                _ringMat.SetColor("_EmissionColor", new Color(0.85f, 0.75f, 0.25f));
        }

        public BuildingVisualHandle CreateBuildingVisual(BuildingInstance b, Transform parent)
        {
            var root = new GameObject($"Building_{b.Id}_{b.Type}");
            root.transform.SetParent(parent, false);
            var handle = root.AddComponent<BuildingVisualHandle>();
            handle.BuildingId = b.Id;
            RebuildBuildingStage(handle, b);

            // Click collider for building selection
            var col = root.AddComponent<SphereCollider>();
            col.radius = Mathf.Max(1.8f, b.Definition.FootprintRadius * 0.85f);
            col.center = new Vector3(0f, 1.4f, 0f);

            // Selection halo ring (hidden by default)
            var ringGo = new GameObject("SelectionRing");
            ringGo.transform.SetParent(root.transform, false);
            ringGo.transform.localPosition = new Vector3(0f, 0.12f, 0f);
            var mf = ringGo.AddComponent<MeshFilter>();
            mf.sharedMesh = GetOrCreateMesh($"ring_{Mathf.RoundToInt(b.Definition.FootprintRadius * 10)}", () => BuildRingMesh(b.Definition.FootprintRadius + 0.55f));
            ringGo.AddComponent<MeshRenderer>().sharedMaterial = _ringMat;
            ringGo.SetActive(false);
            handle.SelectionRing = ringGo;

            return handle;
        }

        public void RebuildBuildingStage(BuildingVisualHandle handle, BuildingInstance b)
        {
            int stage = b.VisualStage;
            if (handle.CurrentStage == stage && handle.CurrentType == b.Type && handle.ModelRoot != null)
                return;

            handle.CurrentStage = stage;
            handle.CurrentType = b.Type;

            if (handle.ModelRoot != null)
            {
                if (Application.isPlaying) Object.Destroy(handle.ModelRoot);
                else Object.DestroyImmediate(handle.ModelRoot);
            }
            handle.WarmLight = null;
            handle.SmokeVfx = null;
            handle.CropLayer = null;
            handle.CropRenderer = null;

            // Check custom user override in VisualRegistrySO first (when BlenderCustomAssets mode is active)!
            if (_useCustomOverrides && _registry != null && _registry.TryGetBuildingPrefab(b.Type, stage, out GameObject customPrefab))
            {
                var inst = Object.Instantiate(customPrefab, handle.transform);
                handle.ModelRoot = inst;
                BindCustomBuildingSockets(handle, inst, b, stage);
                return;
            }

            var modelRoot = new GameObject($"Visual_Stage{stage}");
            modelRoot.transform.SetParent(handle.transform, false);
            handle.ModelRoot = modelRoot;

            if (stage == 0)
            {
                AttachMesh(modelRoot, $"site_{b.Type}", () => BuildSiteStakesMesh(b.Definition.FootprintRadius), _litMat);
                return;
            }
            if (stage == 1)
            {
                AttachMesh(modelRoot, $"frame_{b.Type}", () => BuildTimberFrameMesh(b.Definition.FootprintRadius), _litMat);
                return;
            }

            // Stage 2: Finished iconic ancient Vietnamese structure!
            AttachMesh(modelRoot, $"bldg_{b.Type}", () => BuildFinishedBuildingMesh(b.Type), _litMat);

            // Special Rice Paddy flooded water + seasonal growing stalks!
            if (b.Type == BuildingType.RicePaddy)
            {
                var waterGo = new GameObject("PaddyWater");
                waterGo.transform.SetParent(modelRoot.transform, false);
                AttachMesh(waterGo, "paddy_water", () => BuildPaddyWaterMesh(), _waterMat);

                var cropGo = new GameObject("RiceStalks");
                cropGo.transform.SetParent(modelRoot.transform, false);
                cropGo.transform.localPosition = new Vector3(0f, 0.20f, 0f);
                var mr = AttachMesh(cropGo, "paddy_stalks", () => BuildRiceStalksMesh(), new Material(_windFoliageMat));
                handle.CropLayer = cropGo.transform;
                handle.CropRenderer = mr;
            }

            // Warm lantern / campfire glow at dusk!
            if (b.Type == BuildingType.Campfire || b.Type == BuildingType.CommunalHouse || b.Type == BuildingType.TeaHouse ||
                b.Type == BuildingType.ThatchHut || b.Type == BuildingType.TileHouse || b.Type == BuildingType.VillageKitchen ||
                b.Type == BuildingType.Blacksmith || b.Type == BuildingType.VillageMarket || b.Type == BuildingType.VillageGate ||
                b.Type == BuildingType.RiverTradeDock)
            {
                var lanternGo = new GameObject("WarmGlow");
                lanternGo.transform.SetParent(modelRoot.transform, false);
                float lightY = b.Type == BuildingType.Campfire ? 1.1f : 2.8f;
                lanternGo.transform.localPosition = new Vector3(0f, lightY, b.Type == BuildingType.Campfire ? 0f : b.Definition.FootprintRadius * 0.45f);
                var light = lanternGo.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(1f, 0.66f, 0.28f);
                light.range = b.Type == BuildingType.CommunalHouse ? 16f : 10f;
                light.intensity = b.Type == BuildingType.Campfire ? 4.5f : 2.6f;
                light.shadows = LightShadows.None;
                handle.WarmLight = light;

                if (b.Type != BuildingType.Campfire)
                {
                    // Hanging glowing paper lantern mesh
                    var lampVisual = new GameObject("PaperLantern");
                    lampVisual.transform.SetParent(lanternGo.transform, false);
                    AttachMesh(lampVisual, "lantern_orb", BuildLanternMesh, _lanternGlowMat);
                }
            }

            // Cozy rising chimney / hearth smoke emitter on warm village hubs
            if (HasChimneySmoke(b.Type))
            {
                handle.SmokeVfx = CozyVfxController.AttachChimneySmoke(
                    modelRoot.transform,
                    GetDefaultSmokeOffset(b.Type),
                    isCampfire: b.Type == BuildingType.Campfire);
            }
        }

        public GameObject CreatePlacementGhost(BuildingType type)
        {
            var go = new GameObject($"Ghost_{type}");
            var ghostMat = new Material(_litMat);
            if (_useCustomOverrides && _registry != null && _registry.TryGetBuildingPrefab(type, 2, out GameObject customPrefab))
            {
                var inst = Object.Instantiate(customPrefab, go.transform);
                foreach (var c in inst.GetComponentsInChildren<Collider>(true))
                {
                    if (Application.isPlaying) Object.Destroy(c);
                    else Object.DestroyImmediate(c);
                }
                foreach (var l in inst.GetComponentsInChildren<Light>(true))
                {
                    if (Application.isPlaying) Object.Destroy(l);
                    else Object.DestroyImmediate(l);
                }
                foreach (var ps in inst.GetComponentsInChildren<ParticleSystem>(true))
                {
                    if (Application.isPlaying) Object.Destroy(ps);
                    else Object.DestroyImmediate(ps);
                }
                foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                    r.sharedMaterial = ghostMat;
                return go;
            }
            AttachMesh(go, $"bldg_{type}", () => BuildFinishedBuildingMesh(type), ghostMat);
            return go;
        }

        public VillagerVisualHandle CreateVillagerVisual(VillagerEntity v, Transform parent)
        {
            var root = new GameObject($"Villager_{v.Id}_{v.Name}");
            root.transform.SetParent(parent, false);
            var handle = root.AddComponent<VillagerVisualHandle>();
            handle.VillagerId = v.Id;

            var col = root.AddComponent<CapsuleCollider>();
            col.radius = 0.55f;
            col.height = 1.9f;
            col.center = new Vector3(0f, 0.95f, 0f);

            GameObject custom = _useCustomOverrides && _registry != null ? (v.IsFemale ? _registry.VillagerFemalePrefab : _registry.VillagerMalePrefab) : null;
            if (custom != null)
            {
                var inst = Object.Instantiate(custom, root.transform);
                handle.BodyRoot = inst.transform;

                // Bind optional Blender sockets (Socket_Carry / Socket_Weapon)
                Transform carryParent = FindChildRecursive(inst.transform, "Socket_Carry") ?? inst.transform;
                var bundle = new GameObject("CarriedBundle");
                bundle.transform.SetParent(carryParent, false);
                bundle.transform.localPosition = carryParent == inst.transform ? new Vector3(0.32f, 1.05f, 0.25f) : Vector3.zero;
                handle.CarriedRenderer = AttachMesh(bundle, "carry_bundle", BuildCarryBundleMesh, new Material(_litMat));
                bundle.SetActive(false);
                handle.CarriedBundle = bundle.transform;

                Transform weaponParent = FindChildRecursive(inst.transform, "Socket_Weapon") ?? inst.transform;
                var spear = new GameObject("MilitiaSpear");
                spear.transform.SetParent(weaponParent, false);
                spear.transform.localPosition = weaponParent == inst.transform ? new Vector3(0.34f, 0.7f, 0.15f) : Vector3.zero;
                AttachMesh(spear, "militia_spear", BuildMilitiaSpearMesh, _litMat);
                spear.SetActive(false);
                handle.MilitiaSpear = spear.transform;
            }
            else
            {
                var body = new GameObject("Body");
                body.transform.SetParent(root.transform, false);
                handle.BodyRoot = body.transform;

                int paletteIdx = Mathf.Abs(v.Id) % 4;
                string key = $"villager_{(v.IsFemale ? "f" : "m")}_{paletteIdx}";
                AttachMesh(body, key, () => BuildVietnameseVillagerMesh(v.IsFemale, paletteIdx), _litMat);

                // Carried resource bundle on shoulder/hands
                var bundle = new GameObject("CarriedBundle");
                bundle.transform.SetParent(body.transform, false);
                bundle.transform.localPosition = new Vector3(0.32f, 1.05f, 0.25f);
                handle.CarriedRenderer = AttachMesh(bundle, "carry_bundle", BuildCarryBundleMesh, new Material(_litMat));
                bundle.SetActive(false);
                handle.CarriedBundle = bundle.transform;

                // Bamboo militia spear (shown when rallied!)
                var spear = new GameObject("MilitiaSpear");
                spear.transform.SetParent(body.transform, false);
                spear.transform.localPosition = new Vector3(0.34f, 0.7f, 0.15f);
                AttachMesh(spear, "militia_spear", BuildMilitiaSpearMesh, _litMat);
                spear.SetActive(false);
                handle.MilitiaSpear = spear.transform;
            }

            // World-space cozy emotion bubble above conical hat
            var emoGo = new GameObject("EmotionBadge");
            emoGo.transform.SetParent(root.transform, false);
            emoGo.transform.localPosition = new Vector3(0f, 2.35f, 0f);
            var tm = emoGo.AddComponent<TextMesh>();
            tm.fontSize = 36;
            tm.characterSize = 0.14f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = new Color(1f, 0.95f, 0.72f);
            tm.text = "";
            handle.EmotionBadge = tm;

            var animBridge = root.GetComponentInChildren<VillagerAnimatorBridge>(true)
                ?? root.AddComponent<VillagerAnimatorBridge>();
            animBridge.InitializeSockets();
            handle.AnimatorBridge = animBridge;

            return handle;
        }

        public GameObject CreateResourceNodeVisual(WorldResourceNode node, Transform parent)
        {
            var go = new GameObject($"Node_{node.Id}_{node.Type}");
            go.transform.SetParent(parent, false);

            if (_useCustomOverrides && _registry != null && _registry.TryGetNodePrefab(node.Type, out GameObject custom))
            {
                Object.Instantiate(custom, go.transform);
                return go;
            }

            bool sways = node.Type == WorldNodeType.TimberTree || node.Type == WorldNodeType.BambooGrove || node.Type == WorldNodeType.BerryBush;
            AttachMesh(go, $"node_{node.Type}_{node.Id % 3}", () => BuildResourceNodeMesh(node.Type, node.Id % 3), sways ? _windFoliageMat : _litMat);
            return go;
        }

        public GameObject CreateThreatVisual(ThreatEntity t, Transform parent)
        {
            var go = new GameObject($"Threat_{t.Id}_{t.Type}");
            go.transform.SetParent(parent, false);
            GameObject custom = _useCustomOverrides && _registry != null ? (t.Type == ThreatType.ForestWolf ? _registry.WolfPrefab : _registry.BanditPrefab) : null;
            if (custom != null)
            {
                Object.Instantiate(custom, go.transform);
                return go;
            }
            AttachMesh(go, $"threat_{t.Type}", () => BuildThreatMesh(t.Type), _litMat);
            return go;
        }

        public GameObject CreateArrowVisual(Transform parent)
        {
            var go = new GameObject("Arrow");
            go.transform.SetParent(parent, false);
            AttachMesh(go, "arrow_mesh", BuildArrowMesh, _litMat);
            return go;
        }

        public GameObject CreateBuffaloVisual(BuffaloEntity b, Transform parent)
        {
            var go = new GameObject($"Buffalo_{b.Id}");
            go.transform.SetParent(parent, false);

            if (_useCustomOverrides && _registry != null && _registry.BuffaloPrefab != null)
            {
                var inst = Object.Instantiate(_registry.BuffaloPrefab, go.transform);
                if (go.transform.Find("CarriedCargo") == null)
                {
                    Transform existingCargo = FindChildRecursive(inst.transform, "CarriedCargo");
                    if (existingCargo != null)
                    {
                        existingCargo.SetParent(go.transform, true);
                        existingCargo.gameObject.SetActive(false);
                    }
                    else
                    {
                        Transform socket = FindChildRecursive(inst.transform, "Socket_Cargo");
                        var customCargo = new GameObject("CarriedCargo");
                        customCargo.transform.SetParent(go.transform, false);
                        customCargo.transform.localPosition = socket != null ? socket.localPosition : new Vector3(0f, 0f, -1.65f);
                        AttachMesh(customCargo, "buffalo_oxcart", BuildOxCartCargoMesh, _litMat);
                        customCargo.SetActive(false);
                    }
                }
                var customBridge = go.GetComponentInChildren<VillagerAnimatorBridge>(true)
                    ?? go.AddComponent<VillagerAnimatorBridge>();
                customBridge.InitializeSockets();
                return go;
            }

            AttachMesh(go, "vietnamese_buffalo", BuildVietnameseBuffaloMesh, _litMat);

            // Toggleable wooden ox-cart / heavy cargo sled towed behind buffalo
            var cargo = new GameObject("CarriedCargo");
            cargo.transform.SetParent(go.transform, false);
            cargo.transform.localPosition = new Vector3(0f, 0f, -1.65f);
            AttachMesh(cargo, "buffalo_oxcart", BuildOxCartCargoMesh, _litMat);
            cargo.SetActive(false);

            var bridge = go.GetComponentInChildren<VillagerAnimatorBridge>(true)
                ?? go.AddComponent<VillagerAnimatorBridge>();
            bridge.InitializeSockets();

            return go;
        }

        public GameObject CreateTradeBoatVisual(Transform parent)
        {
            var go = new GameObject("VietnameseTradeBoat");
            go.transform.SetParent(parent, false);
            if (_useCustomOverrides && _registry != null && _registry.TradeBoatPrefab != null)
            {
                Object.Instantiate(_registry.TradeBoatPrefab, go.transform);
                return go;
            }
            AttachMesh(go, "vietnamese_trade_boat", BuildTradeBoatMesh, _litMat);

            var bowLamp = new GameObject("BowLantern");
            bowLamp.transform.SetParent(go.transform, false);
            bowLamp.transform.localPosition = new Vector3(0f, 1.42f, 2.95f);
            AttachMesh(bowLamp, "lantern_orb", BuildLanternMesh, _lanternGlowMat);

            var light = bowLamp.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1.0f, 0.70f, 0.28f);
            light.range = 10f;
            light.intensity = 2.2f;
            light.shadows = LightShadows.None;

            return go;
        }

        public GameObject CreateRiverLanternVisual(Transform parent)
        {
            var go = new GameObject("VietnameseRiverLantern");
            go.transform.SetParent(parent, false);
            if (_useCustomOverrides && _registry != null && _registry.RiverLanternPrefab != null)
            {
                Object.Instantiate(_registry.RiverLanternPrefab, go.transform);
                return go;
            }
            AttachMesh(go, "river_lantern_lotus", BuildRiverLanternLotusMesh, _litMat);

            var glowGo = new GameObject("LanternCandle");
            glowGo.transform.SetParent(go.transform, false);
            glowGo.transform.localPosition = new Vector3(0f, 0.22f, 0f);
            AttachMesh(glowGo, "river_lantern_orb", BuildRiverLanternOrbMesh, _lanternGlowMat);

            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1.0f, 0.72f, 0.28f);
            light.range = 6.5f;
            light.intensity = 1.6f;
            light.shadows = LightShadows.None;

            return go;
        }

        private void BindCustomBuildingSockets(BuildingVisualHandle handle, GameObject inst, BuildingInstance b, int stage)
        {
            // Wire warm light via existing Light component or Blender Socket_Lantern Empty
            Light existingLight = inst.GetComponentInChildren<Light>(true);
            if (existingLight != null)
            {
                handle.WarmLight = existingLight;
            }
            else if (stage >= 2)
            {
                Transform lanternSocket = FindChildRecursive(inst.transform, "Socket_Lantern");
                if (lanternSocket != null)
                {
                    var lightGo = new GameObject("WarmGlow");
                    lightGo.transform.SetParent(lanternSocket, false);
                    var light = lightGo.AddComponent<Light>();
                    light.type = LightType.Point;
                    light.color = new Color(1f, 0.66f, 0.28f);
                    light.range = b.Type == BuildingType.CommunalHouse ? 16f : 10f;
                    light.intensity = b.Type == BuildingType.Campfire ? 4.5f : 2.6f;
                    light.shadows = LightShadows.None;
                    handle.WarmLight = light;
                }
            }

            // Wire RicePaddy crop layer on Blender override prefabs (or attach fallback stalks)
            if (b.Type == BuildingType.RicePaddy && stage >= 2)
            {
                Transform existingCrop = FindChildRecursive(inst.transform, "RiceStalks")
                    ?? FindChildRecursive(inst.transform, "CropLayer");
                if (existingCrop != null)
                {
                    handle.CropLayer = existingCrop;
                    handle.CropRenderer = existingCrop.GetComponentInChildren<Renderer>(true);
                }
                else
                {
                    var cropGo = new GameObject("RiceStalks");
                    cropGo.transform.SetParent(inst.transform, false);
                    cropGo.transform.localPosition = new Vector3(0f, 0.20f, 0f);
                    var mr = AttachMesh(cropGo, "paddy_stalks", () => BuildRiceStalksMesh(), new Material(_windFoliageMat));
                    handle.CropLayer = cropGo.transform;
                    handle.CropRenderer = mr;
                }
            }

            // Wire chimney / campfire smoke VFX on Stage 2 (existing ParticleSystem, Socket_Smoke, or default offset)
            if (stage >= 2)
            {
                ParticleSystem existingPs = inst.GetComponentInChildren<ParticleSystem>(true);
                if (existingPs != null)
                {
                    handle.SmokeVfx = existingPs;
                }
                else if (HasChimneySmoke(b.Type))
                {
                    Transform smokeSocket = FindChildRecursive(inst.transform, "Socket_Smoke");
                    if (smokeSocket != null)
                    {
                        handle.SmokeVfx = CozyVfxController.AttachChimneySmoke(
                            smokeSocket,
                            Vector3.zero,
                            isCampfire: b.Type == BuildingType.Campfire);
                    }
                    else
                    {
                        handle.SmokeVfx = CozyVfxController.AttachChimneySmoke(
                            inst.transform,
                            GetDefaultSmokeOffset(b.Type),
                            isCampfire: b.Type == BuildingType.Campfire);
                    }
                }
            }
        }

        private static bool HasChimneySmoke(BuildingType type) =>
            type == BuildingType.Campfire ||
            type == BuildingType.TileHouse ||
            type == BuildingType.VillageKitchen ||
            type == BuildingType.Blacksmith ||
            type == BuildingType.CommunalHouse;

        private static Vector3 GetDefaultSmokeOffset(BuildingType type) => type switch
        {
            BuildingType.Campfire => new Vector3(0f, 1.25f, 0f),
            BuildingType.TileHouse => new Vector3(-1.60f, 4.15f, -0.95f),
            BuildingType.VillageKitchen => new Vector3(-1.80f, 4.45f, -1.10f),
            BuildingType.Blacksmith => new Vector3(-1.80f, 4.45f, -1.10f),
            BuildingType.CommunalHouse => new Vector3(0f, 5.45f, -0.80f),
            _ => new Vector3(0f, 3.60f, 0f)
        };

        private static Transform FindChildRecursive(Transform root, string targetName)
        {
            if (root == null) return null;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                if (child.name == targetName) return child;
                Transform nested = FindChildRecursive(child, targetName);
                if (nested != null) return nested;
            }
            return null;
        }

        private MeshRenderer AttachMesh(GameObject go, string cacheKey, System.Func<Mesh> builder, Material mat)
        {
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = GetOrCreateMesh(cacheKey, builder);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            return mr;
        }

        private Mesh GetOrCreateMesh(string key, System.Func<Mesh> creator)
        {
            if (!_meshCache.TryGetValue(key, out Mesh mesh) || mesh == null)
            {
                mesh = creator();
                _meshCache[key] = mesh;
            }
            return mesh;
        }

        // ==================== PROCEDURAL VIETNAMESE BUILDING MESHES ====================

        private Mesh BuildSiteStakesMesh(float radius)
        {
            var b = new ProceduralMeshBuilder();
            float r = Mathf.Max(1.4f, radius * 0.78f);
            // Flattened tamped earth pad
            b.AddBox(new Vector3(0f, 0.05f, 0f), new Vector3(r * 1.9f, 0.1f, r * 1.9f), new Color(0.56f, 0.44f, 0.30f));
            // 4 corner bamboo stakes + small pile of logs
            Vector3[] corners = { new Vector3(-r, 0, -r), new Vector3(r, 0, -r), new Vector3(r, 0, r), new Vector3(-r, 0, r) };
            for (int i = 0; i < 4; i++)
                b.AddCylinder(corners[i], 0.08f, 0.07f, 1.0f, 5, ColBambooDry);
            b.AddBox(new Vector3(-0.6f, 0.25f, 0f), new Vector3(1.5f, 0.32f, 0.35f), ColWarmWood, 12f);
            b.AddBox(new Vector3(-0.5f, 0.25f, 0.45f), new Vector3(1.4f, 0.30f, 0.32f), ColBamboo, -8f);
            return b.Build("SiteStakes");
        }

        private Mesh BuildTimberFrameMesh(float radius)
        {
            var b = new ProceduralMeshBuilder();
            float w = Mathf.Max(2.2f, radius * 1.35f);
            float h = Mathf.Clamp(radius * 0.85f, 2.0f, 3.8f);
            b.AddBox(new Vector3(0f, 0.12f, 0f), new Vector3(w * 1.1f, 0.24f, w * 1.1f), ColStone * 0.9f);
            float hx = w * 0.45f;
            Vector3[] posts = { new Vector3(-hx, 0.2f, -hx), new Vector3(hx, 0.2f, -hx), new Vector3(hx, 0.2f, hx), new Vector3(-hx, 0.2f, hx) };
            for (int i = 0; i < 4; i++)
                b.AddCylinder(posts[i], 0.14f, 0.12f, h, 6, ColDarkWood);
            // Cross beams + bamboo scaffolding
            b.AddBox(new Vector3(0f, h + 0.15f, -hx), new Vector3(w, 0.18f, 0.18f), ColWarmWood);
            b.AddBox(new Vector3(0f, h + 0.15f, hx), new Vector3(w, 0.18f, 0.18f), ColWarmWood);
            b.AddBox(new Vector3(-hx, h + 0.15f, 0f), new Vector3(0.18f, 0.18f, w), ColWarmWood);
            b.AddBox(new Vector3(hx, h + 0.15f, 0f), new Vector3(0.18f, 0.18f, w), ColWarmWood);
            // Partial low mud/plank walls
            b.AddBox(new Vector3(0f, 0.75f, hx), new Vector3(w * 0.9f, 1.1f, 0.22f), ColMudWall);
            b.AddBox(new Vector3(-hx, 0.75f, 0f), new Vector3(0.22f, 1.1f, w * 0.9f), ColMudWall);
            return b.Build("TimberFrame");
        }

        private Mesh BuildFinishedBuildingMesh(BuildingType type)
        {
            var b = new ProceduralMeshBuilder();
            switch (type)
            {
                case BuildingType.Campfire:
                    // Stone ring, crossed logs, warm stylized flame & small pioneer lean-to tent
                    for (int i = 0; i < 9; i++)
                    {
                        float a = i * Mathf.PI * 2f / 9f;
                        b.AddPolyBlob(new Vector3(Mathf.Cos(a) * 1.05f, 0.18f, Mathf.Sin(a) * 1.05f), new Vector3(0.32f, 0.24f, 0.30f), ColStone, 2, 5, i + 1);
                    }
                    b.AddBox(new Vector3(0f, 0.22f, 0f), new Vector3(1.2f, 0.22f, 0.24f), ColDarkWood, 25f);
                    b.AddBox(new Vector3(0f, 0.26f, 0f), new Vector3(1.2f, 0.22f, 0.24f), ColDarkWood, -35f);
                    b.AddCone(new Vector3(0f, 0.28f, 0f), 0.52f, 1.15f, 6, ColFire);
                    b.AddCone(new Vector3(0.1f, 0.35f, -0.05f), 0.30f, 0.85f, 5, new Color(1f, 0.86f, 0.28f));
                    // Cozy sitting logs around campfire
                    b.AddBox(new Vector3(0f, 0.25f, -2.0f), new Vector3(1.8f, 0.35f, 0.4f), ColWarmWood, 5f);
                    b.AddBox(new Vector3(1.9f, 0.25f, 0.6f), new Vector3(1.6f, 0.35f, 0.4f), ColWarmWood, 72f);
                    break;

                case BuildingType.ThatchHut:
                    // Traditional Vietnamese Nhà Tranh Vách Đất (tamped clay walls, wooden veranda, warm thatch roof)
                    b.AddBox(new Vector3(0f, 0.14f, 0f), new Vector3(4.6f, 0.28f, 3.8f), ColStone * 0.92f);
                    b.AddBox(new Vector3(0f, 1.25f, -0.15f), new Vector3(4.0f, 2.0f, 2.9f), ColMudWall);
                    b.AddBox(new Vector3(0f, 1.05f, 1.32f), new Vector3(0.85f, 1.6f, 0.14f), ColDarkWood); // Wooden doorway
                    // Front porch wooden pillars
                    b.AddCylinder(new Vector3(-1.8f, 0.28f, 1.65f), 0.11f, 0.10f, 1.95f, 6, ColDarkWood);
                    b.AddCylinder(new Vector3(1.8f, 0.28f, 1.65f), 0.11f, 0.10f, 1.95f, 6, ColDarkWood);
                    b.AddCurvedVietnameseRoof(new Vector3(0f, 2.15f, 0.15f), 5.4f, 4.7f, 1.75f, 0.12f, ColThatch, ColBambooDry);
                    break;

                case BuildingType.TileHouse:
                    // Upgraded Nhà Gỗ Mái Ngói (brick veranda, whitewashed lime plaster, dark timber columns, curved terracotta roof!)
                    b.AddBox(new Vector3(0f, 0.20f, 0f), new Vector3(5.6f, 0.40f, 4.4f), new Color(0.66f, 0.36f, 0.26f));
                    b.AddBox(new Vector3(0f, 1.45f, -0.2f), new Vector3(4.8f, 2.2f, 3.2f), ColPlaster);
                    b.AddBox(new Vector3(0f, 1.2f, 1.44f), new Vector3(1.4f, 1.75f, 0.16f), ColDarkWood);
                    b.AddBox(new Vector3(-1.55f, 1.45f, 1.44f), new Vector3(0.7f, 0.75f, 0.14f), ColWarmWood);
                    b.AddBox(new Vector3(1.55f, 1.45f, 1.44f), new Vector3(0.7f, 0.75f, 0.14f), ColWarmWood);
                    for (int px = -2; px <= 2; px += 2)
                        b.AddCylinder(new Vector3(px * 1.15f, 0.4f, 1.9f), 0.12f, 0.11f, 2.1f, 6, ColDarkWood);
                    b.AddCurvedVietnameseRoof(new Vector3(0f, 2.45f, 0.18f), 6.4f, 5.3f, 2.0f, 0.34f, ColTerracotta, ColGoldTrim);
                    break;

                case BuildingType.CommunalHouse:
                    // Iconic ĐÌNH LÀNG (Grand tiered curved terracotta roof, elevated stone courtyard, vermilion-brown ironwood pillars!)
                    b.AddBox(new Vector3(0f, 0.30f, 0f), new Vector3(9.0f, 0.60f, 6.8f), ColStone);
                    b.AddBox(new Vector3(0f, 0.15f, 3.8f), new Vector3(3.2f, 0.30f, 1.2f), ColStone * 1.06f); // Grand front steps
                    // Perimeter ironwood colonnade
                    for (int ix = -3; ix <= 3; ix += 2)
                    {
                        b.AddCylinder(new Vector3(ix * 1.2f, 0.6f, 2.6f), 0.18f, 0.16f, 2.8f, 6, ColDarkWood);
                        b.AddCylinder(new Vector3(ix * 1.2f, 0.6f, -2.6f), 0.18f, 0.16f, 2.8f, 6, ColDarkWood);
                    }
                    b.AddBox(new Vector3(0f, 1.9f, -0.4f), new Vector3(6.8f, 2.6f, 4.0f), new Color(0.62f, 0.24f, 0.16f));
                    b.AddBox(new Vector3(0f, 1.7f, 1.65f), new Vector3(2.4f, 2.2f, 0.18f), ColGoldTrim * 0.85f);
                    // Double-sweeping curved terracotta roof (Mái Đao Cong Đình Làng! Fits within 2*R = 10.8m)
                    b.AddCurvedVietnameseRoof(new Vector3(0f, 3.15f, 0f), 10.0f, 8.0f, 2.4f, 0.68f, ColTerracotta, ColGoldTrim);
                    b.AddCurvedVietnameseRoof(new Vector3(0f, 4.95f, 0f), 6.2f, 4.6f, 1.65f, 0.50f, ColTerracotta * 1.05f, ColGoldTrim);
                    break;

                case BuildingType.VillageWell:
                    // Iconic CÂY ĐA – GIẾNG NƯỚC! Stone circular well + ancient spreading banyan tree with hanging roots!
                    b.AddCylinder(new Vector3(-1.0f, 0f, 0.5f), 1.35f, 1.35f, 0.22f, 10, ColStone * 0.92f);
                    b.AddCylinder(new Vector3(-1.0f, 0.22f, 0.5f), 1.0f, 1.0f, 0.85f, 10, ColStone);
                    b.AddCylinder(new Vector3(-1.0f, 0.92f, 0.5f), 0.72f, 0.72f, 0.08f, 8, new Color(0.18f, 0.52f, 0.58f));
                    // Ancient Banyan Tree (Cây Đa) beside the well
                    b.AddCylinder(new Vector3(1.1f, 0f, -0.6f), 0.65f, 0.42f, 3.0f, 7, ColDarkWood);
                    b.AddCylinder(new Vector3(0.45f, 0f, -0.4f), 0.12f, 0.08f, 2.8f, 5, ColDarkWood * 1.1f, 0.35f, 0f); // Aerial root
                    b.AddCylinder(new Vector3(1.85f, 0f, -0.8f), 0.11f, 0.07f, 2.7f, 5, ColDarkWood * 1.1f, -0.35f, 0.1f);
                    b.AddPolyBlob(new Vector3(1.1f, 3.8f, -0.6f), new Vector3(2.4f, 1.45f, 2.2f), ColLeaf, 3, 7, 3);
                    b.AddPolyBlob(new Vector3(-0.1f, 3.4f, 0.1f), new Vector3(1.6f, 1.1f, 1.5f), ColLeafBright, 3, 6, 7);
                    break;

                case BuildingType.RicePaddy:
                    // Raised earthen bunds (bờ ruộng) enclosing the flooded rice paddy!
                    b.AddBox(new Vector3(0f, 0.16f, -3.6f), new Vector3(7.6f, 0.34f, 0.5f), new Color(0.54f, 0.42f, 0.26f));
                    b.AddBox(new Vector3(0f, 0.16f, 3.6f), new Vector3(7.6f, 0.34f, 0.5f), new Color(0.54f, 0.42f, 0.26f));
                    b.AddBox(new Vector3(-3.6f, 0.16f, 0f), new Vector3(0.5f, 0.34f, 7.6f), new Color(0.54f, 0.42f, 0.26f));
                    b.AddBox(new Vector3(3.6f, 0.16f, 0f), new Vector3(0.5f, 0.34f, 7.6f), new Color(0.54f, 0.42f, 0.26f));
                    b.AddBox(new Vector3(0f, 0.05f, 0f), new Vector3(7.0f, 0.1f, 7.0f), new Color(0.42f, 0.33f, 0.22f));
                    // Small wooden irrigation sluice
                    b.AddBox(new Vector3(0f, 0.35f, 3.6f), new Vector3(0.9f, 0.3f, 0.7f), ColWarmWood);
                    break;

                case BuildingType.TeaHouse:
                    // Quán Trà & Tửu Quán: open wooden pavilion, tea counter, stools, red lanterns & curved roof
                    b.AddBox(new Vector3(0f, 0.18f, 0f), new Vector3(5.6f, 0.36f, 4.6f), ColWarmWood * 0.9f);
                    for (int ix = -1; ix <= 1; ix += 2)
                        for (int iz = -1; iz <= 1; iz += 2)
                            b.AddCylinder(new Vector3(ix * 2.3f, 0.36f, iz * 1.8f), 0.13f, 0.12f, 2.3f, 6, ColDarkWood);
                    b.AddBox(new Vector3(0f, 1.35f, -1.6f), new Vector3(4.6f, 2.0f, 0.35f), ColPlaster);
                    b.AddBox(new Vector3(0f, 0.85f, -0.4f), new Vector3(3.2f, 0.9f, 0.65f), ColDarkWood); // Tea bar
                    b.AddBox(new Vector3(-1.3f, 0.62f, 1.1f), new Vector3(0.9f, 0.52f, 0.9f), ColBambooDry); // Tea table
                    b.AddBox(new Vector3(1.3f, 0.62f, 1.1f), new Vector3(0.9f, 0.52f, 0.9f), ColBambooDry);
                    b.AddCurvedVietnameseRoof(new Vector3(0f, 2.55f, 0f), 6.8f, 5.6f, 1.95f, 0.42f, ColTerracotta, ColLanternRed);
                    break;

                case BuildingType.VillageMarket:
                    // Chợ Phiên: colorful awning stalls & produce baskets around a stone plaza
                    b.AddBox(new Vector3(0f, 0.10f, 0f), new Vector3(7.4f, 0.20f, 6.4f), ColStone * 1.04f);
                    BuildMarketStall(b, new Vector3(-2.1f, 0.2f, -1.5f), new Color(0.84f, 0.32f, 0.22f));
                    BuildMarketStall(b, new Vector3(2.1f, 0.2f, -1.5f), new Color(0.24f, 0.52f, 0.62f));
                    BuildMarketStall(b, new Vector3(0f, 0.2f, 1.9f), new Color(0.84f, 0.64f, 0.22f));
                    break;

                case BuildingType.FishingDock:
                    // Bến Đánh Cá: wooden jetty extending over the water + small thatched shelter + sampan boat (fits within 2*R = 6.4m)
                    b.AddBox(new Vector3(0f, 0.35f, 0.9f), new Vector3(2.4f, 0.22f, 4.6f), ColWarmWood);
                    for (int iz = -1; iz <= 2; iz++)
                    {
                        b.AddCylinder(new Vector3(-1.0f, -0.9f, iz * 1.1f), 0.12f, 0.12f, 1.45f, 5, ColDarkWood);
                        b.AddCylinder(new Vector3(1.0f, -0.9f, iz * 1.1f), 0.12f, 0.12f, 1.45f, 5, ColDarkWood);
                    }
                    b.AddBox(new Vector3(0f, 1.15f, -1.3f), new Vector3(2.6f, 1.6f, 2.0f), ColMudWall);
                    b.AddCurvedVietnameseRoof(new Vector3(0f, 1.95f, -1.3f), 3.4f, 2.8f, 1.2f, 0.15f, ColThatch, ColBambooDry);
                    // Little sampan boat tied alongside
                    b.AddBox(new Vector3(2.0f, 0.18f, 1.7f), new Vector3(0.95f, 0.32f, 2.5f), ColDarkWood, 10f);
                    break;

                case BuildingType.BambooPalisade:
                    // Lũy Tre Làng: dense row of sharpened bamboo stakes + lush green bamboo hedge!
                    b.AddBox(new Vector3(0f, 0.15f, 0f), new Vector3(3.8f, 0.30f, 0.9f), new Color(0.48f, 0.38f, 0.25f));
                    for (int i = -4; i <= 4; i++)
                    {
                        float x = i * 0.40f;
                        b.AddCylinder(new Vector3(x, 0.2f, 0f), 0.12f, 0.08f, 2.1f + (i % 2) * 0.25f, 5, ColBamboo);
                    }
                    b.AddBox(new Vector3(0f, 1.1f, 0f), new Vector3(3.8f, 0.16f, 0.34f), ColBambooDry);
                    b.AddPolyBlob(new Vector3(-1.1f, 2.1f, 0.1f), new Vector3(0.9f, 0.65f, 0.7f), ColLeafBright, 2, 5, 2);
                    b.AddPolyBlob(new Vector3(1.0f, 2.2f, -0.1f), new Vector3(0.95f, 0.65f, 0.7f), ColLeaf, 2, 5, 5);
                    break;

                case BuildingType.WoodenBridge:
                    // Cầu Gỗ Qua Sông: arched rustic Vietnamese wooden footbridge spanning ~9m along local Z!
                    // Deep riverbed timber pilings
                    for (int iz = -3; iz <= 3; iz += 2)
                    {
                        float pz = iz * 1.25f;
                        b.AddCylinder(new Vector3(-1.35f, -2.2f, pz), 0.16f, 0.14f, 2.45f, 6, ColDarkWood);
                        b.AddCylinder(new Vector3(1.35f, -2.2f, pz), 0.16f, 0.14f, 2.45f, 6, ColDarkWood);
                    }
                    // Longitudinal timber stringers
                    b.AddBox(new Vector3(-1.25f, 0.06f, 0f), new Vector3(0.24f, 0.22f, 9.0f), ColDarkWood);
                    b.AddBox(new Vector3(1.25f, 0.06f, 0f), new Vector3(0.24f, 0.22f, 9.0f), ColDarkWood);
                    // Transverse timber deck planks with subtle traditional arch
                    for (int ip = -7; ip <= 7; ip++)
                    {
                        float pz = ip * 0.58f;
                        float arch = Mathf.Cos((ip / 7f) * Mathf.PI * 0.5f) * 0.14f;
                        Color plankCol = (ip % 2 == 0) ? ColWarmWood : ColWarmWood * 0.94f;
                        b.AddBox(new Vector3(0f, 0.16f + arch, pz), new Vector3(3.2f, 0.14f, 0.50f), plankCol);
                    }
                    // Side rail posts & bamboo/timber handrails
                    for (int ip = -4; ip <= 4; ip += 2)
                    {
                        float pz = ip * 1.05f;
                        float arch = Mathf.Cos((ip / 4f) * Mathf.PI * 0.5f) * 0.14f;
                        b.AddCylinder(new Vector3(-1.46f, 0.18f + arch, pz), 0.09f, 0.08f, 0.96f, 5, ColDarkWood);
                        b.AddCylinder(new Vector3(1.46f, 0.18f + arch, pz), 0.09f, 0.08f, 0.96f, 5, ColDarkWood);
                    }
                    b.AddBox(new Vector3(-1.46f, 1.08f, 0f), new Vector3(0.14f, 0.12f, 8.9f), ColBambooDry);
                    b.AddBox(new Vector3(1.46f, 1.08f, 0f), new Vector3(0.14f, 0.12f, 8.9f), ColBambooDry);
                    b.AddBox(new Vector3(-1.46f, 0.65f, 0f), new Vector3(0.10f, 0.09f, 8.8f), ColWarmWood);
                    b.AddBox(new Vector3(1.46f, 0.65f, 0f), new Vector3(0.10f, 0.09f, 8.8f), ColWarmWood);
                    break;

                case BuildingType.VillageGate:
                    // Cổng Làng Cổ: iconic twin masonry piers, open arched walkway underneath, plaque & curved terracotta roof (fits within 2*R = 5.2m)
                    // Left & right stone plinths
                    b.AddBox(new Vector3(-1.65f, 0.25f, 0f), new Vector3(1.10f, 0.50f, 1.50f), ColStone);
                    b.AddBox(new Vector3(1.65f, 0.25f, 0f), new Vector3(1.10f, 0.50f, 1.50f), ColStone);
                    // Main whitewashed masonry piers (leaving 2.38m wide central open walkway!)
                    b.AddBox(new Vector3(-1.65f, 1.75f, 0f), new Vector3(0.92f, 2.65f, 1.25f), ColPlaster);
                    b.AddBox(new Vector3(1.65f, 1.75f, 0f), new Vector3(0.92f, 2.65f, 1.25f), ColPlaster);
                    // Side decorative low wing walls (outer edge +-2.525m <= 2.6m)
                    b.AddBox(new Vector3(-2.25f, 0.90f, 0f), new Vector3(0.55f, 1.45f, 0.68f), ColMudWall);
                    b.AddBox(new Vector3(2.25f, 0.90f, 0f), new Vector3(0.55f, 1.45f, 0.68f), ColMudWall);
                    // Wooden gate frame columns inside the arch
                    b.AddCylinder(new Vector3(-1.18f, 0.2f, 0.40f), 0.10f, 0.09f, 2.85f, 6, ColDarkWood);
                    b.AddCylinder(new Vector3(1.18f, 0.2f, 0.40f), 0.10f, 0.09f, 2.85f, 6, ColDarkWood);
                    b.AddCylinder(new Vector3(-1.18f, 0.2f, -0.40f), 0.10f, 0.09f, 2.85f, 6, ColDarkWood);
                    b.AddCylinder(new Vector3(1.18f, 0.2f, -0.40f), 0.10f, 0.09f, 2.85f, 6, ColDarkWood);
                    // Overhead timber arch lintel & gilded village nameplate plaque (hoành phi)
                    b.AddBox(new Vector3(0f, 3.05f, 0f), new Vector3(4.5f, 0.52f, 1.30f), ColDarkWood);
                    b.AddBox(new Vector3(0f, 3.05f, 0.68f), new Vector3(2.1f, 0.44f, 0.12f), ColGoldTrim);
                    b.AddBox(new Vector3(0f, 3.05f, -0.68f), new Vector3(2.1f, 0.44f, 0.12f), ColGoldTrim);
                    // Grand sweeping curved terracotta roof (Mái Đao Cong, max width 4.9*1.04 = 5.10m <= 5.2m)
                    b.AddCurvedVietnameseRoof(new Vector3(0f, 3.30f, 0f), 4.9f, 2.6f, 1.55f, 0.38f, ColTerracotta, ColGoldTrim);
                    break;

                case BuildingType.Watchtower:
                    // Chòi Canh Làng: tall sturdy 4-pillar bamboo/timber lookout tower with tiled roof & alarm drum
                    b.AddBox(new Vector3(0f, 0.20f, 0f), new Vector3(3.2f, 0.40f, 3.2f), ColStone);
                    for (int ix = -1; ix <= 1; ix += 2)
                        for (int iz = -1; iz <= 1; iz += 2)
                            b.AddCylinder(new Vector3(ix * 1.15f, 0.4f, iz * 1.15f), 0.17f, 0.13f, 4.8f, 6, ColDarkWood);
                    b.AddBox(new Vector3(0f, 3.4f, 0f), new Vector3(3.2f, 0.26f, 3.2f), ColWarmWood);
                    // Parapet railings
                    b.AddBox(new Vector3(0f, 3.95f, 1.5f), new Vector3(3.2f, 0.85f, 0.18f), ColBambooDry);
                    b.AddBox(new Vector3(0f, 3.95f, -1.5f), new Vector3(3.2f, 0.85f, 0.18f), ColBambooDry);
                    b.AddBox(new Vector3(1.5f, 3.95f, 0f), new Vector3(0.18f, 0.85f, 3.2f), ColBambooDry);
                    b.AddBox(new Vector3(-1.5f, 3.95f, 0f), new Vector3(0.18f, 0.85f, 3.2f), ColBambooDry);
                    b.AddCurvedVietnameseRoof(new Vector3(0f, 5.1f, 0f), 4.2f, 4.2f, 1.55f, 0.34f, ColTerracotta, ColGoldTrim);
                    break;

                case BuildingType.Storehouse:
                    // Kho Làng: sturdy raised granary/warehouse with timber frame, thatch/tile roof & stacked crates
                    b.AddBox(new Vector3(0f, 0.25f, 0f), new Vector3(6.2f, 0.50f, 4.6f), ColStone);
                    b.AddBox(new Vector3(0f, 1.65f, 0f), new Vector3(5.6f, 2.3f, 3.8f), ColWarmWood);
                    b.AddBox(new Vector3(0f, 1.4f, 1.95f), new Vector3(1.6f, 1.8f, 0.18f), ColDarkWood);
                    b.AddCurvedVietnameseRoof(new Vector3(0f, 2.75f, 0f), 6.8f, 5.0f, 1.85f, 0.24f, ColThatch * 0.95f, ColDarkWood);
                    b.AddBox(new Vector3(-2.3f, 0.85f, 2.2f), new Vector3(0.9f, 0.7f, 0.9f), ColBambooDry);
                    b.AddBox(new Vector3(2.2f, 0.80f, 2.2f), new Vector3(1.1f, 0.6f, 0.8f), ColDarkWood);
                    break;

                case BuildingType.BuffaloBarn:
                    // Chuồng Trâu Cày: traditional Vietnamese thatched buffalo shelter, timber posts, hay bale stack & bamboo corral
                    b.AddBox(new Vector3(0f, 0.10f, 0.3f), new Vector3(6.2f, 0.20f, 6.2f), new Color(0.54f, 0.44f, 0.28f));
                    b.AddBox(new Vector3(0f, 1.15f, -2.4f), new Vector3(5.0f, 2.1f, 0.32f), ColMudWall);
                    b.AddBox(new Vector3(-2.4f, 1.15f, -1.1f), new Vector3(0.32f, 2.1f, 2.6f), ColMudWall);
                    b.AddBox(new Vector3(2.4f, 1.15f, -1.1f), new Vector3(0.32f, 2.1f, 2.6f), ColMudWall);
                    for (int ix = -2; ix <= 2; ix += 2)
                        b.AddCylinder(new Vector3(ix * 1.15f, 0.15f, 0.2f), 0.13f, 0.11f, 2.15f, 6, ColDarkWood);
                    b.AddCurvedVietnameseRoof(new Vector3(0f, 2.25f, -1.1f), 6.2f, 3.8f, 1.75f, 0.14f, ColThatch, ColBambooDry);
                    // Golden hay trough & stacked straw bundles
                    b.AddBox(new Vector3(-1.3f, 0.48f, -0.5f), new Vector3(1.5f, 0.55f, 0.75f), ColWarmWood);
                    b.AddPolyBlob(new Vector3(1.5f, 0.65f, -0.9f), new Vector3(0.95f, 0.65f, 0.85f), ColThatch * 1.08f, 2, 6, 4);
                    // Bamboo paddock fence rails extending forward
                    for (int iz = 0; iz <= 2; iz++)
                    {
                        float fz = 0.5f + iz * 1.25f;
                        b.AddCylinder(new Vector3(-2.8f, 0.12f, fz), 0.09f, 0.08f, 1.15f, 5, ColBambooDry);
                        b.AddCylinder(new Vector3(2.8f, 0.12f, fz), 0.09f, 0.08f, 1.15f, 5, ColBambooDry);
                    }
                    b.AddBox(new Vector3(-2.8f, 0.82f, 1.75f), new Vector3(0.12f, 0.12f, 2.6f), ColBamboo);
                    b.AddBox(new Vector3(2.8f, 0.82f, 1.75f), new Vector3(0.12f, 0.12f, 2.6f), ColBamboo);
                    break;

                case BuildingType.RiverTradeDock:
                    // Bến Thương Thuyền: timber wharf pier on pilings, tiled customs/trade pavilion, cargo crates & mooring bollards (fits within 2*R = 7.2m)
                    b.AddBox(new Vector3(0f, 0.36f, 1.0f), new Vector3(3.6f, 0.24f, 5.0f), ColWarmWood);
                    for (int iz = -1; iz <= 2; iz++)
                    {
                        b.AddCylinder(new Vector3(-1.55f, -1.2f, iz * 1.15f + 0.45f), 0.15f, 0.14f, 1.75f, 6, ColDarkWood);
                        b.AddCylinder(new Vector3(1.55f, -1.2f, iz * 1.15f + 0.45f), 0.15f, 0.14f, 1.75f, 6, ColDarkWood);
                    }
                    // Mooring bollards at river end
                    b.AddCylinder(new Vector3(-1.55f, 0.48f, 3.25f), 0.18f, 0.16f, 0.65f, 6, ColDarkWood);
                    b.AddCylinder(new Vector3(1.55f, 0.48f, 3.25f), 0.18f, 0.16f, 0.65f, 6, ColDarkWood);
                    // Shore-side riverside trading pavilion with terracotta curved roof
                    b.AddBox(new Vector3(0f, 0.20f, -1.4f), new Vector3(4.5f, 0.40f, 2.8f), ColStone);
                    b.AddBox(new Vector3(0f, 1.35f, -1.65f), new Vector3(3.8f, 2.0f, 2.1f), ColPlaster);
                    b.AddBox(new Vector3(0f, 1.15f, -0.58f), new Vector3(1.3f, 1.65f, 0.16f), ColDarkWood);
                    b.AddCurvedVietnameseRoof(new Vector3(0f, 2.35f, -1.4f), 5.2f, 3.4f, 1.70f, 0.34f, ColTerracotta, ColGoldTrim);
                    // Trade crates & silk/spice bales on pier
                    b.AddBox(new Vector3(-1.0f, 0.80f, 1.1f), new Vector3(0.85f, 0.72f, 0.85f), ColBambooDry, 12f);
                    b.AddBox(new Vector3(0.95f, 0.78f, 1.85f), new Vector3(0.95f, 0.68f, 0.78f), ColLanternRed * 0.9f, -8f);
                    break;

                default:
                    // Versatile charming Vietnamese workshop (Woodcutter, Forager, FirewoodYard, Sawmill, Quarry, Mill, Kitchen, Blacksmith, Tailor)
                    BuildWorkshopVariant(b, type);
                    break;
            }
            return b.Build($"Building_{type}");
        }

        private void BuildMarketStall(ProceduralMeshBuilder b, Vector3 pos, Color awningColor)
        {
            for (int ix = -1; ix <= 1; ix += 2)
                for (int iz = -1; iz <= 1; iz += 2)
                    b.AddCylinder(pos + new Vector3(ix * 1.15f, 0f, iz * 0.75f), 0.08f, 0.07f, 2.1f, 5, ColBambooDry);
            b.AddBox(pos + new Vector3(0f, 0.55f, 0f), new Vector3(2.4f, 0.7f, 1.3f), ColWarmWood);
            b.AddBox(pos + new Vector3(0f, 2.15f, 0f), new Vector3(2.8f, 0.22f, 1.9f), awningColor, 0f, 10f);
            // Rice/fruit baskets
            b.AddCylinder(pos + new Vector3(-0.6f, 0.9f, 0.1f), 0.28f, 0.34f, 0.35f, 6, ColGoldTrim);
            b.AddCylinder(pos + new Vector3(0.5f, 0.9f, -0.1f), 0.28f, 0.34f, 0.35f, 6, ColLanternRed);
        }

        private void BuildWorkshopVariant(ProceduralMeshBuilder b, BuildingType type)
        {
            bool hasTileRoof = type == BuildingType.VillageKitchen || type == BuildingType.Blacksmith || type == BuildingType.TailorWorkshop || type == BuildingType.RiceMill;
            Color roofCol = hasTileRoof ? ColTerracotta : ColThatch;
            Color wallCol = hasTileRoof ? ColPlaster : ColMudWall;
            float footprintR = BuildingCatalog.Get(type).FootprintRadius;
            float roofW = Mathf.Min(5.9f, footprintR * 1.80f);
            float roofD = Mathf.Min(4.7f, footprintR * 1.48f);

            b.AddBox(new Vector3(0f, 0.16f, 0f), new Vector3(Mathf.Min(5.0f, footprintR * 1.58f), 0.32f, Mathf.Min(4.0f, footprintR * 1.28f)), ColStone * 0.94f);
            b.AddBox(new Vector3(-0.5f, 1.3f, -0.3f), new Vector3(3.2f, 2.0f, 2.7f), wallCol);
            // Open side work shed
            b.AddCylinder(new Vector3(1.95f, 0.32f, 1.35f), 0.12f, 0.11f, 2.0f, 5, ColDarkWood);
            b.AddCylinder(new Vector3(1.95f, 0.32f, -1.35f), 0.12f, 0.11f, 2.0f, 5, ColDarkWood);
            b.AddCurvedVietnameseRoof(new Vector3(0.1f, 2.25f, 0f), roofW, roofD, 1.65f, hasTileRoof ? 0.30f : 0.12f, roofCol, ColDarkWood);

            // Signature craft props so every workshop is immediately recognizable from afar!
            if (type == BuildingType.WoodcutterCamp || type == BuildingType.Sawmill || type == BuildingType.FirewoodYard)
            {
                b.AddBox(new Vector3(1.7f, 0.55f, 0.3f), new Vector3(1.3f, 0.45f, 1.5f), ColWarmWood, 6f);
                b.AddCylinder(new Vector3(1.7f, 0.32f, -1.0f), 0.36f, 0.33f, 0.65f, 7, ColDarkWood); // Chopping stump
            }
            else if (type == BuildingType.ForagerHut)
            {
                // Woven berry & herb harvest baskets
                b.AddCylinder(new Vector3(1.65f, 0.32f, 0.45f), 0.36f, 0.42f, 0.42f, 7, ColBambooDry);
                b.AddPolyBlob(new Vector3(1.65f, 0.78f, 0.45f), new Vector3(0.32f, 0.18f, 0.32f), ColLanternRed, 2, 5, 3);
                b.AddCylinder(new Vector3(1.75f, 0.32f, -0.55f), 0.32f, 0.38f, 0.38f, 7, ColBambooDry);
                b.AddPolyBlob(new Vector3(1.75f, 0.74f, -0.55f), new Vector3(0.28f, 0.16f, 0.28f), ColLeafBright, 2, 5, 5);
            }
            else if (type == BuildingType.StoneQuarry)
            {
                b.AddPolyBlob(new Vector3(1.8f, 0.7f, 0.2f), new Vector3(1.1f, 0.75f, 1.0f), ColStone, 2, 6, 4);
                b.AddPolyBlob(new Vector3(2.2f, 0.5f, -0.9f), new Vector3(0.7f, 0.5f, 0.6f), ColIron, 2, 5, 9);
            }
            else if (type == BuildingType.Blacksmith || type == BuildingType.VillageKitchen)
            {
                // Brick chimney & hearth glow!
                b.AddBox(new Vector3(-1.8f, 2.3f, -1.1f), new Vector3(0.85f, 4.2f, 0.85f), ColStone * 0.85f);
                b.AddBox(new Vector3(1.7f, 0.7f, 0.2f), new Vector3(0.95f, 0.75f, 0.95f), ColFire * 0.9f);
            }
            else if (type == BuildingType.RiceMill)
            {
                // Traditional stone mortar/grinding mill cylinder
                b.AddCylinder(new Vector3(1.8f, 0.32f, 0.3f), 0.75f, 0.75f, 0.8f, 8, ColStone);
                b.AddBox(new Vector3(1.8f, 1.0f, 0.3f), new Vector3(2.1f, 0.16f, 0.18f), ColDarkWood);
            }
            else if (type == BuildingType.TailorWorkshop)
            {
                // Drying cloth banners on bamboo rack
                b.AddBox(new Vector3(1.9f, 1.25f, 0.1f), new Vector3(0.14f, 1.5f, 1.8f), new Color(0.28f, 0.48f, 0.72f));
                b.AddBox(new Vector3(2.3f, 1.20f, 0.1f), new Vector3(0.14f, 1.4f, 1.6f), ColLanternRed);
            }
        }

        private Mesh BuildPaddyWaterMesh()
        {
            var b = new ProceduralMeshBuilder();
            b.AddQuad(
                new Vector3(-3.35f, 0.21f, -3.35f),
                new Vector3(-3.35f, 0.21f, 3.35f),
                new Vector3(3.35f, 0.21f, 3.35f),
                new Vector3(3.35f, 0.21f, -3.35f),
                Color.white);
            return b.Build("PaddyWater");
        }

        private Mesh BuildRiceStalksMesh()
        {
            var b = new ProceduralMeshBuilder();
            // Neat rows of stylized Vietnamese rice clusters across the paddy
            for (int iz = -3; iz <= 3; iz++)
            {
                for (int ix = -3; ix <= 3; ix++)
                {
                    float x = ix * 0.92f;
                    float z = iz * 0.92f;
                    b.AddCone(new Vector3(x, 0f, z), 0.26f, 0.85f, 4, Color.white);
                }
            }
            return b.Build("RiceStalks");
        }

        private Mesh BuildLanternMesh()
        {
            var b = new ProceduralMeshBuilder();
            b.AddPolyBlob(Vector3.zero, new Vector3(0.22f, 0.30f, 0.22f), new Color(1.0f, 0.72f, 0.28f), 2, 6, 1);
            return b.Build("PaperLantern");
        }

        private Mesh BuildRingMesh(float radius)
        {
            var b = new ProceduralMeshBuilder();
            int segs = 28;
            float inner = radius - 0.16f;
            float step = Mathf.PI * 2f / segs;
            Color col = new Color(1f, 0.86f, 0.35f);
            for (int i = 0; i < segs; i++)
            {
                float a0 = i * step;
                float a1 = (i + 1) * step;
                Vector3 i0 = new Vector3(Mathf.Cos(a0) * inner, 0f, Mathf.Sin(a0) * inner);
                Vector3 i1 = new Vector3(Mathf.Cos(a1) * inner, 0f, Mathf.Sin(a1) * inner);
                Vector3 o0 = new Vector3(Mathf.Cos(a0) * radius, 0f, Mathf.Sin(a0) * radius);
                Vector3 o1 = new Vector3(Mathf.Cos(a1) * radius, 0f, Mathf.Sin(a1) * radius);
                b.AddQuad(i0, o0, o1, i1, col);
            }
            return b.Build("SelectionRing");
        }

        // ==================== VILLAGER & NATURAL RESOURCE MESHES ====================

        private Mesh BuildVietnameseVillagerMesh(bool isFemale, int paletteIdx)
        {
            var b = new ProceduralMeshBuilder();
            Color[] tunics =
            {
                new Color(0.46f, 0.30f, 0.18f), // Áo nâu đồng quê
                new Color(0.22f, 0.36f, 0.50f), // Áo chàm
                new Color(0.58f, 0.36f, 0.22f), // Áo đất ấm
                new Color(0.32f, 0.48f, 0.36f)  // Áo xanh cốm
            };
            Color tunic = isFemale && paletteIdx == 2 ? new Color(0.72f, 0.34f, 0.28f) : tunics[paletteIdx];
            Color trousers = new Color(0.18f, 0.16f, 0.15f);

            // Legs
            b.AddBox(new Vector3(-0.12f, 0.32f, 0f), new Vector3(0.16f, 0.64f, 0.18f), trousers);
            b.AddBox(new Vector3(0.12f, 0.32f, 0f), new Vector3(0.16f, 0.64f, 0.18f), trousers);
            // Traditional tunic (Áo bà ba / Áo giao lĩnh)
            b.AddCylinder(new Vector3(0f, 0.58f, 0f), isFemale ? 0.30f : 0.26f, 0.21f, 0.72f, 6, tunic);
            // Arms
            b.AddBox(new Vector3(-0.27f, 0.96f, 0f), new Vector3(0.13f, 0.50f, 0.14f), tunic * 0.92f);
            b.AddBox(new Vector3(0.27f, 0.96f, 0f), new Vector3(0.13f, 0.50f, 0.14f), tunic * 0.92f);
            // Head
            b.AddPolyBlob(new Vector3(0f, 1.48f, 0f), new Vector3(0.20f, 0.21f, 0.20f), ColSkin, 2, 6, 1);
            // Iconic Vietnamese Conical Hat (Nón Lá)!
            b.AddCone(new Vector3(0f, 1.58f, 0f), 0.46f, 0.34f, 8, ColNonLa);
            return b.Build("VietnameseVillager");
        }

        private Mesh BuildCarryBundleMesh()
        {
            var b = new ProceduralMeshBuilder();
            b.AddBox(Vector3.zero, new Vector3(0.32f, 0.28f, 0.65f), Color.white);
            return b.Build("CarryBundle");
        }

        private Mesh BuildMilitiaSpearMesh()
        {
            var b = new ProceduralMeshBuilder();
            b.AddCylinder(new Vector3(0f, -0.3f, 0f), 0.04f, 0.035f, 2.0f, 5, ColBambooDry);
            b.AddCone(new Vector3(0f, 1.7f, 0f), 0.09f, 0.32f, 4, ColIron * 1.4f);
            return b.Build("MilitiaSpear");
        }

        private Mesh BuildResourceNodeMesh(WorldNodeType type, int variant)
        {
            var b = new ProceduralMeshBuilder();
            switch (type)
            {
                case WorldNodeType.TimberTree:
                    b.AddCylinder(Vector3.zero, 0.30f, 0.18f, 2.6f, 6, ColDarkWood);
                    b.AddPolyBlob(new Vector3(0f, 3.3f, 0f), new Vector3(1.65f, 1.35f, 1.65f), ColLeaf, 3, 6, variant + 2);
                    b.AddPolyBlob(new Vector3(0.55f, 2.9f, 0.4f), new Vector3(1.05f, 0.9f, 1.05f), ColLeafBright, 2, 6, variant + 7);
                    break;

                case WorldNodeType.BambooGrove:
                    // Cluster of 5 graceful leaning Vietnamese bamboo stalks with leafy crowns!
                    for (int i = 0; i < 5; i++)
                    {
                        float a = i * Mathf.PI * 2f / 5f + variant;
                        float r = i == 0 ? 0f : 0.42f;
                        float h = 3.6f + (i % 3) * 0.9f;
                        float lx = Mathf.Cos(a) * 0.45f;
                        float lz = Mathf.Sin(a) * 0.45f;
                        b.AddCylinder(new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r), 0.10f, 0.06f, h, 5, ColBamboo, lx, lz);
                        b.AddPolyBlob(new Vector3(Mathf.Cos(a) * r + lx, h, Mathf.Sin(a) * r + lz), new Vector3(0.75f, 0.45f, 0.75f), ColLeafBright, 2, 5, i + variant + 1);
                    }
                    break;

                case WorldNodeType.BerryBush:
                    b.AddPolyBlob(new Vector3(0f, 0.55f, 0f), new Vector3(0.95f, 0.65f, 0.95f), ColLeaf, 2, 6, variant + 3);
                    for (int i = 0; i < 5; i++)
                    {
                        float a = i * 1.25f;
                        b.AddPolyBlob(new Vector3(Mathf.Cos(a) * 0.65f, 0.72f + (i % 2) * 0.18f, Mathf.Sin(a) * 0.65f), new Vector3(0.14f, 0.14f, 0.14f), ColLanternRed, 2, 4, i);
                    }
                    break;

                case WorldNodeType.StoneBoulder:
                    b.AddPolyBlob(new Vector3(0f, 0.55f, 0f), new Vector3(1.35f, 0.85f, 1.15f), ColStone, 2, 6, variant + 11);
                    b.AddPolyBlob(new Vector3(0.85f, 0.35f, 0.45f), new Vector3(0.75f, 0.50f, 0.70f), ColStone * 0.9f, 2, 5, variant + 14);
                    break;

                case WorldNodeType.IronVein:
                    b.AddPolyBlob(new Vector3(0f, 0.6f, 0f), new Vector3(1.25f, 0.85f, 1.1f), ColStone * 0.82f, 2, 6, variant + 21);
                    b.AddBox(new Vector3(0.35f, 0.9f, 0.25f), new Vector3(0.55f, 0.55f, 0.55f), ColIron, 32f, 18f);
                    b.AddBox(new Vector3(-0.45f, 0.75f, -0.2f), new Vector3(0.45f, 0.45f, 0.45f), new Color(0.55f, 0.42f, 0.32f), -20f, 24f);
                    break;
            }
            return b.Build($"Node_{type}");
        }

        private Mesh BuildThreatMesh(ThreatType type)
        {
            var b = new ProceduralMeshBuilder();
            if (type == ThreatType.ForestWolf)
            {
                Color fur = new Color(0.35f, 0.33f, 0.32f);
                b.AddBox(new Vector3(0f, 0.58f, 0f), new Vector3(0.45f, 0.42f, 1.15f), fur);
                b.AddBox(new Vector3(0f, 0.74f, 0.68f), new Vector3(0.34f, 0.32f, 0.42f), fur * 1.1f);
                b.AddBox(new Vector3(-0.15f, 0.24f, 0.38f), new Vector3(0.12f, 0.48f, 0.12f), fur * 0.8f);
                b.AddBox(new Vector3(0.15f, 0.24f, 0.38f), new Vector3(0.12f, 0.48f, 0.12f), fur * 0.8f);
                b.AddBox(new Vector3(-0.15f, 0.24f, -0.38f), new Vector3(0.12f, 0.48f, 0.12f), fur * 0.8f);
                b.AddBox(new Vector3(0.15f, 0.24f, -0.38f), new Vector3(0.12f, 0.48f, 0.12f), fur * 0.8f);
            }
            else
            {
                Color cloak = new Color(0.38f, 0.14f, 0.14f);
                b.AddCylinder(new Vector3(0f, 0.5f, 0f), 0.28f, 0.22f, 0.85f, 6, cloak);
                b.AddPolyBlob(new Vector3(0f, 1.5f, 0f), new Vector3(0.20f, 0.20f, 0.20f), ColSkin, 2, 5, 1);
                b.AddCone(new Vector3(0f, 1.62f, 0f), 0.42f, 0.28f, 7, new Color(0.22f, 0.20f, 0.18f));
            }
            return b.Build($"Threat_{type}");
        }

        private Mesh BuildArrowMesh()
        {
            var b = new ProceduralMeshBuilder();
            b.AddBox(Vector3.zero, new Vector3(0.06f, 0.06f, 0.9f), ColBambooDry);
            b.AddBox(new Vector3(0f, 0f, 0.45f), new Vector3(0.12f, 0.12f, 0.2f), ColIron);
            return b.Build("Arrow");
        }

        private Mesh BuildVietnameseBuffaloMesh()
        {
            var b = new ProceduralMeshBuilder();
            Color hide = new Color(0.24f, 0.25f, 0.28f);
            Color hideDark = new Color(0.18f, 0.19f, 0.22f);
            Color hornCol = new Color(0.82f, 0.78f, 0.68f);

            // Sturdy Vietnamese water buffalo torso & shoulder hump
            b.AddBox(new Vector3(0f, 0.96f, 0f), new Vector3(0.92f, 0.84f, 1.85f), hide);
            b.AddBox(new Vector3(0f, 1.24f, 0.45f), new Vector3(0.76f, 0.42f, 0.72f), hide * 0.96f);
            // Neck & head
            b.AddBox(new Vector3(0f, 1.08f, 1.12f), new Vector3(0.54f, 0.50f, 0.68f), hide);
            b.AddBox(new Vector3(0f, 0.96f, 1.48f), new Vector3(0.38f, 0.30f, 0.34f), hideDark);
            // Iconic sweeping crescent horns (Sừng trâu cong)
            b.AddBox(new Vector3(-0.46f, 1.38f, 1.04f), new Vector3(0.62f, 0.12f, 0.14f), hornCol, 24f, -12f);
            b.AddBox(new Vector3(0.46f, 1.38f, 1.04f), new Vector3(0.62f, 0.12f, 0.14f), hornCol, -24f, -12f);
            b.AddBox(new Vector3(-0.74f, 1.54f, 0.86f), new Vector3(0.14f, 0.34f, 0.12f), hornCol, 15f, -20f);
            b.AddBox(new Vector3(0.74f, 1.54f, 0.86f), new Vector3(0.14f, 0.34f, 0.12f), hornCol, -15f, -20f);
            // Four strong legs + tail
            b.AddBox(new Vector3(-0.34f, 0.32f, 0.62f), new Vector3(0.20f, 0.66f, 0.22f), hideDark);
            b.AddBox(new Vector3(0.34f, 0.32f, 0.62f), new Vector3(0.20f, 0.66f, 0.22f), hideDark);
            b.AddBox(new Vector3(-0.34f, 0.32f, -0.64f), new Vector3(0.20f, 0.66f, 0.22f), hideDark);
            b.AddBox(new Vector3(0.34f, 0.32f, -0.64f), new Vector3(0.20f, 0.66f, 0.22f), hideDark);
            b.AddBox(new Vector3(0f, 0.72f, -1.02f), new Vector3(0.10f, 0.56f, 0.10f), hideDark, 0f, 16f);

            return b.Build("VietnameseBuffalo");
        }

        private Mesh BuildOxCartCargoMesh()
        {
            var b = new ProceduralMeshBuilder();
            // Wooden ox-cart tray, drawbars, two spoked wheels & timber/stone cargo load
            b.AddBox(new Vector3(0f, 0.56f, 0f), new Vector3(1.30f, 0.18f, 1.50f), ColWarmWood);
            b.AddBox(new Vector3(-0.62f, 0.85f, 0f), new Vector3(0.10f, 0.50f, 1.50f), ColDarkWood);
            b.AddBox(new Vector3(0.62f, 0.85f, 0f), new Vector3(0.10f, 0.50f, 1.50f), ColDarkWood);
            b.AddBox(new Vector3(-0.42f, 0.62f, 1.05f), new Vector3(0.10f, 0.10f, 1.10f), ColDarkWood);
            b.AddBox(new Vector3(0.42f, 0.62f, 1.05f), new Vector3(0.10f, 0.10f, 1.10f), ColDarkWood);
            // Wheels
            b.AddBox(new Vector3(-0.74f, 0.42f, -0.05f), new Vector3(0.12f, 0.84f, 0.84f), ColDarkWood);
            b.AddBox(new Vector3(0.74f, 0.42f, -0.05f), new Vector3(0.12f, 0.84f, 0.84f), ColDarkWood);
            // Stacked heavy cargo bundle
            b.AddBox(new Vector3(0f, 0.92f, -0.08f), new Vector3(1.05f, 0.56f, 1.20f), ColBambooDry);
            return b.Build("BuffaloOxCart");
        }

        private Mesh BuildTradeBoatMesh()
        {
            var b = new ProceduralMeshBuilder();
            // Traditional Vietnamese river merchant sampan/junk (Thương Thuyền)
            b.AddBox(new Vector3(0f, 0.30f, 0f), new Vector3(2.15f, 0.68f, 5.2f), ColDarkWood);
            b.AddBox(new Vector3(0f, 0.42f, 3.0f), new Vector3(1.35f, 0.62f, 1.35f), ColWarmWood, 45f);
            b.AddBox(new Vector3(0f, 0.42f, -2.9f), new Vector3(1.40f, 0.58f, 1.20f), ColWarmWood, 45f);
            // Deck planks
            b.AddBox(new Vector3(0f, 0.66f, 0f), new Vector3(1.90f, 0.10f, 4.9f), ColWarmWood);
            // Woven bamboo arched canopy (Mui thuyền)
            b.AddBox(new Vector3(0f, 1.20f, -1.05f), new Vector3(1.75f, 1.05f, 2.25f), ColThatch);
            b.AddBox(new Vector3(0f, 1.76f, -1.05f), new Vector3(1.45f, 0.24f, 2.35f), ColBambooDry);
            // Mast & traditional lug sail (Buồm cánh dơi)
            b.AddCylinder(new Vector3(0f, 0.65f, 0.95f), 0.11f, 0.08f, 4.4f, 6, ColDarkWood);
            b.AddBox(new Vector3(0f, 3.15f, 1.10f), new Vector3(2.9f, 2.85f, 0.12f), new Color(0.88f, 0.66f, 0.36f), 6f);
            b.AddBox(new Vector3(0f, 3.95f, 1.12f), new Vector3(3.05f, 0.10f, 0.14f), ColDarkWood, 6f);
            b.AddBox(new Vector3(0f, 2.35f, 1.12f), new Vector3(3.05f, 0.10f, 0.14f), ColDarkWood, 6f);
            // Merchant goods crates on foredeck
            b.AddBox(new Vector3(-0.48f, 0.98f, 1.85f), new Vector3(0.68f, 0.56f, 0.68f), ColLanternRed);
            b.AddBox(new Vector3(0.45f, 0.96f, 1.75f), new Vector3(0.66f, 0.52f, 0.72f), ColGoldTrim);
            return b.Build("VietnameseTradeBoat");
        }

        private Mesh BuildRiverLanternLotusMesh()
        {
            var b = new ProceduralMeshBuilder();
            Color lotusPink = new Color(0.95f, 0.56f, 0.68f);
            Color lotusLeaf = new Color(0.24f, 0.52f, 0.24f);
            b.AddCylinder(new Vector3(0f, 0f, 0f), 0.34f, 0.36f, 0.05f, 8, lotusLeaf);
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI * 2f / 6f;
                float px = Mathf.Cos(a) * 0.22f;
                float pz = Mathf.Sin(a) * 0.22f;
                b.AddBox(new Vector3(px, 0.14f, pz), new Vector3(0.18f, 0.20f, 0.08f), lotusPink, -a * Mathf.Rad2Deg + 90f, 22f);
            }
            return b.Build("RiverLanternLotus");
        }

        private Mesh BuildRiverLanternOrbMesh()
        {
            var b = new ProceduralMeshBuilder();
            b.AddPolyBlob(Vector3.zero, new Vector3(0.16f, 0.22f, 0.16f), new Color(1.0f, 0.84f, 0.34f), 2, 6, 3);
            return b.Build("RiverLanternOrb");
        }
    }
}
