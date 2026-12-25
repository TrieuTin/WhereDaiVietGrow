using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using WhereKingdomsGrow.Core.Model;
using WhereKingdomsGrow.Runtime.Profiles;
using WhereKingdomsGrow.Runtime.Visuals;

namespace WhereKingdomsGrow.Editor
{
    /// <summary>
    /// Phase 4 Building Thumbnail Baker producing 25 crisp PNG Sprite icons (Assets/Resources/Thumbnails/Icon_<Type>.png).
    /// - Graphical Unity Editor: renders isometric 3D previews from VisualRegistrySO (Blender overrides or VietnameseModelFactory).
    /// - Headless (-batchmode -nographics): renders crisp stylized 2D Vietnamese architectural emblems on CPU with zero GPU calls.
    /// </summary>
    public static class ThumbnailBaker
    {
        public const string ThumbnailsOutputDir = "Assets/Resources/Thumbnails";
        private const int PreviewLayer = 31;

        /// <summary>
        /// Returns true if all 25 BuildingType PNG thumbnails already exist on disk in outputDir.
        /// </summary>
        public static bool AreAllThumbnailsPresent(string outputDir = ThumbnailsOutputDir)
        {
            string diskDir = ResolveDiskDirectory(outputDir);
            if (!Directory.Exists(diskDir))
                return false;

            foreach (BuildingType bt in Enum.GetValues(typeof(BuildingType)))
            {
                if (!File.Exists(Path.Combine(diskDir, $"Icon_{bt}.png")))
                    return false;
            }
            return true;
        }

        /// <summary>
        /// Bakes PNG thumbnails for all 25 BuildingTypes and configures Unity Sprite import settings
        /// when outputDir is inside Assets/. Returns the number of icons generated (25).
        /// </summary>
        public static int BakeAllBuildingThumbnails(
            VisualRegistrySO registry = null,
            string outputDir = ThumbnailsOutputDir,
            int size = 128)
        {
            size = Mathf.Clamp(size, 32, 512);
            if (string.IsNullOrWhiteSpace(outputDir))
                outputDir = ThumbnailsOutputDir;

            if (registry == null)
                registry = AssetDatabase.LoadAssetAtPath<VisualRegistrySO>(BlenderAssetBinder.DefaultVisualRegistryPath);

            string normOutDir = outputDir.Replace("\\", "/").TrimEnd('/');
            bool isAssetPath = normOutDir.Equals("Assets", StringComparison.OrdinalIgnoreCase)
                || normOutDir.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase);

            if (isAssetPath)
                EnsureAssetFolder(normOutDir);

            string diskDir = ResolveDiskDirectory(normOutDir);
            Directory.CreateDirectory(diskDir);

            bool canUseGpu = SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;
            var allTypes = (BuildingType[])Enum.GetValues(typeof(BuildingType));
            var generatedAssetPaths = new List<string>(allTypes.Length);
            int bakedCount = 0;

            GameObject stageRoot = null;
            Camera previewCam = null;
            RenderTexture rt = null;
            VietnameseModelFactory factory = null;

            try
            {
                if (canUseGpu)
                {
                    factory = new VietnameseModelFactory(registry, useCustomOverrides: true);
                    stageRoot = new GameObject("__WKG_ThumbnailStage");
                    stageRoot.hideFlags = HideFlags.HideAndDontSave;
                    stageRoot.transform.position = new Vector3(0f, -1000f, 0f);

                    var camGo = new GameObject("PreviewCam");
                    camGo.transform.SetParent(stageRoot.transform, false);
                    previewCam = camGo.AddComponent<Camera>();
                    previewCam.orthographic = true;
                    previewCam.clearFlags = CameraClearFlags.SolidColor;
                    previewCam.backgroundColor = new Color(0f, 0f, 0f, 0f);
                    previewCam.cullingMask = 1 << PreviewLayer;
                    previewCam.nearClipPlane = 0.1f;
                    previewCam.farClipPlane = 120f;
                    previewCam.allowHDR = false;
                    previewCam.allowMSAA = false;
                    var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
                    camData.renderPostProcessing = false;
                    camData.renderShadows = false;

                    var keyGo = new GameObject("KeyLight");
                    keyGo.transform.SetParent(stageRoot.transform, false);
                    keyGo.transform.rotation = Quaternion.Euler(46f, -38f, 0f);
                    var keyLight = keyGo.AddComponent<Light>();
                    keyLight.type = LightType.Directional;
                    keyLight.color = new Color(1.0f, 0.96f, 0.88f);
                    keyLight.intensity = 1.45f;
                    keyLight.cullingMask = 1 << PreviewLayer;
                    keyLight.shadows = LightShadows.None;

                    var fillGo = new GameObject("FillLight");
                    fillGo.transform.SetParent(stageRoot.transform, false);
                    fillGo.transform.rotation = Quaternion.Euler(24f, 140f, 0f);
                    var fillLight = fillGo.AddComponent<Light>();
                    fillLight.type = LightType.Directional;
                    fillLight.color = new Color(0.68f, 0.78f, 0.92f);
                    fillLight.intensity = 0.65f;
                    fillLight.cullingMask = 1 << PreviewLayer;
                    fillLight.shadows = LightShadows.None;

                    rt = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32)
                    {
                        antiAliasing = 1,
                        useMipMap = false
                    };
                    rt.Create();
                    previewCam.targetTexture = rt;
                }

