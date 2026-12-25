using System.Collections.Generic;
using UnityEngine;
using WhereKingdomsGrow.Core.Localization;
using WhereKingdomsGrow.Core.Model;

namespace WhereKingdomsGrow.Runtime.Visuals
{
    /// <summary>
    /// Ultra-fast Primitive Greybox 3D Factory for Phase 0-3 rapid development & QA testing.
    /// Uses basic Unity primitives (Cube, Cylinder, Capsule, Sphere) color-coded by category
    /// with 3 clear construction height stages and floating 3D debug labels.
    /// Replaced seamlessly by Blender .fbx models in Phase 4 via VisualRegistrySO.
    /// </summary>
    public sealed class GreyboxModelFactory : IVillageModelFactory
    {
        private readonly Shader _baseShader;
        private readonly Shader _unlitShader;
        private readonly Dictionary<Color32, Material> _matCache = new Dictionary<Color32, Material>();
        private readonly Material _ringMat;
        private readonly Material _lanternGlowMat;

        public GreyboxModelFactory()
        {
            _baseShader = Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("WhereKingdomsGrow/URP/StylizedVertexLit")
                ?? Shader.Find("Standard");
            _unlitShader = Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("WhereKingdomsGrow/URP/StylizedVertexLit")
                ?? _baseShader;

            _ringMat = CreateMaterial(new Color(0.98f, 0.85f, 0.25f));
            _lanternGlowMat = new Material(_unlitShader);
            if (_lanternGlowMat.HasProperty("_BaseColor")) _lanternGlowMat.SetColor("_BaseColor", new Color(1.0f, 0.82f, 0.30f));
            if (_lanternGlowMat.HasProperty("_Color")) _lanternGlowMat.SetColor("_Color", new Color(1.0f, 0.82f, 0.30f));
            if (_lanternGlowMat.HasProperty("_EmissionColor")) _lanternGlowMat.SetColor("_EmissionColor", new Color(1.5f, 0.85f, 0.24f));
        }

