using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using WhereKingdomsGrow.Runtime.Controllers;
using WhereKingdomsGrow.Runtime.Profiles;

namespace WhereKingdomsGrow.Editor
{
    /// <summary>
    /// 1-click Editor Auto-Setup (and Unity batchmode entrypoint) that creates:
    /// - Assets/Resources/VisualRegistry.asset (swappable 3D prefabs)
    /// - Assets/Resources/AudioLibrary.asset (swappable music & SFX)
    /// - Assets/Scenes/MainScene.unity (ready to press Play immediately!)
    /// </summary>
    public static class WhereKingdomsGrowSetup
    {
        private const string ResourcesDir = "Assets/Resources";
        private const string ScenesDir = "Assets/Scenes";
        private const string VisualAssetPath = "Assets/Resources/VisualRegistry.asset";
        private const string AudioAssetPath = "Assets/Resources/AudioLibrary.asset";
        private const string MainScenePath = "Assets/Scenes/MainScene.unity";

        [MenuItem("Where Kingdoms Grow/Setup Main Scene & Default Assets")]
        public static void SetupProjectMenu()
        {
            SetupProjectInternal(interactive: true);
        }

        public static void BatchSetupProject()
        {
            SetupProjectInternal(interactive: false);
            AssetDatabase.SaveAssets();
            Debug.Log("[WKG] BatchSetupProject completed successfully!");
        }

        private static void SetupProjectInternal(bool interactive)
        {
            EnsureFolder(ResourcesDir);
            EnsureFolder(ScenesDir);
            BlenderAssetBinder.EnsureBlenderFolders();

            // 1. Create or load swappable VisualRegistrySO
            var visualRegistry = AssetDatabase.LoadAssetAtPath<VisualRegistrySO>(VisualAssetPath);
            if (visualRegistry == null)
            {
                visualRegistry = ScriptableObject.CreateInstance<VisualRegistrySO>();
                AssetDatabase.CreateAsset(visualRegistry, VisualAssetPath);
            }

            // 2. Create or load swappable AudioLibrarySO
            var audioLibrary = AssetDatabase.LoadAssetAtPath<AudioLibrarySO>(AudioAssetPath);
            if (audioLibrary == null)
            {
                audioLibrary = ScriptableObject.CreateInstance<AudioLibrarySO>();
                AssetDatabase.CreateAsset(audioLibrary, AudioAssetPath);
            }

            // 3. Create clean MainScene.unity ready to hit Play!
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.4f;
            cam.farClipPlane = 380f;
            cam.fieldOfView = 46f;
            camGo.AddComponent<AudioListener>();
            var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camGo.AddComponent<SeamlessRtsCamera>();
            camGo.transform.position = new Vector3(114f, 22f, 106f);
            camGo.transform.LookAt(new Vector3(128f, 4f, 128f));

            var sunGo = new GameObject("SunLight");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.94f, 0.84f);
            sun.intensity = 1.45f;
            sun.shadows = LightShadows.Soft;
            sunGo.AddComponent<UniversalAdditionalLightData>();
            sunGo.transform.rotation = Quaternion.Euler(46f, 28f, 0f);

            var rootGo = new GameObject("WhereKingdomsGrowRoot");
            var bootstrap = rootGo.AddComponent<GameBootstrap>();
            bootstrap.VisualRegistry = visualRegistry;
            bootstrap.AudioLibrary = audioLibrary;
            bootstrap.DefaultSeedValue = 2026;
            bootstrap.DefaultPeacefulValue = false;

            EditorSceneManager.SaveScene(scene, MainScenePath);

            // Register MainScene as scene #0 in Build Settings
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(MainScenePath, true)
            };

            // Bundle all required URP & custom shaders so Standalone builds never strip them
            ReleaseBuilder.EnsureBuildShadersIncluded();

            // Bake default building thumbnail sprites if not generated yet
            if (!ThumbnailBaker.AreAllThumbnailsPresent())
                ThumbnailBaker.BakeAllBuildingThumbnails(visualRegistry);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            if (interactive)
            {
                EditorUtility.DisplayDialog(
                    "Where Kingdoms Grow — Làng Cổ Việt Nam",
                    "Đã khởi tạo MainScene.unity, VisualRegistry.asset và AudioLibrary.asset thành công!\nBạn chỉ cần bấm Play để trải nghiệm ngay.",
                    "Tuyệt vời!");
            }
        }

        private static void EnsureFolder(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath)) return;
            string parent = Path.GetDirectoryName(assetPath)?.Replace("\\", "/");
            string name = Path.GetFileName(assetPath);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }
    }
}