                for (int i = 0; i < allTypes.Length; i++)
                {
                    BuildingType bt = allTypes[i];
                    Texture2D tex = null;
                    try
                    {
                        if (canUseGpu && previewCam != null && rt != null && factory != null)
                            tex = TryRenderIsometric3D(factory, stageRoot.transform, previewCam, rt, bt, size);

                        if (tex == null)
                            tex = RenderStylizedEmblemCpu(bt, size);

                        byte[] pngBytes = ImageConversion.EncodeToPNG(tex);
                        string fileName = $"Icon_{bt}.png";
                        string diskPath = Path.Combine(diskDir, fileName);
                        File.WriteAllBytes(diskPath, pngBytes);
                        bakedCount++;

                        if (isAssetPath)
                            generatedAssetPaths.Add($"{normOutDir}/{fileName}");
                    }
                    finally
                    {
                        if (tex != null)
                            UnityEngine.Object.DestroyImmediate(tex);
                    }
                }
            }
            finally
            {
                if (previewCam != null)
                    previewCam.targetTexture = null;
                if (rt != null)
                {
                    rt.Release();
                    UnityEngine.Object.DestroyImmediate(rt);
                }
                if (stageRoot != null)
                    UnityEngine.Object.DestroyImmediate(stageRoot);
            }