        public BuildingVisualHandle CreateBuildingVisual(BuildingInstance b, Transform parent)
        {
            var root = new GameObject($"Greybox_Building_{b.Id}_{b.Type}");
            root.transform.SetParent(parent, false);
            var handle = root.AddComponent<BuildingVisualHandle>();
            handle.BuildingId = b.Id;

            RebuildBuildingStage(handle, b);

            var col = root.AddComponent<SphereCollider>();
            col.radius = Mathf.Max(1.6f, b.Definition.FootprintRadius * 0.85f);
            col.center = new Vector3(0f, 1.2f, 0f);

            // Simple flat selection disc
            var ring = CreatePrimitiveNoCollider(PrimitiveType.Cylinder, "SelectionRing", root.transform);
            float d = (b.Definition.FootprintRadius + 0.45f) * 2f;
            ring.transform.localScale = new Vector3(d, 0.04f, d);
            ring.transform.localPosition = new Vector3(0f, 0.06f, 0f);
            ring.GetComponent<Renderer>().sharedMaterial = _ringMat;
            ring.SetActive(false);
            handle.SelectionRing = ring;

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

            var modelRoot = new GameObject($"Greybox_Stage{stage}");
            modelRoot.transform.SetParent(handle.transform, false);
            handle.ModelRoot = modelRoot;

            float radius = b.Definition.FootprintRadius;
            float width = Mathf.Max(1.8f, radius * 1.45f);
            float depth = Mathf.Max(1.8f, radius * 1.25f);
            float fullHeight = GetGreyboxHeight(b.Type);
            float stageScaleY = stage == 0 ? 0.22f : (stage == 1 ? 0.58f : 1.0f);
            float curHeight = Mathf.Max(0.28f, fullHeight * stageScaleY);

            Color bodyCol = stage < 2 ? Color.Lerp(GetBuildingColor(b.Type), Color.gray, 0.52f) : GetBuildingColor(b.Type);
            Material bodyMat = GetCachedMaterial(bodyCol);

            if (b.Type == BuildingType.RicePaddy)
            {
                // Flat muddy border pad + separate CropLayer cube that scales & turns golden across seasons
                var pad = CreatePrimitiveNoCollider(PrimitiveType.Cube, "PaddyBase", modelRoot.transform);
                pad.transform.localScale = new Vector3(7.2f, 0.18f, 7.2f);
                pad.transform.localPosition = new Vector3(0f, 0.09f, 0f);
                pad.GetComponent<Renderer>().sharedMaterial = GetCachedMaterial(new Color(0.45f, 0.36f, 0.24f));

                if (stage >= 2)
                {
                    // Parent CropLayer at (0, 0.18, 0) with scale (1,1,1) so GameBootstrap's Y-scale animation
                    // preserves the 6.4m x 6.4m XZ footprint and grows cleanly upward from the paddy surface.
                    var cropLayer = new GameObject("RiceCropLayer");
                    cropLayer.transform.SetParent(modelRoot.transform, false);
                    cropLayer.transform.localPosition = new Vector3(0f, 0.18f, 0f);

                    var crop = CreatePrimitiveNoCollider(PrimitiveType.Cube, "RiceCropGreybox", cropLayer.transform);
                    crop.transform.localScale = new Vector3(6.4f, 0.7f, 6.4f);
                    crop.transform.localPosition = new Vector3(0f, 0.35f, 0f);
                    var mr = crop.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = CreateMaterial(new Color(0.32f, 0.72f, 0.24f));
                    handle.CropLayer = cropLayer.transform;
                    handle.CropRenderer = mr;
                }
            }
            else if (b.Type == BuildingType.Campfire || b.Type == BuildingType.VillageWell)
            {
                var cyl = CreatePrimitiveNoCollider(PrimitiveType.Cylinder, "CoreCylinder", modelRoot.transform);
                cyl.transform.localScale = new Vector3(radius * 1.2f, curHeight * 0.5f, radius * 1.2f);
                cyl.transform.localPosition = new Vector3(0f, curHeight * 0.5f, 0f);
                cyl.GetComponent<Renderer>().sharedMaterial = bodyMat;
            }
            else if (b.Type == BuildingType.BambooPalisade)
            {
                var wall = CreatePrimitiveNoCollider(PrimitiveType.Cube, "PalisadeWall", modelRoot.transform);
                wall.transform.localScale = new Vector3(3.6f, curHeight, 0.75f);
                wall.transform.localPosition = new Vector3(0f, curHeight * 0.5f, 0f);
                wall.GetComponent<Renderer>().sharedMaterial = bodyMat;
            }
            else if (b.Type == BuildingType.WoodenBridge)
            {
                // Deck spanning ~9m along local Z axis + support pilings + side rails
                float deckLen = stage == 0 ? 5.2f : (stage == 1 ? 7.6f : 9.0f);
                var deck = CreatePrimitiveNoCollider(PrimitiveType.Cube, "BridgeDeck", modelRoot.transform);
                deck.transform.localScale = new Vector3(3.2f, 0.24f, deckLen);
                deck.transform.localPosition = new Vector3(0f, 0.14f, 0f);
                deck.GetComponent<Renderer>().sharedMaterial = bodyMat;

                Material postMat = GetCachedMaterial(new Color(0.36f, 0.24f, 0.14f));
                float[] pileZs = { -deckLen * 0.40f, 0f, deckLen * 0.40f };
                for (int i = 0; i < pileZs.Length; i++)
                {
                    var pL = CreatePrimitiveNoCollider(PrimitiveType.Cylinder, $"PilingL_{i}", modelRoot.transform);
                    pL.transform.localScale = new Vector3(0.24f, 1.3f, 0.24f);
                    pL.transform.localPosition = new Vector3(-1.35f, -0.95f, pileZs[i]);
                    pL.GetComponent<Renderer>().sharedMaterial = postMat;

                    var pR = CreatePrimitiveNoCollider(PrimitiveType.Cylinder, $"PilingR_{i}", modelRoot.transform);
                    pR.transform.localScale = new Vector3(0.24f, 1.3f, 0.24f);
                    pR.transform.localPosition = new Vector3(1.35f, -0.95f, pileZs[i]);
                    pR.GetComponent<Renderer>().sharedMaterial = postMat;
                }

                if (stage >= 1)
                {
                    float railH = stage == 1 ? 0.55f : 0.88f;
                    var railL = CreatePrimitiveNoCollider(PrimitiveType.Cube, "RailLeft", modelRoot.transform);
                    railL.transform.localScale = new Vector3(0.16f, railH, deckLen);
                    railL.transform.localPosition = new Vector3(-1.48f, 0.24f + railH * 0.5f, 0f);
                    railL.GetComponent<Renderer>().sharedMaterial = postMat;

                    var railR = CreatePrimitiveNoCollider(PrimitiveType.Cube, "RailRight", modelRoot.transform);
                    railR.transform.localScale = new Vector3(0.16f, railH, deckLen);
                    railR.transform.localPosition = new Vector3(1.48f, 0.24f + railH * 0.5f, 0f);
                    railR.GetComponent<Renderer>().sharedMaterial = postMat;
                }
            }
            else if (b.Type == BuildingType.VillageGate)
            {
                // Twin pillars leaving wide open walkway underneath + overhead lintel & arch roof (fits within 2*R = 5.2m)
                float pillarH = Mathf.Max(0.55f, curHeight * 0.80f);
                var pillarL = CreatePrimitiveNoCollider(PrimitiveType.Cube, "GatePillarLeft", modelRoot.transform);
                pillarL.transform.localScale = new Vector3(0.85f, pillarH, 1.0f);
                pillarL.transform.localPosition = new Vector3(-1.65f, pillarH * 0.5f, 0f);
                pillarL.GetComponent<Renderer>().sharedMaterial = bodyMat;

                var pillarR = CreatePrimitiveNoCollider(PrimitiveType.Cube, "GatePillarRight", modelRoot.transform);
                pillarR.transform.localScale = new Vector3(0.85f, pillarH, 1.0f);
                pillarR.transform.localPosition = new Vector3(1.65f, pillarH * 0.5f, 0f);
                pillarR.GetComponent<Renderer>().sharedMaterial = bodyMat;

                if (stage >= 1)
                {
                    var lintel = CreatePrimitiveNoCollider(PrimitiveType.Cube, "GateLintel", modelRoot.transform);
                    lintel.transform.localScale = new Vector3(4.5f, 0.48f, 1.1f);
                    lintel.transform.localPosition = new Vector3(0f, pillarH + 0.22f, 0f);
                    lintel.GetComponent<Renderer>().sharedMaterial = GetCachedMaterial(new Color(0.42f, 0.26f, 0.16f));
                }

                if (stage >= 2)
                {
                    var archRoof = CreatePrimitiveNoCollider(PrimitiveType.Cube, "GateArchRoof", modelRoot.transform);
                    archRoof.transform.localScale = new Vector3(5.0f, 0.60f, 2.0f);
                    archRoof.transform.localPosition = new Vector3(0f, pillarH + 0.74f, 0f);
                    archRoof.GetComponent<Renderer>().sharedMaterial = GetCachedMaterial(new Color(0.74f, 0.28f, 0.18f));
                }
            }
            else if (b.Type == BuildingType.BuffaloBarn)
            {
                // Barn shed + fenced paddock corral
                var barn = CreatePrimitiveNoCollider(PrimitiveType.Cube, "BarnShed", modelRoot.transform);
                barn.transform.localScale = new Vector3(4.6f, curHeight, 3.2f);
                barn.transform.localPosition = new Vector3(0f, curHeight * 0.5f, -1.0f);
                barn.GetComponent<Renderer>().sharedMaterial = bodyMat;

                Material fenceMat = GetCachedMaterial(new Color(0.46f, 0.32f, 0.18f));
                var paddock = CreatePrimitiveNoCollider(PrimitiveType.Cube, "PaddockFloor", modelRoot.transform);
                paddock.transform.localScale = new Vector3(5.6f, 0.14f, 3.2f);
                paddock.transform.localPosition = new Vector3(0f, 0.07f, 1.8f);
                paddock.GetComponent<Renderer>().sharedMaterial = GetCachedMaterial(new Color(0.56f, 0.45f, 0.28f));

                if (stage >= 1)
                {
                    var railL = CreatePrimitiveNoCollider(PrimitiveType.Cube, "FenceL", modelRoot.transform);
                    railL.transform.localScale = new Vector3(0.18f, 0.9f, 3.2f);
                    railL.transform.localPosition = new Vector3(-2.7f, 0.45f, 1.8f);
                    railL.GetComponent<Renderer>().sharedMaterial = fenceMat;

                    var railR = CreatePrimitiveNoCollider(PrimitiveType.Cube, "FenceR", modelRoot.transform);
                    railR.transform.localScale = new Vector3(0.18f, 0.9f, 3.2f);
                    railR.transform.localPosition = new Vector3(2.7f, 0.45f, 1.8f);
                    railR.GetComponent<Renderer>().sharedMaterial = fenceMat;
                }

                if (stage >= 2)
                {
                    var roof = CreatePrimitiveNoCollider(PrimitiveType.Cube, "BarnRoof", modelRoot.transform);
                    roof.transform.localScale = new Vector3(5.2f, 0.48f, 3.9f);
                    roof.transform.localPosition = new Vector3(0f, curHeight + 0.22f, -1.0f);
                    roof.GetComponent<Renderer>().sharedMaterial = GetCachedMaterial(new Color(0.76f, 0.62f, 0.32f));
                }
            }
            else if (b.Type == BuildingType.RiverTradeDock)
            {
                // Riverside pier extending out to water + trade depot hut + mooring posts (fits within 2*R = 7.2m)
                var pier = CreatePrimitiveNoCollider(PrimitiveType.Cube, "TradePierDeck", modelRoot.transform);
                pier.transform.localScale = new Vector3(3.6f, 0.26f, 5.2f);
                pier.transform.localPosition = new Vector3(0f, 0.34f, 1.0f);
                pier.GetComponent<Renderer>().sharedMaterial = GetCachedMaterial(new Color(0.50f, 0.34f, 0.20f));

                var depot = CreatePrimitiveNoCollider(PrimitiveType.Cube, "TradeDepot", modelRoot.transform);
                depot.transform.localScale = new Vector3(3.8f, curHeight, 2.6f);
                depot.transform.localPosition = new Vector3(0f, curHeight * 0.5f, -1.3f);
                depot.GetComponent<Renderer>().sharedMaterial = bodyMat;

                if (stage >= 1)
                {
                    Material postMat = GetCachedMaterial(new Color(0.32f, 0.20f, 0.12f));
                    float[] zs = { 0.6f, 3.2f };
                    for (int i = 0; i < zs.Length; i++)
                    {
                        var pL = CreatePrimitiveNoCollider(PrimitiveType.Cylinder, $"DockPostL_{i}", modelRoot.transform);
                        pL.transform.localScale = new Vector3(0.24f, 1.3f, 0.24f);
                        pL.transform.localPosition = new Vector3(-1.55f, -0.55f, zs[i]);
                        pL.GetComponent<Renderer>().sharedMaterial = postMat;

                        var pR = CreatePrimitiveNoCollider(PrimitiveType.Cylinder, $"DockPostR_{i}", modelRoot.transform);
                        pR.transform.localScale = new Vector3(0.24f, 1.3f, 0.24f);
                        pR.transform.localPosition = new Vector3(1.55f, -0.55f, zs[i]);
                        pR.GetComponent<Renderer>().sharedMaterial = postMat;
                    }
                }

                if (stage >= 2)
                {
                    var roof = CreatePrimitiveNoCollider(PrimitiveType.Cube, "DockRoof", modelRoot.transform);
                    roof.transform.localScale = new Vector3(4.4f, 0.42f, 3.2f);
                    roof.transform.localPosition = new Vector3(0f, curHeight + 0.2f, -1.3f);
                    roof.GetComponent<Renderer>().sharedMaterial = GetCachedMaterial(new Color(0.74f, 0.28f, 0.18f));
                }
            }
            else
            {
                // Clean main greybox block + small front-entry marker (+Z) so orientation is immediately visible!
                var box = CreatePrimitiveNoCollider(PrimitiveType.Cube, "MainBlock", modelRoot.transform);
                box.transform.localScale = new Vector3(width, curHeight, depth);
                box.transform.localPosition = new Vector3(0f, curHeight * 0.5f, 0f);
                box.GetComponent<Renderer>().sharedMaterial = bodyMat;

                var frontMarker = CreatePrimitiveNoCollider(PrimitiveType.Cube, "FrontEntryMarker", modelRoot.transform);
                frontMarker.transform.localScale = new Vector3(Mathf.Min(1.2f, width * 0.32f), Mathf.Min(1.1f, curHeight * 0.55f), 0.24f);
                frontMarker.transform.localPosition = new Vector3(0f, Mathf.Min(0.55f, curHeight * 0.3f), depth * 0.5f + 0.08f);
                frontMarker.GetComponent<Renderer>().sharedMaterial = GetCachedMaterial(new Color(0.24f, 0.16f, 0.10f));

                if (stage >= 2 && (b.Type == BuildingType.CommunalHouse || b.Type == BuildingType.Watchtower || b.Type == BuildingType.TileHouse))
                {
                    // Distinct top tier cap for landmark readability
                    var cap = CreatePrimitiveNoCollider(PrimitiveType.Cube, "RoofCap", modelRoot.transform);
                    cap.transform.localScale = new Vector3(width * 1.08f, 0.38f, depth * 1.08f);
                    cap.transform.localPosition = new Vector3(0f, curHeight + 0.19f, 0f);
                    cap.GetComponent<Renderer>().sharedMaterial = GetCachedMaterial(new Color(0.74f, 0.28f, 0.18f));
                }
            }

            // Floating 3D Greybox debug tag (building name + construction stage)
            var labelGo = new GameObject("GreyboxLabel");
            labelGo.transform.SetParent(modelRoot.transform, false);
            labelGo.transform.localPosition = new Vector3(0f, curHeight + 1.05f, 0f);
            var tm = labelGo.AddComponent<TextMesh>();
            tm.fontSize = 28;
            tm.characterSize = 0.12f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = stage < 2 ? new Color(1f, 0.92f, 0.55f) : Color.white;
            string stageSuffix = stage == 0 ? " [Móng]" : (stage == 1 ? " [Khung]" : "");
            tm.text = ViLocalization.GetBuildingName(b.Type) + stageSuffix;

            // Keep evening point light on key cozy hubs so day/night testing matches final art
            if (stage >= 2 && (b.Type == BuildingType.Campfire || b.Type == BuildingType.CommunalHouse ||
                b.Type == BuildingType.TeaHouse || b.Type == BuildingType.ThatchHut || b.Type == BuildingType.TileHouse ||
                b.Type == BuildingType.VillageGate || b.Type == BuildingType.RiverTradeDock))
            {
                var lightGo = new GameObject("WarmLight");
                lightGo.transform.SetParent(modelRoot.transform, false);
                lightGo.transform.localPosition = new Vector3(0f, curHeight + 0.5f, 0f);
                var light = lightGo.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(1f, 0.68f, 0.30f);
                light.range = b.Type == BuildingType.CommunalHouse ? 16f : 10f;
                light.intensity = b.Type == BuildingType.Campfire ? 4.2f : 2.2f;
                light.shadows = LightShadows.None;
                handle.WarmLight = light;
            }
        }

