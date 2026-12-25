using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using WhereKingdomsGrow.Core.Model;
using WhereKingdomsGrow.Editor;
using WhereKingdomsGrow.Runtime.Contracts;
using WhereKingdomsGrow.Runtime.Controllers;
using WhereKingdomsGrow.Runtime.Profiles;

namespace WhereKingdomsGrow.Tests
{
    /// <summary>
    /// Phase 5 Release Verification EditMode Test Suite (P5-2).
    /// Verifies procedural seasonal & festival Vietnamese folk music loops,
    /// shader-stripping protection via Resources/Materials, EditorBuildSettings MainScene entry,
    /// AudioLibrary.asset integrity, and QuitGame contract implementation.
    /// </summary>
    public class ReleaseVerificationTests
    {
        [Test]
        public void P5_01_SeasonalFolkMusic_SynthesizesAllFourSeasonsAndFestivalLoopsCleanly()
        {
            var allSeasons = (Season[])Enum.GetValues(typeof(Season));
            Assert.AreEqual(4, allSeasons.Length, "Expected exactly 4 Season enum values (Spring, Summer, Autumn, Winter).");

            var testGo = new GameObject("TempSeasonalFolkMusicTest");
            try
            {
                var audioController = testGo.AddComponent<AmbientAudioController>();
                audioController.Initialize(null);

                var musicChecks = new List<(Season Season, bool IsFestival, string Label)>
                {
                    (Season.Spring, false, "Spring"),
                    (Season.Summer, false, "Summer"),
                    (Season.Autumn, false, "Autumn"),
                    (Season.Winter, false, "Winter"),
                    (Season.Autumn, true,  "Autumn Festival")
                };

                var seenClips = new HashSet<AudioClip>();
                var seenNames = new HashSet<string>();

                for (int i = 0; i < musicChecks.Count; i++)
                {
                    var check = musicChecks[i];
                    audioController.SyncSeasonMusic(check.Season, check.IsFestival);

                    AudioClip clip = audioController.CurrentMusicClip;
                    Assert.IsNotNull(clip, $"CurrentMusicClip must not be null for {check.Label}.");
                    Assert.GreaterOrEqual(
                        clip.length,
                        4.0f,
                        $"Folk music loop for {check.Label} ('{clip.name}') must be >= 4.0s (actual: {clip.length:F2}s).");
                    Assert.Greater(clip.samples, 0, $"Folk music clip for {check.Label} ('{clip.name}') has zero PCM samples.");
                    Assert.GreaterOrEqual(clip.channels, 1, $"Folk music clip for {check.Label} ('{clip.name}') must have >= 1 channel.");

                    bool newRef = seenClips.Add(clip);
                    bool newName = !string.IsNullOrEmpty(clip.name) && seenNames.Add(clip.name);
                    Assert.IsTrue(
                        newRef || newName,
                        $"Folk music clip for {check.Label} ('{clip.name}') must be distinct across all 4 seasons and festival.");

                    int totalFloats = clip.samples * clip.channels;
                    var pcmData = new float[totalFloats];
                    Assert.IsTrue(
                        clip.GetData(pcmData, 0),
                        $"AudioClip.GetData failed for {check.Label} ('{clip.name}').");

                    float peakAmplitude = 0f;
                    for (int s = 0; s < pcmData.Length; s++)
                    {
                        float sample = pcmData[s];
                        Assert.IsFalse(
                            float.IsNaN(sample) || float.IsInfinity(sample),
                            $"PCM sample[{s}] in {check.Label} ('{clip.name}') is NaN or Infinity.");

                        float abs = Mathf.Abs(sample);
                        if (abs > peakAmplitude)
                            peakAmplitude = abs;
                    }

                    Assert.Greater(
                        peakAmplitude,
                        0.01f,
                        $"Folk music for {check.Label} ('{clip.name}') has near-silent peak amplitude ({peakAmplitude:F5}).");
                    Assert.LessOrEqual(
                        peakAmplitude,
                        1.0f,
                        $"Folk music for {check.Label} ('{clip.name}') exceeds safe peak <= 1.0 (clipping detected: {peakAmplitude:F4}).");
                }

                Assert.AreEqual(
                    musicChecks.Count,
                    seenClips.Count,
                    "All 4 seasons and festival must produce 5 distinct AudioClip instances.");
            }
            finally
            {
                if (testGo != null)
                    UnityEngine.Object.DestroyImmediate(testGo);
            }
        }

        [Test]
        public void P5_02_BuildShadersIncluded_AllFiveRequiredMaterialsExistWithValidShaders()
        {
            int includedCount = ReleaseBuilder.EnsureBuildShadersIncluded();
            Assert.AreEqual(
                5,
                includedCount,
                "ReleaseBuilder.EnsureBuildShadersIncluded() must ensure and return 5 build-protected materials.");

            string[] requiredMaterials =
            {
                "WKG_StylizedVertexLit",
                "WKG_TerrainDesirePath",
                "WKG_StylizedWater",
                "WKG_UrpLit",
                "WKG_UrpParticlesUnlit"
            };

            for (int i = 0; i < requiredMaterials.Length; i++)
            {
                string matName = requiredMaterials[i];
                string resourcePath = $"Materials/{matName}";
                Material mat = Resources.Load<Material>(resourcePath);
                Assert.IsNotNull(mat, $"Required build-shader material '{resourcePath}' could not be loaded via Resources.Load.");
                Assert.IsNotNull(mat.shader, $"Material '{resourcePath}' has a null shader.");
                Assert.IsFalse(
                    ShaderUtil.ShaderHasError(mat.shader),
                    $"Shader '{mat.shader.name}' on material '{resourcePath}' has compile errors.");
            }
        }

        [Test]
        public void P5_03_BuildSettings_MainSceneIsEnabledAtIndexZero_AndAudioLibraryValid()
        {
            EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
            Assert.IsNotNull(scenes, "EditorBuildSettings.scenes must not be null.");
            Assert.GreaterOrEqual(scenes.Length, 1, "EditorBuildSettings.scenes must include at least 1 scene.");
            Assert.IsTrue(scenes[0].enabled, "EditorBuildSettings.scenes[0] must be enabled for standalone builds.");
            Assert.AreEqual(
                "Assets/Scenes/MainScene.unity",
                scenes[0].path,
                "EditorBuildSettings.scenes[0].path must be 'Assets/Scenes/MainScene.unity'.");

            AudioLibrarySO audioLibrary = AssetDatabase.LoadAssetAtPath<AudioLibrarySO>("Assets/Resources/AudioLibrary.asset");
            Assert.IsNotNull(audioLibrary, "Assets/Resources/AudioLibrary.asset must exist and load as AudioLibrarySO.");

            MethodInfo contractQuit = typeof(IGameCommandBus).GetMethod("QuitGame");
            Assert.IsNotNull(contractQuit, "IGameCommandBus must declare QuitGame().");

            MethodInfo bootstrapQuit = typeof(GameBootstrap).GetMethod("QuitGame");
            Assert.IsNotNull(bootstrapQuit, "GameBootstrap must implement public QuitGame().");
            Assert.IsTrue(
                typeof(IGameCommandBus).IsAssignableFrom(typeof(GameBootstrap)),
                "GameBootstrap must implement IGameCommandBus.");
        }
    }
}