            if (isAssetPath && generatedAssetPaths.Count > 0)
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                for (int i = 0; i < generatedAssetPaths.Count; i++)
                {
                    string assetPath = generatedAssetPaths[i];
                    var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                    if (importer == null)
                    {
                        AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
                        importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                    }
                    if (importer == null) continue;

                    bool dirty = false;
                    if (importer.textureType != TextureImporterType.Sprite)
                    {
                        importer.textureType = TextureImporterType.Sprite;
                        dirty = true;
                    }
                    if (importer.spriteImportMode != SpriteImportMode.Single)
                    {
                        importer.spriteImportMode = SpriteImportMode.Single;
                        dirty = true;
                    }
                    if (!importer.alphaIsTransparency)
                    {
                        importer.alphaIsTransparency = true;
                        dirty = true;
                    }
                    if (importer.mipmapEnabled)
                    {
                        importer.mipmapEnabled = false;
                        dirty = true;
                    }

                    if (dirty)
                        importer.SaveAndReimport();
                    else if (AssetDatabase.LoadAssetAtPath<Sprite>(assetPath) == null)
                        AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
                }
            }

            return bakedCount;
        }

        [MenuItem("Where Kingdoms Grow/Bake Building Thumbnails (25 Icons)")]
        public static void BakeBuildingThumbnailsMenu()
        {
            int count = BakeAllBuildingThumbnails();
            Debug.Log($"[WKG] ThumbnailBaker generated {count} building icon(s) into {ThumbnailsOutputDir}.");
            EditorUtility.DisplayDialog(
                "Where Kingdoms Grow — Bake Building Thumbnails",
                $"Đã xuất {count} biểu tượng công trình (Sprite PNG) tại:\n{ThumbnailsOutputDir}",
                "OK");
        }

        /// <summary>
        /// Unity batchmode entrypoint: -executeMethod WhereKingdomsGrow.Editor.ThumbnailBaker.BatchBakeThumbnails
        /// </summary>
        public static void BatchBakeThumbnails()
        {
            int count = BakeAllBuildingThumbnails();
            AssetDatabase.SaveAssets();
            Debug.Log($"[WKG] BatchBakeThumbnails completed: {count} icon(s) generated in {ThumbnailsOutputDir}.");
        }

        // ==================== GRAPHICAL 3D ISOMETRIC RENDERER ====================

        private static Texture2D TryRenderIsometric3D(
            VietnameseModelFactory factory,
            Transform stageRoot,
            Camera previewCam,
            RenderTexture rt,
            BuildingType bt,
            int size)
        {
            BuildingVisualHandle handle = null;
            RenderTexture prevActive = RenderTexture.active;
            try
            {
                var inst = new BuildingInstance
                {
                    Id = 9000 + (int)bt,
                    Type = bt,
                    IsConstructed = true,
                    BuildWorkDone = 10f,
                    BuildWorkRequired = 10f,
                    IsCropPlanted = bt == BuildingType.RicePaddy,
                    CropGrowth = bt == BuildingType.RicePaddy ? 0.78f : 0f
                };

                handle = factory.CreateBuildingVisual(inst, stageRoot);
                handle.transform.localPosition = Vector3.zero;
                handle.transform.localRotation = Quaternion.identity;

                if (handle.SelectionRing != null) handle.SelectionRing.SetActive(false);
                if (handle.SmokeVfx != null) handle.SmokeVfx.gameObject.SetActive(false);
                if (handle.WarmLight != null) handle.WarmLight.enabled = false;

                SetLayerRecursive(handle.gameObject, PreviewLayer);

                var renderers = handle.GetComponentsInChildren<Renderer>(false);
                bool hasBounds = false;
                Bounds b = default;
                for (int i = 0; i < renderers.Length; i++)
                {
                    if (renderers[i] is ParticleSystemRenderer) continue;
                    if (!hasBounds)
                    {
                        b = renderers[i].bounds;
                        hasBounds = true;
                    }
                    else
                    {
                        b.Encapsulate(renderers[i].bounds);
                    }
                }

                if (!hasBounds)
                    return null;

                Vector3 isoDir = new Vector3(0.72f, 0.56f, 0.72f).normalized;
                float radius = Mathf.Max(1.4f, b.extents.magnitude);
                previewCam.transform.position = b.center + isoDir * (radius * 3.0f + 4.0f);
                previewCam.transform.LookAt(b.center, Vector3.up);
                previewCam.orthographicSize = Mathf.Max(b.extents.x, b.extents.y, b.extents.z) * 1.48f;

                previewCam.Render();

                RenderTexture.active = rt;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false);
                tex.ReadPixels(new Rect(0, 0, size, size), 0, 0);
                tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);

                // Guard against blank renders on headless or unsupported preview contexts
                var px = tex.GetPixels32();
                int visiblePixels = 0;
                for (int p = 0; p < px.Length; p++)
                {
                    if (px[p].a > 16) visiblePixels++;
                }

                if (visiblePixels < (size * size) / 60)
                {
                    UnityEngine.Object.DestroyImmediate(tex);
                    return null;
                }

                return tex;
            }
            catch (Exception)
            {
                return null;
            }
            finally
            {
                RenderTexture.active = prevActive;
                if (handle != null)
                    UnityEngine.Object.DestroyImmediate(handle.gameObject);
            }
        }

        private static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            Transform t = go.transform;
            for (int i = 0; i < t.childCount; i++)
                SetLayerRecursive(t.GetChild(i).gameObject, layer);
        }

        // ==================== HEADLESS CPU 2D VIETNAMESE EMBLEM RENDERER ====================

        private static readonly Color ColDarkFrame = new Color(0.14f, 0.09f, 0.06f, 1f);
        private static readonly Color ColGoldRim = new Color(0.84f, 0.66f, 0.28f, 1f);
        private static readonly Color ColTerracotta = new Color(0.78f, 0.28f, 0.18f, 1f);
        private static readonly Color ColTerracottaHi = new Color(0.90f, 0.38f, 0.24f, 1f);
        private static readonly Color ColThatch = new Color(0.84f, 0.69f, 0.36f, 1f);
        private static readonly Color ColWood = new Color(0.56f, 0.36f, 0.20f, 1f);
        private static readonly Color ColDarkWood = new Color(0.32f, 0.19f, 0.11f, 1f);
        private static readonly Color ColPlaster = new Color(0.93f, 0.88f, 0.76f, 1f);
        private static readonly Color ColMud = new Color(0.78f, 0.66f, 0.48f, 1f);
        private static readonly Color ColStone = new Color(0.64f, 0.63f, 0.60f, 1f);
        private static readonly Color ColIron = new Color(0.42f, 0.46f, 0.54f, 1f);
        private static readonly Color ColBamboo = new Color(0.44f, 0.68f, 0.28f, 1f);
        private static readonly Color ColLeaf = new Color(0.26f, 0.56f, 0.24f, 1f);
        private static readonly Color ColWater = new Color(0.22f, 0.58f, 0.72f, 1f);
        private static readonly Color ColFire = new Color(1.00f, 0.58f, 0.14f, 1f);
        private static readonly Color ColFlameCore = new Color(1.00f, 0.88f, 0.32f, 1f);
        private static readonly Color ColRedLantern = new Color(0.90f, 0.22f, 0.16f, 1f);
        private static readonly Color ColSmoke = new Color(0.88f, 0.89f, 0.92f, 0.78f);

        private static Texture2D RenderStylizedEmblemCpu(BuildingType bt, int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false);
            var canvas = new Color[size * size];

            BuildingCategory cat = BuildingCatalog.TryGet(bt, out var def)
                ? def.Category
                : BuildingCategory.Housing;

            Color bgTop;
            Color bgBot;
            switch (cat)
            {
                case BuildingCategory.Housing:
                    bgTop = new Color(0.30f, 0.18f, 0.13f, 1f);
                    bgBot = new Color(0.16f, 0.10f, 0.08f, 1f);
                    break;
                case BuildingCategory.Food:
                    bgTop = new Color(0.17f, 0.30f, 0.19f, 1f);
                    bgBot = new Color(0.09f, 0.17f, 0.11f, 1f);
                    break;
                case BuildingCategory.Resource:
                    bgTop = new Color(0.26f, 0.21f, 0.15f, 1f);
                    bgBot = new Color(0.14f, 0.11f, 0.08f, 1f);
                    break;
                default: // Defense
                    bgTop = new Color(0.30f, 0.15f, 0.15f, 1f);
                    bgBot = new Color(0.15f, 0.08f, 0.09f, 1f);
                    break;
            }

            // 1. Rounded dark frame with gilded inner rim & warm radial glow
            float half = (size - 1) * 0.5f;
            float cornerR = size * 0.16f;
            float innerHalf = half - size * 0.03f - cornerR;
            float rimThickness = Mathf.Max(1.8f, size * 0.025f);
            float frameThickness = Mathf.Max(3.0f, size * 0.052f);

            for (int y = 0; y < size; y++)
            {
                float ny = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    float nx = x / (float)(size - 1);
                    float dx = Mathf.Max(0f, Mathf.Abs(x - half) - innerHalf);
                    float dy = Mathf.Max(0f, Mathf.Abs(y - half) - innerHalf);
                    float sdf = Mathf.Sqrt(dx * dx + dy * dy) - cornerR;

                    if (sdf > 1f)
                    {
                        canvas[y * size + x] = new Color(0f, 0f, 0f, 0f);
                        continue;
                    }

                    float radial = Mathf.Clamp01(1f - Vector2.Distance(new Vector2(nx, ny), new Vector2(0.5f, 0.58f)) * 1.15f);
                    Color c = Color.Lerp(bgBot, bgTop, ny * 0.7f + radial * 0.3f);

                    if (sdf > -rimThickness)
                        c = ColDarkFrame;
                    else if (sdf > -frameThickness)
                        c = ColGoldRim;

                    c.a = Mathf.Clamp01(1f - sdf);
                    canvas[y * size + x] = c;
                }
            }

            // 2. Ground shadow bar inside emblem
            DrawRect(canvas, size, 0.14f, 0.16f, 0.86f, 0.22f, new Color(0.08f, 0.06f, 0.05f, 0.55f));

            // 3. Building-specific authentic Vietnamese architectural motif
            DrawBuildingMotif(canvas, size, bt);

            var pixels32 = new Color32[size * size];
            for (int i = 0; i < canvas.Length; i++)
                pixels32[i] = canvas[i];

            tex.SetPixels32(pixels32);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            return tex;
        }

        private static void DrawBuildingMotif(Color[] c, int s, BuildingType bt)
        {
            switch (bt)
            {
                case BuildingType.Campfire:
                    DrawRect(c, s, 0.24f, 0.22f, 0.76f, 0.30f, ColStone);
                    DrawRect(c, s, 0.28f, 0.28f, 0.72f, 0.36f, ColDarkWood);
                    DrawTriangle(c, s, 0.50f, 0.80f, 0.27f, 0.33f, 0.73f, 0.33f, ColFire);
                    DrawTriangle(c, s, 0.50f, 0.68f, 0.36f, 0.34f, 0.64f, 0.34f, ColFlameCore);
                    DrawCircle(c, s, 0.50f, 0.84f, 0.05f, ColSmoke);
                    break;

                case BuildingType.ThatchHut:
                    DrawRect(c, s, 0.24f, 0.20f, 0.76f, 0.48f, ColMud);
                    DrawRect(c, s, 0.43f, 0.20f, 0.57f, 0.39f, ColDarkWood);
                    DrawCurvedRoof(c, s, 0.50f, 0.46f, 0.68f, 0.27f, 0.03f, ColThatch, ColGoldRim);
                    break;

                case BuildingType.TileHouse:
                    DrawRect(c, s, 0.20f, 0.19f, 0.80f, 0.25f, ColTerracotta * 0.85f);
                    DrawRect(c, s, 0.23f, 0.25f, 0.77f, 0.50f, ColPlaster);
                    DrawRect(c, s, 0.42f, 0.25f, 0.58f, 0.44f, ColDarkWood);
                    DrawRect(c, s, 0.28f, 0.34f, 0.37f, 0.43f, ColWood);
                    DrawRect(c, s, 0.63f, 0.34f, 0.72f, 0.43f, ColWood);
                    DrawCurvedRoof(c, s, 0.50f, 0.49f, 0.72f, 0.26f, 0.06f, ColTerracotta, ColGoldRim);
                    break;

                case BuildingType.CommunalHouse:
                    DrawRect(c, s, 0.16f, 0.18f, 0.84f, 0.26f, ColStone);
                    DrawRect(c, s, 0.24f, 0.26f, 0.76f, 0.47f, new Color(0.64f, 0.22f, 0.15f, 1f));
                    DrawRect(c, s, 0.40f, 0.26f, 0.60f, 0.44f, ColGoldRim);
                    DrawCurvedRoof(c, s, 0.50f, 0.46f, 0.76f, 0.20f, 0.08f, ColTerracotta, ColGoldRim);
                    DrawCurvedRoof(c, s, 0.50f, 0.64f, 0.52f, 0.17f, 0.06f, ColTerracottaHi, ColGoldRim);
                    break;

                case BuildingType.VillageWell:
                    // Stone circular well on left + lush banyan tree on right
                    DrawRect(c, s, 0.18f, 0.20f, 0.48f, 0.37f, ColStone);
                    DrawRect(c, s, 0.22f, 0.34f, 0.44f, 0.39f, ColWater);
                    DrawRect(c, s, 0.58f, 0.20f, 0.68f, 0.52f, ColDarkWood);
                    DrawCircle(c, s, 0.62f, 0.64f, 0.19f, ColLeaf);
                    DrawCircle(c, s, 0.48f, 0.60f, 0.13f, ColBamboo);
                    DrawCircle(c, s, 0.72f, 0.58f, 0.12f, ColLeaf);
                    break;

                case BuildingType.TeaHouse:
                    DrawRect(c, s, 0.22f, 0.20f, 0.78f, 0.26f, ColWood);
                    DrawRect(c, s, 0.26f, 0.26f, 0.31f, 0.50f, ColDarkWood);
                    DrawRect(c, s, 0.69f, 0.26f, 0.74f, 0.50f, ColDarkWood);
                    DrawRect(c, s, 0.34f, 0.26f, 0.66f, 0.37f, ColDarkWood);
                    DrawCurvedRoof(c, s, 0.50f, 0.49f, 0.72f, 0.26f, 0.07f, ColTerracotta, ColGoldRim);
                    DrawCircle(c, s, 0.32f, 0.45f, 0.045f, ColRedLantern);
                    DrawCircle(c, s, 0.68f, 0.45f, 0.045f, ColRedLantern);
                    break;

                case BuildingType.VillageMarket:
                    DrawRect(c, s, 0.16f, 0.19f, 0.84f, 0.25f, ColStone);
                    DrawRect(c, s, 0.20f, 0.25f, 0.46f, 0.40f, ColWood);
                    DrawRect(c, s, 0.54f, 0.25f, 0.80f, 0.40f, ColWood);
                    DrawRect(c, s, 0.17f, 0.48f, 0.49f, 0.60f, ColRedLantern);
                    DrawRect(c, s, 0.51f, 0.48f, 0.83f, 0.60f, ColWater);
                    DrawRect(c, s, 0.34f, 0.62f, 0.66f, 0.73f, ColGoldRim);
                    break;

                case BuildingType.RiverTradeDock:
                    DrawRect(c, s, 0.12f, 0.16f, 0.88f, 0.32f, ColWater);
                    DrawRect(c, s, 0.18f, 0.30f, 0.82f, 0.38f, ColWood);
                    DrawRect(c, s, 0.24f, 0.16f, 0.29f, 0.34f, ColDarkWood);
                    DrawRect(c, s, 0.71f, 0.16f, 0.76f, 0.34f, ColDarkWood);
                    DrawRect(c, s, 0.22f, 0.38f, 0.54f, 0.56f, ColPlaster);
                    DrawCurvedRoof(c, s, 0.38f, 0.55f, 0.42f, 0.18f, 0.05f, ColTerracotta, ColGoldRim);
                    // Merchant sail accent on river side
                    DrawTriangle(c, s, 0.70f, 0.77f, 0.59f, 0.42f, 0.81f, 0.42f, ColThatch);
                    break;

                case BuildingType.ForagerHut:
                    DrawRect(c, s, 0.20f, 0.20f, 0.62f, 0.45f, ColMud);
                    DrawCurvedRoof(c, s, 0.41f, 0.44f, 0.52f, 0.24f, 0.03f, ColThatch, ColBamboo);
                    DrawCircle(c, s, 0.72f, 0.33f, 0.13f, ColLeaf);
                    DrawCircle(c, s, 0.69f, 0.36f, 0.035f, ColRedLantern);
                    DrawCircle(c, s, 0.76f, 0.31f, 0.035f, ColRedLantern);
                    DrawCircle(c, s, 0.73f, 0.39f, 0.032f, ColRedLantern);
                    break;

                case BuildingType.FishingDock:
                    DrawRect(c, s, 0.12f, 0.16f, 0.88f, 0.33f, ColWater);
                    DrawRect(c, s, 0.18f, 0.31f, 0.76f, 0.38f, ColWood);
                    DrawRect(c, s, 0.22f, 0.38f, 0.50f, 0.55f, ColMud);
                    DrawCurvedRoof(c, s, 0.36f, 0.54f, 0.38f, 0.18f, 0.03f, ColThatch, ColGoldRim);
                    DrawRect(c, s, 0.58f, 0.22f, 0.82f, 0.29f, ColDarkWood);
                    break;

                case BuildingType.RicePaddy:
                    DrawRect(c, s, 0.16f, 0.20f, 0.84f, 0.76f, ColMud);
                    DrawRect(c, s, 0.21f, 0.25f, 0.79f, 0.71f, ColWater);
                    for (int row = 0; row < 4; row++)
                    {
                        float ry = 0.30f + row * 0.11f;
                        for (int col = 0; col < 5; col++)
                        {
                            float rx = 0.28f + col * 0.11f;
                            Color stalkCol = (row + col) % 2 == 0 ? ColBamboo : ColGoldRim;
                            DrawRect(c, s, rx - 0.025f, ry - 0.02f, rx + 0.025f, ry + 0.06f, stalkCol);
                        }
                    }
                    break;

                case BuildingType.RiceMill:
                    DrawRect(c, s, 0.20f, 0.20f, 0.62f, 0.48f, ColPlaster);
                    DrawCurvedRoof(c, s, 0.41f, 0.47f, 0.52f, 0.23f, 0.05f, ColTerracotta, ColGoldRim);
                    DrawCircle(c, s, 0.70f, 0.35f, 0.14f, ColStone);
                    DrawCircle(c, s, 0.70f, 0.35f, 0.05f, ColDarkWood);
                    break;

                case BuildingType.VillageKitchen:
                    DrawRect(c, s, 0.22f, 0.20f, 0.74f, 0.48f, ColPlaster);
                    DrawRect(c, s, 0.64f, 0.26f, 0.74f, 0.70f, ColStone);
                    DrawCurvedRoof(c, s, 0.46f, 0.47f, 0.60f, 0.23f, 0.05f, ColTerracotta, ColGoldRim);
                    DrawRect(c, s, 0.38f, 0.22f, 0.54f, 0.34f, ColFire);
                    DrawCircle(c, s, 0.70f, 0.77f, 0.05f, ColSmoke);
                    DrawCircle(c, s, 0.74f, 0.84f, 0.045f, ColSmoke);
                    break;

                case BuildingType.BuffaloBarn:
                    DrawRect(c, s, 0.18f, 0.20f, 0.82f, 0.46f, ColMud);
                    DrawCurvedRoof(c, s, 0.50f, 0.45f, 0.72f, 0.25f, 0.03f, ColThatch, ColWood);
                    // Iconic water buffalo head & sweeping crescent horns in doorway
                    DrawCircle(c, s, 0.50f, 0.31f, 0.09f, new Color(0.24f, 0.25f, 0.28f, 1f));
                    DrawRect(c, s, 0.34f, 0.36f, 0.66f, 0.41f, ColPlaster);
                    break;

                case BuildingType.WoodcutterCamp:
                    DrawRect(c, s, 0.18f, 0.20f, 0.58f, 0.46f, ColMud);
                    DrawCurvedRoof(c, s, 0.38f, 0.45f, 0.50f, 0.23f, 0.03f, ColThatch, ColWood);
                    // Stacked logs & bamboo stalks
                    DrawCircle(c, s, 0.69f, 0.27f, 0.07f, ColWood);
                    DrawCircle(c, s, 0.78f, 0.27f, 0.07f, ColWood);
                    DrawCircle(c, s, 0.73f, 0.36f, 0.07f, ColDarkWood);
                    break;

                case BuildingType.FirewoodYard:
                    DrawRect(c, s, 0.22f, 0.20f, 0.78f, 0.30f, ColWood);
                    DrawTriangle(c, s, 0.50f, 0.68f, 0.24f, 0.28f, 0.76f, 0.28f, ColDarkWood);
                    DrawTriangle(c, s, 0.50f, 0.56f, 0.34f, 0.30f, 0.66f, 0.30f, ColFire);
                    break;

                case BuildingType.Storehouse:
                    DrawRect(c, s, 0.18f, 0.19f, 0.82f, 0.26f, ColStone);
                    DrawRect(c, s, 0.21f, 0.26f, 0.79f, 0.52f, ColWood);
                    DrawRect(c, s, 0.40f, 0.26f, 0.60f, 0.46f, ColDarkWood);
                    DrawCurvedRoof(c, s, 0.50f, 0.51f, 0.74f, 0.25f, 0.05f, ColThatch, ColDarkWood);
                    break;

                case BuildingType.Sawmill:
                    DrawRect(c, s, 0.20f, 0.20f, 0.64f, 0.46f, ColWood);
                    DrawCurvedRoof(c, s, 0.42f, 0.45f, 0.54f, 0.22f, 0.03f, ColThatch, ColDarkWood);
                    DrawRect(c, s, 0.58f, 0.24f, 0.84f, 0.31f, ColThatch);
                    DrawRect(c, s, 0.58f, 0.33f, 0.84f, 0.40f, ColGoldRim);
                    break;

                case BuildingType.StoneQuarry:
                    DrawCircle(c, s, 0.38f, 0.36f, 0.18f, ColStone);
                    DrawCircle(c, s, 0.62f, 0.34f, 0.16f, ColStone * 0.88f);
                    DrawCircle(c, s, 0.50f, 0.48f, 0.16f, ColStone * 1.06f);
                    DrawRect(c, s, 0.52f, 0.44f, 0.64f, 0.56f, ColIron);
                    break;

                case BuildingType.Blacksmith:
                    DrawRect(c, s, 0.20f, 0.20f, 0.66f, 0.48f, ColPlaster);
                    DrawRect(c, s, 0.60f, 0.24f, 0.72f, 0.72f, ColStone);
                    DrawCurvedRoof(c, s, 0.44f, 0.47f, 0.58f, 0.22f, 0.05f, ColTerracotta, ColIron);
                    DrawRect(c, s, 0.32f, 0.22f, 0.54f, 0.34f, ColIron);
                    DrawCircle(c, s, 0.68f, 0.79f, 0.05f, ColSmoke);
                    DrawCircle(c, s, 0.44f, 0.36f, 0.045f, ColFire);
                    break;

                case BuildingType.TailorWorkshop:
                    DrawRect(c, s, 0.18f, 0.20f, 0.58f, 0.48f, ColPlaster);
                    DrawCurvedRoof(c, s, 0.38f, 0.47f, 0.50f, 0.22f, 0.05f, ColTerracotta, ColGoldRim);
                    DrawRect(c, s, 0.62f, 0.24f, 0.71f, 0.56f, ColWater);
                    DrawRect(c, s, 0.73f, 0.26f, 0.82f, 0.56f, ColRedLantern);
                    DrawRect(c, s, 0.59f, 0.54f, 0.85f, 0.58f, ColDarkWood);
                    break;

                case BuildingType.WoodenBridge:
                    DrawRect(c, s, 0.12f, 0.16f, 0.88f, 0.36f, ColWater);
                    DrawRect(c, s, 0.24f, 0.18f, 0.30f, 0.46f, ColDarkWood);
                    DrawRect(c, s, 0.70f, 0.18f, 0.76f, 0.46f, ColDarkWood);
                    // Arched bridge deck + handrail
                    for (int i = 0; i < 12; i++)
                    {
                        float t0 = i / 12f;
                        float t1 = (i + 1) / 12f;
                        float x0 = Mathf.Lerp(0.14f, 0.86f, t0);
                        float x1 = Mathf.Lerp(0.14f, 0.86f, t1);
                        float arch = Mathf.Sin((t0 + t1) * 0.5f * Mathf.PI) * 0.12f;
                        DrawRect(c, s, x0, 0.38f + arch, x1, 0.46f + arch, ColWood);
                        DrawRect(c, s, x0, 0.54f + arch, x1, 0.58f + arch, ColThatch);
                    }
                    break;

                case BuildingType.BambooPalisade:
                    for (int i = 0; i < 6; i++)
                    {
                        float bx = 0.20f + i * 0.11f;
                        float top = 0.68f + (i % 2) * 0.06f;
                        DrawRect(c, s, bx, 0.20f, bx + 0.06f, top, i % 2 == 0 ? ColBamboo : ColLeaf);
                        DrawTriangle(c, s, bx + 0.03f, top + 0.07f, bx, top, bx + 0.06f, top, ColBamboo);
                    }
                    DrawRect(c, s, 0.16f, 0.38f, 0.84f, 0.45f, ColThatch);
                    break;

                case BuildingType.VillageGate:
                    DrawRect(c, s, 0.20f, 0.20f, 0.36f, 0.56f, ColPlaster);
                    DrawRect(c, s, 0.64f, 0.20f, 0.80f, 0.56f, ColPlaster);
                    DrawRect(c, s, 0.20f, 0.52f, 0.80f, 0.62f, ColDarkWood);
                    DrawRect(c, s, 0.38f, 0.53f, 0.62f, 0.61f, ColGoldRim);
                    DrawCurvedRoof(c, s, 0.50f, 0.61f, 0.72f, 0.21f, 0.07f, ColTerracotta, ColGoldRim);
                    break;

                case BuildingType.Watchtower:
                    DrawRect(c, s, 0.32f, 0.20f, 0.38f, 0.62f, ColDarkWood);
                    DrawRect(c, s, 0.62f, 0.20f, 0.68f, 0.62f, ColDarkWood);
                    DrawRect(c, s, 0.28f, 0.46f, 0.72f, 0.58f, ColWood);
                    DrawRect(c, s, 0.32f, 0.34f, 0.68f, 0.39f, ColThatch);
                    DrawCurvedRoof(c, s, 0.50f, 0.61f, 0.56f, 0.22f, 0.06f, ColTerracotta, ColGoldRim);
                    break;
            }
        }

        private static void DrawCurvedRoof(
            Color[] canvas,
            int size,
            float cx,
            float baseY,
            float width,
            float height,
            float eaveLift,
            Color roofCol,
            Color ridgeCol)
        {
            float halfW = width * 0.5f;
            int minY = Mathf.Max(0, Mathf.FloorToInt(baseY * size));
            int maxY = Mathf.Min(size - 1, Mathf.CeilToInt((baseY + height + eaveLift) * size));
            int minX = Mathf.Max(0, Mathf.FloorToInt((cx - halfW) * size));
            int maxX = Mathf.Min(size - 1, Mathf.CeilToInt((cx + halfW) * size));

            for (int py = minY; py <= maxY; py++)
            {
                float ny = py / (float)(size - 1);
                for (int px = minX; px <= maxX; px++)
                {
                    float nx = px / (float)(size - 1);
                    float distN = Mathf.Abs(nx - cx) / Mathf.Max(0.001f, halfW);
                    if (distN > 1f) continue;

                    // Sweeping upturned Vietnamese eaves (Mái Đao Cong)
                    float bottomCurve = baseY + eaveLift * distN * distN;
                    float topCurve = baseY + height * Mathf.Pow(1f - distN, 0.85f) + eaveLift * distN * distN * 0.6f;

                    if (ny >= bottomCurve && ny <= topCurve)
                    {
                        float shade = Mathf.Lerp(0.88f, 1.08f, (ny - bottomCurve) / Mathf.Max(0.01f, topCurve - bottomCurve));
                        Color col = (topCurve - ny) < 0.024f ? ridgeCol : new Color(roofCol.r * shade, roofCol.g * shade, roofCol.b * shade, 1f);
                        BlendPixel(canvas, size, px, py, col);
                    }
                }
            }
        }

        private static void DrawRect(Color[] canvas, int size, float x0, float y0, float x1, float y1, Color col)
        {
            int ix0 = Mathf.Clamp(Mathf.FloorToInt(x0 * size), 0, size - 1);
            int ix1 = Mathf.Clamp(Mathf.CeilToInt(x1 * size), 0, size - 1);
            int iy0 = Mathf.Clamp(Mathf.FloorToInt(y0 * size), 0, size - 1);
            int iy1 = Mathf.Clamp(Mathf.CeilToInt(y1 * size), 0, size - 1);

            for (int y = iy0; y <= iy1; y++)
                for (int x = ix0; x <= ix1; x++)
                    BlendPixel(canvas, size, x, y, col);
        }

        private static void DrawCircle(Color[] canvas, int size, float cx, float cy, float radius, Color col)
        {
            int ix0 = Mathf.Clamp(Mathf.FloorToInt((cx - radius) * size) - 1, 0, size - 1);
            int ix1 = Mathf.Clamp(Mathf.CeilToInt((cx + radius) * size) + 1, 0, size - 1);
            int iy0 = Mathf.Clamp(Mathf.FloorToInt((cy - radius) * size) - 1, 0, size - 1);
            int iy1 = Mathf.Clamp(Mathf.CeilToInt((cy + radius) * size) + 1, 0, size - 1);

            float inv = 1f / (size - 1);
            for (int y = iy0; y <= iy1; y++)
            {
                float ny = y * inv;
                for (int x = ix0; x <= ix1; x++)
                {
                    float nx = x * inv;
                    float d = Mathf.Sqrt((nx - cx) * (nx - cx) + (ny - cy) * (ny - cy));
                    float aa = Mathf.Clamp01((radius - d) * size * 0.9f + 0.5f);
                    if (aa > 0f)
                        BlendPixel(canvas, size, x, y, new Color(col.r, col.g, col.b, col.a * aa));
                }
            }
        }

        private static void DrawTriangle(
            Color[] canvas,
            int size,
            float ax, float ay,
            float bx, float by,
            float cx, float cy,
            Color col)
        {
            float minX = Mathf.Min(ax, Mathf.Min(bx, cx));
            float maxX = Mathf.Max(ax, Mathf.Max(bx, cx));
            float minY = Mathf.Min(ay, Mathf.Min(by, cy));
            float maxY = Mathf.Max(ay, Mathf.Max(by, cy));

            int ix0 = Mathf.Clamp(Mathf.FloorToInt(minX * size), 0, size - 1);
            int ix1 = Mathf.Clamp(Mathf.CeilToInt(maxX * size), 0, size - 1);
            int iy0 = Mathf.Clamp(Mathf.FloorToInt(minY * size), 0, size - 1);
            int iy1 = Mathf.Clamp(Mathf.CeilToInt(maxY * size), 0, size - 1);

            float inv = 1f / (size - 1);
            for (int y = iy0; y <= iy1; y++)
            {
                float py = y * inv;
                for (int x = ix0; x <= ix1; x++)
                {
                    float px = x * inv;
                    if (PointInTriangle(px, py, ax, ay, bx, by, cx, cy))
                        BlendPixel(canvas, size, x, y, col);
                }
            }
        }

        private static bool PointInTriangle(float px, float py, float ax, float ay, float bx, float by, float cx, float cy)
        {
            float d1 = (px - bx) * (ay - by) - (ax - bx) * (py - by);
            float d2 = (px - cx) * (by - cy) - (bx - cx) * (py - cy);
            float d3 = (px - ax) * (cy - ay) - (cx - ax) * (py - ay);
            bool hasNeg = (d1 < 0f) || (d2 < 0f) || (d3 < 0f);
            bool hasPos = (d1 > 0f) || (d2 > 0f) || (d3 > 0f);
            return !(hasNeg && hasPos);
        }

        private static void BlendPixel(Color[] canvas, int size, int x, int y, Color src)
        {
            int idx = y * size + x;
            Color dst = canvas[idx];
            if (dst.a <= 0.001f) return; // Clip cleanly inside rounded emblem mask

            float a = Mathf.Clamp01(src.a);
            canvas[idx] = new Color(
                dst.r * (1f - a) + src.r * a,
                dst.g * (1f - a) + src.g * a,
                dst.b * (1f - a) + src.b * a,
                dst.a);
        }

        // ==================== PATH HELPERS ====================

        private static string ResolveDiskDirectory(string dirPath)
        {
            if (Path.IsPathRooted(dirPath))
                return dirPath;

            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            return Path.Combine(projectRoot, dirPath.Replace("/", Path.DirectorySeparatorChar.ToString()));
        }

        private static void EnsureAssetFolder(string assetPath)
        {
            string norm = assetPath.Replace("\\", "/").TrimEnd('/');
            if (string.IsNullOrEmpty(norm) || AssetDatabase.IsValidFolder(norm))
                return;

            string parent = Path.GetDirectoryName(norm)?.Replace("\\", "/");
            string name = Path.GetFileName(norm);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
                EnsureAssetFolder(parent);
            if (!string.IsNullOrEmpty(parent) && !string.IsNullOrEmpty(name))
                AssetDatabase.CreateFolder(parent, name);
        }
    }
}