        public GameObject CreatePlacementGhost(BuildingType type)
        {
            var def = BuildingCatalog.Get(type);
            var go = new GameObject($"Greybox_Ghost_{type}");
            Material ghostMat = CreateMaterial(new Color(0.55f, 1f, 0.62f));

            if (type == BuildingType.WoodenBridge)
            {
                var deck = CreatePrimitiveNoCollider(PrimitiveType.Cube, "GhostBridgeDeck", go.transform);
                deck.transform.localScale = new Vector3(3.2f, 0.30f, 9.0f);
                deck.transform.localPosition = new Vector3(0f, 0.18f, 0f);
                deck.GetComponent<Renderer>().sharedMaterial = ghostMat;

                var railL = CreatePrimitiveNoCollider(PrimitiveType.Cube, "GhostRailL", go.transform);
                railL.transform.localScale = new Vector3(0.16f, 0.85f, 9.0f);
                railL.transform.localPosition = new Vector3(-1.48f, 0.70f, 0f);
                railL.GetComponent<Renderer>().sharedMaterial = ghostMat;

                var railR = CreatePrimitiveNoCollider(PrimitiveType.Cube, "GhostRailR", go.transform);
                railR.transform.localScale = new Vector3(0.16f, 0.85f, 9.0f);
                railR.transform.localPosition = new Vector3(1.48f, 0.70f, 0f);
                railR.GetComponent<Renderer>().sharedMaterial = ghostMat;
                return go;
            }

            if (type == BuildingType.VillageGate)
            {
                var pL = CreatePrimitiveNoCollider(PrimitiveType.Cube, "GhostPillarL", go.transform);
                pL.transform.localScale = new Vector3(0.85f, 3.0f, 1.0f);
                pL.transform.localPosition = new Vector3(-1.65f, 1.5f, 0f);
                pL.GetComponent<Renderer>().sharedMaterial = ghostMat;

                var pR = CreatePrimitiveNoCollider(PrimitiveType.Cube, "GhostPillarR", go.transform);
                pR.transform.localScale = new Vector3(0.85f, 3.0f, 1.0f);
                pR.transform.localPosition = new Vector3(1.65f, 1.5f, 0f);
                pR.GetComponent<Renderer>().sharedMaterial = ghostMat;

                var top = CreatePrimitiveNoCollider(PrimitiveType.Cube, "GhostArchTop", go.transform);
                top.transform.localScale = new Vector3(5.0f, 0.85f, 2.0f);
                top.transform.localPosition = new Vector3(0f, 3.42f, 0f);
                top.GetComponent<Renderer>().sharedMaterial = ghostMat;
                return go;
            }

            if (type == BuildingType.BambooPalisade)
            {
                var wall = CreatePrimitiveNoCollider(PrimitiveType.Cube, "GhostPalisade", go.transform);
                wall.transform.localScale = new Vector3(3.6f, 2.2f, 0.75f);
                wall.transform.localPosition = new Vector3(0f, 1.1f, 0f);
                wall.GetComponent<Renderer>().sharedMaterial = ghostMat;
                return go;
            }

            if (type == BuildingType.RicePaddy)
            {
                var pad = CreatePrimitiveNoCollider(PrimitiveType.Cube, "GhostPaddy", go.transform);
                pad.transform.localScale = new Vector3(7.2f, 0.22f, 7.2f);
                pad.transform.localPosition = new Vector3(0f, 0.11f, 0f);
                pad.GetComponent<Renderer>().sharedMaterial = ghostMat;
                return go;
            }

            if (type == BuildingType.BuffaloBarn)
            {
                var shed = CreatePrimitiveNoCollider(PrimitiveType.Cube, "GhostBarnShed", go.transform);
                shed.transform.localScale = new Vector3(4.6f, 2.9f, 3.2f);
                shed.transform.localPosition = new Vector3(0f, 1.45f, -1.0f);
                shed.GetComponent<Renderer>().sharedMaterial = ghostMat;

                var corral = CreatePrimitiveNoCollider(PrimitiveType.Cube, "GhostBarnPaddock", go.transform);
                corral.transform.localScale = new Vector3(5.6f, 0.35f, 3.2f);
                corral.transform.localPosition = new Vector3(0f, 0.175f, 1.8f);
                corral.GetComponent<Renderer>().sharedMaterial = ghostMat;
                return go;
            }

            if (type == BuildingType.RiverTradeDock)
            {
                var pier = CreatePrimitiveNoCollider(PrimitiveType.Cube, "GhostPier", go.transform);
                pier.transform.localScale = new Vector3(3.6f, 0.30f, 5.2f);
                pier.transform.localPosition = new Vector3(0f, 0.34f, 1.0f);
                pier.GetComponent<Renderer>().sharedMaterial = ghostMat;

                var depot = CreatePrimitiveNoCollider(PrimitiveType.Cube, "GhostDepot", go.transform);
                depot.transform.localScale = new Vector3(3.8f, 2.6f, 2.6f);
                depot.transform.localPosition = new Vector3(0f, 1.3f, -1.3f);
                depot.GetComponent<Renderer>().sharedMaterial = ghostMat;
                return go;
            }

            float w = Mathf.Max(1.8f, def.FootprintRadius * 1.45f);
            float d = Mathf.Max(1.8f, def.FootprintRadius * 1.25f);
            float h = GetGreyboxHeight(type);

            var box = CreatePrimitiveNoCollider(PrimitiveType.Cube, "GhostBlock", go.transform);
            box.transform.localScale = new Vector3(w, h, d);
            box.transform.localPosition = new Vector3(0f, h * 0.5f, 0f);
            box.GetComponent<Renderer>().sharedMaterial = ghostMat;
            return go;
        }

