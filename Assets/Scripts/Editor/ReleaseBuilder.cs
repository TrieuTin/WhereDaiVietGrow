using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace WhereKingdomsGrow.Editor
{
    /// <summary>
    /// Phase 5 Release Builder & Shader Stripping Guard!
    /// Ensures all custom URP shaders and runtime materials are bundled in Assets/Resources/Materials
    /// and registered in ProjectSettings/GraphicsSettings.asset (m_AlwaysIncludedShaders),
    /// and automates Windows x64 Standalone (.exe) builds both via MenuItem and -batchmode CLI.
    /// </summary>
    public static class ReleaseBuilder
    {
        public const string DefaultWindowsBuildPath = "Builds/Windows/WhereKingdomsGrow.exe";
        public const string BundledMaterialsDir = "Assets/Resources/Materials";

        private const string MainScenePath = "Assets/Scenes/MainScene.unity";
        private const string GraphicsSettingsAssetPath = "ProjectSettings/GraphicsSettings.asset";

        private readonly struct BundledMaterialSpec
        {
            public readonly string FileName;
            public readonly string ShaderName;
            public readonly string FallbackShaderAssetPath;
            public readonly bool AlwaysIncludeInGraphicsSettings;

            public BundledMaterialSpec(
                string fileName,
                string shaderName,
                string fallbackShaderAssetPath,
                bool alwaysIncludeInGraphicsSettings)
            {
                FileName = fileName;
                ShaderName = shaderName;
                FallbackShaderAssetPath = fallbackShaderAssetPath;
                AlwaysIncludeInGraphicsSettings = alwaysIncludeInGraphicsSettings;
            }
        }

        private static readonly BundledMaterialSpec[] BundledSpecs =
        {
            new BundledMaterialSpec(
                "WKG_StylizedVertexLit.mat",
                "WhereKingdomsGrow/URP/StylizedVertexLit",
                "Assets/Shaders/WKG_StylizedVertexLit.shader",
                alwaysIncludeInGraphicsSettings: true),
            new BundledMaterialSpec(
                "WKG_TerrainDesirePath.mat",
                "WhereKingdomsGrow/URP/TerrainDesirePath",
                "Assets/Shaders/WKG_TerrainDesirePath.shader",
                alwaysIncludeInGraphicsSettings: true),
            new BundledMaterialSpec(
                "WKG_StylizedWater.mat",
                "WhereKingdomsGrow/URP/StylizedWater",
                "Assets/Shaders/WKG_StylizedWater.shader",
                alwaysIncludeInGraphicsSettings: true),
            new BundledMaterialSpec(
                "WKG_UrpLit.mat",
                "Universal Render Pipeline/Lit",
                null,
                alwaysIncludeInGraphicsSettings: false),
            new BundledMaterialSpec(
                "WKG_UrpParticlesUnlit.mat",
                "Universal Render Pipeline/Particles/Unlit",
                null,
                alwaysIncludeInGraphicsSettings: false)
        };

        /// <summary>
        /// Creates/updates 5 reference Materials in Assets/Resources/Materials so Unity never strips
        /// runtime-constructed shaders, and registers the 3 custom WhereKingdomsGrow/URP/* shaders
        /// in ProjectSettings/GraphicsSettings.asset (m_AlwaysIncludedShaders).
        /// Returns the number of ensured material assets (5).
        /// </summary>
        public static int EnsureBuildShadersIncluded()
        {
            EnsureAssetFolder(BundledMaterialsDir);

            int ensuredCount = 0;
            bool dirtyAssets = false;
            var alwaysIncludeShaders = new List<Shader>(3);

            for (int i = 0; i < BundledSpecs.Length; i++)
            {
                BundledMaterialSpec spec = BundledSpecs[i];
                Shader shader = ResolveShader(spec.ShaderName, spec.FallbackShaderAssetPath);
                if (shader == null)
                {
                    Debug.LogError($"[WKG] ReleaseBuilder could not locate shader '{spec.ShaderName}' for '{spec.FileName}'.");
                    continue;
                }

                if (spec.AlwaysIncludeInGraphicsSettings)
                    alwaysIncludeShaders.Add(shader);

                string matPath = $"{BundledMaterialsDir}/{spec.FileName}";
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat == null)
                {
                    mat = new Material(shader)
                    {
                        name = Path.GetFileNameWithoutExtension(spec.FileName)
                    };
                    AssetDatabase.CreateAsset(mat, matPath);
                    dirtyAssets = true;
                }
                else if (mat.shader != shader)
                {
                    mat.shader = shader;
                    EditorUtility.SetDirty(mat);
                    dirtyAssets = true;
                }

                ensuredCount++;
            }

            if (RegisterAlwaysIncludedShaders(alwaysIncludeShaders))
                dirtyAssets = true;

            if (dirtyAssets)
                AssetDatabase.SaveAssets();

            return ensuredCount;
        }

        /// <summary>
        /// Runs project setup + shader bundling and builds MainScene.unity as a Windows x64 Standalone (.exe).
        /// </summary>
        public static BuildReport BuildWindows64(string outputExePath = DefaultWindowsBuildPath)
        {
            if (string.IsNullOrWhiteSpace(outputExePath))
                outputExePath = DefaultWindowsBuildPath;

            WhereKingdomsGrowSetup.BatchSetupProject();
            int bundledCount = EnsureBuildShadersIncluded();
            Debug.Log($"[WKG] ReleaseBuilder ensured {bundledCount} bundled shader materials before Windows x64 build.");

            string fullOutputPath = Path.IsPathRooted(outputExePath)
                ? outputExePath
                : Path.GetFullPath(outputExePath);

            string outputDir = Path.GetDirectoryName(fullOutputPath);
            if (!string.IsNullOrEmpty(outputDir) && !Directory.Exists(outputDir))
                Directory.CreateDirectory(outputDir);

            var buildOptions = new BuildPlayerOptions
            {
                scenes = new[] { MainScenePath },
                locationPathName = outputExePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(buildOptions);
            if (report != null)
            {
                BuildSummary summary = report.summary;
                Debug.Log(
                    $"[WKG] BuildWindows64 summary: result={summary.result}, " +
                    $"totalSize={summary.totalSize} bytes ({summary.totalSize / (1024f * 1024f):F2} MB), " +
                    $"totalTime={summary.totalTime.TotalSeconds:F1}s, " +
                    $"totalErrors={summary.totalErrors}, " +
                    $"outputPath={summary.outputPath}");
            }
            else
            {
                Debug.LogError($"[WKG] BuildWindows64 returned null BuildReport for '{outputExePath}'.");
            }

            return report;
        }

        [MenuItem("Where Kingdoms Grow/Build Windows x64 Standalone (.exe)")]
        public static void BatchBuildWindows64()
        {
            BuildReport report = BuildWindows64(DefaultWindowsBuildPath);
            if (report == null || report.summary.result != BuildResult.Succeeded)
            {
                string resultText = report != null ? report.summary.result.ToString() : "NullReport";
                int errorCount = report != null ? report.summary.totalErrors : -1;
                string failureMsg = $"[WKG] BatchBuildWindows64 failed: result={resultText}, totalErrors={errorCount}, output={DefaultWindowsBuildPath}";
                Debug.LogError(failureMsg);

                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
                else
                    throw new InvalidOperationException(failureMsg);
                return;
            }

            Debug.Log($"[WKG] BatchBuildWindows64 succeeded: {DefaultWindowsBuildPath}");
        }

        private static Shader ResolveShader(string shaderName, string fallbackAssetPath)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader != null)
                return shader;

            if (!string.IsNullOrEmpty(fallbackAssetPath))
                return AssetDatabase.LoadAssetAtPath<Shader>(fallbackAssetPath);

            return null;
        }

        private static bool RegisterAlwaysIncludedShaders(List<Shader> shaders)
        {
            if (shaders == null || shaders.Count == 0)
                return false;

            UnityEngine.Object[] gsAssets = AssetDatabase.LoadAllAssetsAtPath(GraphicsSettingsAssetPath);
            if (gsAssets == null || gsAssets.Length == 0 || gsAssets[0] == null)
            {
                Debug.LogWarning($"[WKG] Could not load '{GraphicsSettingsAssetPath}' to register Always Included Shaders.");
                return false;
            }

            var serializedGraphics = new SerializedObject(gsAssets[0]);
            SerializedProperty alwaysIncluded = serializedGraphics.FindProperty("m_AlwaysIncludedShaders");
            if (alwaysIncluded == null || !alwaysIncluded.isArray)
            {
                Debug.LogWarning("[WKG] GraphicsSettings property 'm_AlwaysIncludedShaders' was not found.");
                return false;
            }

            bool modified = false;
            for (int s = 0; s < shaders.Count; s++)
            {
                Shader shader = shaders[s];
                if (shader == null) continue;

                bool alreadyIncluded = false;
                for (int i = 0; i < alwaysIncluded.arraySize; i++)
                {
                    SerializedProperty element = alwaysIncluded.GetArrayElementAtIndex(i);
                    if (element != null && element.objectReferenceValue == shader)
                    {
                        alreadyIncluded = true;
                        break;
                    }
                }

                if (!alreadyIncluded)
                {
                    int insertIndex = alwaysIncluded.arraySize;
                    alwaysIncluded.InsertArrayElementAtIndex(insertIndex);
                    alwaysIncluded.GetArrayElementAtIndex(insertIndex).objectReferenceValue = shader;
                    modified = true;
                }
            }

            if (modified)
            {
                serializedGraphics.ApplyModifiedProperties();
                EditorUtility.SetDirty(gsAssets[0]);
            }

            return modified;
        }

        private static void EnsureAssetFolder(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath))
                return;

            string normalized = assetPath.Replace("\\", "/").TrimEnd('/');
            string parent = Path.GetDirectoryName(normalized)?.Replace("\\", "/");
            string folderName = Path.GetFileName(normalized);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
                EnsureAssetFolder(parent);
            if (!string.IsNullOrEmpty(parent) && !string.IsNullOrEmpty(folderName))
                AssetDatabase.CreateFolder(parent, folderName);
        }
    }
}