        public VillagerVisualHandle CreateVillagerVisual(VillagerEntity v, Transform parent)
        {
            var root = new GameObject($"Greybox_Villager_{v.Id}_{v.Name}");
            root.transform.SetParent(parent, false);
            var handle = root.AddComponent<VillagerVisualHandle>();
            handle.VillagerId = v.Id;

            var col = root.AddComponent<CapsuleCollider>();
            col.radius = 0.5f;
            col.height = 1.8f;
            col.center = new Vector3(0f, 0.9f, 0f);

            var body = new GameObject("Body");
            body.transform.SetParent(root.transform, false);
            handle.BodyRoot = body.transform;

            var cap = CreatePrimitiveNoCollider(PrimitiveType.Capsule, "CapsuleBody", body.transform);
            cap.transform.localScale = new Vector3(0.55f, 0.78f, 0.55f);
            cap.transform.localPosition = new Vector3(0f, 0.80f, 0f);
            Color villagerCol = v.IsFemale ? new Color(0.76f, 0.42f, 0.34f) : new Color(0.28f, 0.48f, 0.64f);
            cap.GetComponent<Renderer>().sharedMaterial = GetCachedMaterial(villagerCol);

            // Simple flat disc hat + nose block indicating facing (+Z)
            var hat = CreatePrimitiveNoCollider(PrimitiveType.Cylinder, "HatDisc", body.transform);
            hat.transform.localScale = new Vector3(0.88f, 0.08f, 0.88f);
            hat.transform.localPosition = new Vector3(0f, 1.62f, 0f);
            hat.GetComponent<Renderer>().sharedMaterial = GetCachedMaterial(new Color(0.90f, 0.82f, 0.54f));

            var nose = CreatePrimitiveNoCollider(PrimitiveType.Cube, "FacingMarker", body.transform);
            nose.transform.localScale = new Vector3(0.16f, 0.16f, 0.24f);
            nose.transform.localPosition = new Vector3(0f, 1.32f, 0.30f);
            nose.GetComponent<Renderer>().sharedMaterial = GetCachedMaterial(Color.white);

            // Carried bundle primitive
            var bundle = CreatePrimitiveNoCollider(PrimitiveType.Cube, "CarriedBundle", body.transform);
            bundle.transform.localScale = new Vector3(0.32f, 0.28f, 0.56f);
            bundle.transform.localPosition = new Vector3(0.35f, 1.0f, 0.22f);
            var bundleMr = bundle.GetComponent<MeshRenderer>();
            bundleMr.sharedMaterial = CreateMaterial(new Color(0.58f, 0.40f, 0.22f));
            bundle.SetActive(false);
            handle.CarriedBundle = bundle.transform;
            handle.CarriedRenderer = bundleMr;

            // Militia spear primitive
            var spear = CreatePrimitiveNoCollider(PrimitiveType.Cylinder, "MilitiaSpear", body.transform);
            spear.transform.localScale = new Vector3(0.08f, 1.0f, 0.08f);
            spear.transform.localPosition = new Vector3(0.36f, 1.15f, 0.18f);
            spear.GetComponent<Renderer>().sharedMaterial = GetCachedMaterial(new Color(0.85f, 0.72f, 0.30f));
            spear.SetActive(false);
            handle.MilitiaSpear = spear.transform;

            // Emotion badge
            var emoGo = new GameObject("EmotionBadge");
            emoGo.transform.SetParent(root.transform, false);
            emoGo.transform.localPosition = new Vector3(0f, 2.25f, 0f);
            var tm = emoGo.AddComponent<TextMesh>();
            tm.fontSize = 36;
            tm.characterSize = 0.14f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = new Color(1f, 0.95f, 0.72f);
            tm.text = "";
            handle.EmotionBadge = tm;

            return handle;
        }

        public GameObject CreateResourceNodeVisual(WorldResourceNode node, Transform parent)
        {
            var go = new GameObject($"Greybox_Node_{node.Id}_{node.Type}");
            go.transform.SetParent(parent, false);

            switch (node.Type)
            {
                case WorldNodeType.TimberTree:
                    var trunk = CreatePrimitiveNoCollider(PrimitiveType.Cylinder, "Trunk", go.transform);
                    trunk.transform.localScale = new Vector3(0.45f, 1.1f, 0.45f);
                    trunk.transform.localPosition = new Vector3(0f, 1.1f, 0f);
                    trunk.GetComponent<Renderer>().sharedMaterial = GetCachedMaterial(new Color(0.38f, 0.25f, 0.14f));

                    var crown = CreatePrimitiveNoCollider(PrimitiveType.Sphere, "Crown", go.transform);
                    crown.transform.localScale = new Vector3(2.4f, 2.0f, 2.4f);
                    crown.transform.localPosition = new Vector3(0f, 2.8f, 0f);
                    crown.GetComponent<Renderer>().sharedMaterial = GetCachedMaterial(new Color(0.24f, 0.52f, 0.24f));
                    break;

                case WorldNodeType.BambooGrove:
                    var stalk = CreatePrimitiveNoCollider(PrimitiveType.Cylinder, "BambooCluster", go.transform);
                    stalk.transform.localScale = new Vector3(0.85f, 2.0f, 0.85f);
                    stalk.transform.localPosition = new Vector3(0f, 2.0f, 0f);
                    stalk.GetComponent<Renderer>().sharedMaterial = GetCachedMaterial(new Color(0.46f, 0.70f, 0.30f));
                    break;

                case WorldNodeType.BerryBush:
                    var bush = CreatePrimitiveNoCollider(PrimitiveType.Sphere, "Bush", go.transform);
                    bush.transform.localScale = new Vector3(1.5f, 1.0f, 1.5f);
                    bush.transform.localPosition = new Vector3(0f, 0.5f, 0f);
                    bush.GetComponent<Renderer>().sharedMaterial = GetCachedMaterial(new Color(0.68f, 0.24f, 0.24f));
                    break;

                case WorldNodeType.StoneBoulder:
                    var rock = CreatePrimitiveNoCollider(PrimitiveType.Cube, "Stone", go.transform);
                    rock.transform.localScale = new Vector3(1.8f, 1.1f, 1.6f);
                    rock.transform.localPosition = new Vector3(0f, 0.55f, 0f);
                    rock.GetComponent<Renderer>().sharedMaterial = GetCachedMaterial(new Color(0.56f, 0.55f, 0.52f));
                    break;

                case WorldNodeType.IronVein:
                    var ore = CreatePrimitiveNoCollider(PrimitiveType.Cube, "IronOre", go.transform);
                    ore.transform.localScale = new Vector3(1.6f, 1.2f, 1.5f);
                    ore.transform.localPosition = new Vector3(0f, 0.6f, 0f);
                    ore.GetComponent<Renderer>().sharedMaterial = GetCachedMaterial(new Color(0.32f, 0.37f, 0.46f));
                    break;
            }
            return go;
        }

        public GameObject CreateThreatVisual(ThreatEntity t, Transform parent)
        {
            var go = new GameObject($"Greybox_Threat_{t.Id}_{t.Type}");
            go.transform.SetParent(parent, false);
            if (t.Type == ThreatType.ForestWolf)
            {
                var wolf = CreatePrimitiveNoCollider(PrimitiveType.Cube, "WolfBox", go.transform);
                wolf.transform.localScale = new Vector3(0.55f, 0.55f, 1.3f);
                wolf.transform.localPosition = new Vector3(0f, 0.45f, 0f);
                wolf.GetComponent<Renderer>().sharedMaterial = GetCachedMaterial(new Color(0.24f, 0.24f, 0.26f));
            }
            else
            {
                var bandit = CreatePrimitiveNoCollider(PrimitiveType.Capsule, "BanditCap", go.transform);
                bandit.transform.localScale = new Vector3(0.62f, 0.85f, 0.62f);
                bandit.transform.localPosition = new Vector3(0f, 0.85f, 0f);
                bandit.GetComponent<Renderer>().sharedMaterial = GetCachedMaterial(new Color(0.65f, 0.15f, 0.15f));
            }
            return go;
        }

        public GameObject CreateArrowVisual(Transform parent)
        {
            var go = new GameObject("Greybox_Arrow");
            go.transform.SetParent(parent, false);
            var shaft = CreatePrimitiveNoCollider(PrimitiveType.Cube, "Shaft", go.transform);
            shaft.transform.localScale = new Vector3(0.08f, 0.08f, 0.9f);
            shaft.GetComponent<Renderer>().sharedMaterial = GetCachedMaterial(new Color(0.95f, 0.84f, 0.32f));
            return go;
        }

        public GameObject CreateBuffaloVisual(BuffaloEntity b, Transform parent)
        {
            var go = new GameObject($"Greybox_Buffalo_{b.Id}");
            go.transform.SetParent(parent, false);

            Material hideMat = GetCachedMaterial(new Color(0.24f, 0.25f, 0.28f));
            Material hornMat = GetCachedMaterial(new Color(0.84f, 0.80f, 0.70f));

            var torso = CreatePrimitiveNoCollider(PrimitiveType.Cube, "Torso", go.transform);
            torso.transform.localScale = new Vector3(0.95f, 0.82f, 1.85f);
            torso.transform.localPosition = new Vector3(0f, 0.92f, 0f);
            torso.GetComponent<Renderer>().sharedMaterial = hideMat;

            var head = CreatePrimitiveNoCollider(PrimitiveType.Cube, "Head", go.transform);
            head.transform.localScale = new Vector3(0.56f, 0.50f, 0.65f);
            head.transform.localPosition = new Vector3(0f, 1.12f, 1.15f);
            head.GetComponent<Renderer>().sharedMaterial = hideMat;

            var hornL = CreatePrimitiveNoCollider(PrimitiveType.Cube, "HornL", go.transform);
            hornL.transform.localScale = new Vector3(0.55f, 0.12f, 0.12f);
            hornL.transform.localPosition = new Vector3(-0.42f, 1.38f, 1.08f);
            hornL.transform.localRotation = Quaternion.Euler(0f, 22f, -24f);
            hornL.GetComponent<Renderer>().sharedMaterial = hornMat;

            var hornR = CreatePrimitiveNoCollider(PrimitiveType.Cube, "HornR", go.transform);
            hornR.transform.localScale = new Vector3(0.55f, 0.12f, 0.12f);
            hornR.transform.localPosition = new Vector3(0.42f, 1.38f, 1.08f);
            hornR.transform.localRotation = Quaternion.Euler(0f, -22f, 24f);
            hornR.GetComponent<Renderer>().sharedMaterial = hornMat;

            float[] lx = { -0.34f, 0.34f };
            float[] lz = { -0.64f, 0.64f };
            for (int ix = 0; ix < 2; ix++)
            {
                for (int iz = 0; iz < 2; iz++)
                {
                    var leg = CreatePrimitiveNoCollider(PrimitiveType.Cube, $"Leg_{ix}_{iz}", go.transform);
                    leg.transform.localScale = new Vector3(0.20f, 0.60f, 0.20f);
                    leg.transform.localPosition = new Vector3(lx[ix], 0.30f, lz[iz]);
                    leg.GetComponent<Renderer>().sharedMaterial = hideMat;
                }
            }

            // Toggleable heavy ox-cart / cargo pack when buffalo hauls 3x materials!
            var cargo = CreatePrimitiveNoCollider(PrimitiveType.Cube, "CarriedCargo", go.transform);
            cargo.transform.localScale = new Vector3(1.15f, 0.62f, 1.35f);
            cargo.transform.localPosition = new Vector3(0f, 0.85f, -1.55f);
            cargo.GetComponent<Renderer>().sharedMaterial = GetCachedMaterial(new Color(0.68f, 0.48f, 0.24f));
            cargo.SetActive(false);

            return go;
        }

        public GameObject CreateTradeBoatVisual(Transform parent)
        {
            var go = new GameObject("Greybox_TradeBoat");
            go.transform.SetParent(parent, false);

            var hull = CreatePrimitiveNoCollider(PrimitiveType.Cube, "BoatHull", go.transform);
            hull.transform.localScale = new Vector3(2.2f, 0.72f, 6.2f);
            hull.transform.localPosition = new Vector3(0f, 0.32f, 0f);
            hull.GetComponent<Renderer>().sharedMaterial = GetCachedMaterial(new Color(0.42f, 0.26f, 0.14f));

            var cabin = CreatePrimitiveNoCollider(PrimitiveType.Cube, "BoatCabin", go.transform);
            cabin.transform.localScale = new Vector3(1.75f, 1.05f, 2.2f);
            cabin.transform.localPosition = new Vector3(0f, 1.15f, -0.9f);
            cabin.GetComponent<Renderer>().sharedMaterial = GetCachedMaterial(new Color(0.76f, 0.62f, 0.36f));

            var mast = CreatePrimitiveNoCollider(PrimitiveType.Cylinder, "BoatMast", go.transform);
            mast.transform.localScale = new Vector3(0.18f, 2.6f, 0.18f);
            mast.transform.localPosition = new Vector3(0f, 2.8f, 0.9f);
            mast.GetComponent<Renderer>().sharedMaterial = GetCachedMaterial(new Color(0.32f, 0.20f, 0.12f));

            var sail = CreatePrimitiveNoCollider(PrimitiveType.Cube, "BoatSail", go.transform);
            sail.transform.localScale = new Vector3(2.8f, 3.1f, 0.14f);
            sail.transform.localPosition = new Vector3(0f, 3.3f, 1.05f);
            sail.GetComponent<Renderer>().sharedMaterial = GetCachedMaterial(new Color(0.92f, 0.78f, 0.50f));

            var lantern = CreatePrimitiveNoCollider(PrimitiveType.Sphere, "BowLantern", go.transform);
            lantern.transform.localScale = new Vector3(0.42f, 0.42f, 0.42f);
            lantern.transform.localPosition = new Vector3(0f, 1.35f, 2.85f);
            lantern.GetComponent<Renderer>().sharedMaterial = _lanternGlowMat;

            return go;
        }

        public GameObject CreateRiverLanternVisual(Transform parent)
        {
            var go = new GameObject("Greybox_RiverLantern");
            go.transform.SetParent(parent, false);

            var pad = CreatePrimitiveNoCollider(PrimitiveType.Cylinder, "LotusBase", go.transform);
            pad.transform.localScale = new Vector3(0.55f, 0.06f, 0.55f);
            pad.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            pad.GetComponent<Renderer>().sharedMaterial = GetCachedMaterial(new Color(0.94f, 0.58f, 0.68f));

            var orb = CreatePrimitiveNoCollider(PrimitiveType.Sphere, "LanternOrb", go.transform);
            orb.transform.localScale = new Vector3(0.36f, 0.40f, 0.36f);
            orb.transform.localPosition = new Vector3(0f, 0.26f, 0f);
            orb.GetComponent<Renderer>().sharedMaterial = _lanternGlowMat;

            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1.0f, 0.72f, 0.28f);
            light.range = 6.5f;
            light.intensity = 1.6f;
            light.shadows = LightShadows.None;

            return go;
        }

        private static float GetGreyboxHeight(BuildingType type) => type switch
        {
            BuildingType.Campfire => 0.8f,
            BuildingType.RicePaddy => 0.25f,
            BuildingType.VillageWell => 2.2f,
            BuildingType.BambooPalisade => 2.2f,
            BuildingType.WoodenBridge => 1.1f,
            BuildingType.VillageGate => 3.8f,
            BuildingType.Watchtower => 5.6f,
            BuildingType.CommunalHouse => 4.8f,
            BuildingType.TileHouse => 3.4f,
            BuildingType.Storehouse => 3.2f,
            BuildingType.BuffaloBarn => 2.9f,
            BuildingType.RiverTradeDock => 2.6f,
            _ => 2.5f
        };

        private static Color GetBuildingColor(BuildingType type) => type switch
        {
            BuildingType.Campfire => new Color(1.00f, 0.56f, 0.14f),
            BuildingType.ThatchHut => new Color(0.84f, 0.72f, 0.44f),
            BuildingType.TileHouse => new Color(0.76f, 0.34f, 0.24f),
            BuildingType.CommunalHouse => new Color(0.86f, 0.26f, 0.18f),
            BuildingType.VillageWell => new Color(0.32f, 0.66f, 0.72f),
            BuildingType.TeaHouse => new Color(0.86f, 0.64f, 0.26f),
            BuildingType.VillageMarket => new Color(0.90f, 0.74f, 0.30f),
            BuildingType.ForagerHut => new Color(0.36f, 0.64f, 0.34f),
            BuildingType.FishingDock => new Color(0.28f, 0.60f, 0.74f),
            BuildingType.RiceMill => new Color(0.78f, 0.72f, 0.48f),
            BuildingType.VillageKitchen => new Color(0.84f, 0.46f, 0.24f),
            BuildingType.WoodcutterCamp => new Color(0.54f, 0.36f, 0.20f),
            BuildingType.FirewoodYard => new Color(0.62f, 0.42f, 0.22f),
            BuildingType.Storehouse => new Color(0.60f, 0.48f, 0.32f),
            BuildingType.Sawmill => new Color(0.66f, 0.46f, 0.26f),
            BuildingType.StoneQuarry => new Color(0.54f, 0.54f, 0.56f),
            BuildingType.Blacksmith => new Color(0.38f, 0.40f, 0.48f),
            BuildingType.TailorWorkshop => new Color(0.36f, 0.52f, 0.72f),
            BuildingType.BambooPalisade => new Color(0.36f, 0.62f, 0.26f),
            BuildingType.WoodenBridge => new Color(0.64f, 0.44f, 0.24f),
            BuildingType.VillageGate => new Color(0.84f, 0.36f, 0.22f),
            BuildingType.Watchtower => new Color(0.84f, 0.44f, 0.16f),
            BuildingType.BuffaloBarn => new Color(0.58f, 0.42f, 0.24f),
            BuildingType.RiverTradeDock => new Color(0.32f, 0.56f, 0.72f),
            _ => new Color(0.70f, 0.68f, 0.62f)
        };

        private static GameObject CreatePrimitiveNoCollider(PrimitiveType primitiveType, string objName, Transform parent)
        {
            var go = GameObject.CreatePrimitive(primitiveType);
            go.name = objName;
            go.transform.SetParent(parent, false);
            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Object.Destroy(col);
                else Object.DestroyImmediate(col);
            }
            return go;
        }

        private Material GetCachedMaterial(Color color)
        {
            Color32 key = color;
            if (!_matCache.TryGetValue(key, out Material mat) || mat == null)
            {
                mat = CreateMaterial(color);
                _matCache[key] = mat;
            }
            return mat;
        }

        private Material CreateMaterial(Color color)
        {
            var mat = new Material(_baseShader);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            return mat;
        }
    }
}
