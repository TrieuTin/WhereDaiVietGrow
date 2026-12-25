using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using WhereKingdomsGrow.Core.Model;
using WhereKingdomsGrow.Core.Systems;
using WhereKingdomsGrow.Editor;
using WhereKingdomsGrow.Runtime.Profiles;
using WhereKingdomsGrow.Runtime.Visuals;

namespace WhereKingdomsGrow.Tests
{
    /// <summary>
    /// Phase 4 QA & Blender Asset Audit Test Suite (P4-5).
    /// Validates BlenderAssetBinder folder scaffolding & synthetic prefab auto-binding,
    /// project VisualRegistry.asset audit cleanliness, VillagerAnimatorBridge socket/Animator safety,
    /// CozyVfxController URP Volume + chimney smoke VFX, and ThumbnailBaker 25-building sprite generation.
    /// </summary>
    public class BlenderAssetAuditTests
    {
        private const string TempRoot = "Assets/TempBlenderAuditTest";
        private const string TempArtRoot = TempRoot + "/Art";
        private const string TempPrefabsOut = TempRoot + "/Prefabs";

        [Test]
        public void P4_01_BlenderAssetBinder_ScaffoldsFoldersAndBindsSyntheticPrefabsToRegistry()
        {
            // 1. Scaffold official Blender asset folders and verify they exist
            BlenderAssetBinder.EnsureBlenderFolders();

            string[] requiredFolders =
            {
                "Assets/Art/Blender/Buildings",
                "Assets/Art/Blender/Characters",
                "Assets/Art/Blender/Environment",
                "Assets/Art/Blender/Props",
                "Assets/Art/Blender/Textures"
            };
            for (int i = 0; i < requiredFolders.Length; i++)
            {
                string folder = requiredFolders[i];
                Assert.IsTrue(
                    AssetDatabase.IsValidFolder(folder) && Directory.Exists(folder),
                    $"BlenderAssetBinder.EnsureBlenderFolders() did not create valid Unity folder '{folder}'.");
            }

            // 2. Build clean synthetic prefabs matching frozen Docs/BLENDER_ASSET_SPEC.md names & bounds
            CleanupTempAuditFolder();
            VisualRegistrySO tempRegistry = ScriptableObject.CreateInstance<VisualRegistrySO>();

            try
            {
                EnsureAssetFolder(TempRoot);
                EnsureAssetFolder(TempArtRoot);
                EnsureAssetFolder(TempArtRoot + "/Buildings");
                EnsureAssetFolder(TempArtRoot + "/Characters");
                EnsureAssetFolder(TempArtRoot + "/Environment");
                EnsureAssetFolder(TempArtRoot + "/Props");
                EnsureAssetFolder(TempPrefabsOut);

                Shader urpShader = Shader.Find("WhereKingdomsGrow/URP/StylizedVertexLit")
                    ?? Shader.Find("Universal Render Pipeline/Lit")
                    ?? Shader.Find("Standard");
                Assert.IsNotNull(urpShader, "Could not resolve a valid URP shader for synthetic Blender test material.");

                var testMat = new Material(urpShader) { name = "M_TempBlenderAudit" };
                AssetDatabase.CreateAsset(testMat, TempRoot + "/M_TempBlenderAudit.mat");

                CreateSyntheticPrefab(
                    TempArtRoot + "/Buildings/BLD_ThatchHut_Stage2.prefab",
                    new Vector3(4.0f, 3.0f, 3.6f),
                    testMat,
                    ("Socket_Lantern", new Vector3(0f, 2.5f, 1.8f)));

                CreateSyntheticPrefab(
                    TempArtRoot + "/Buildings/BLD_ThatchHut_Stage1.prefab",
                    new Vector3(3.6f, 2.4f, 3.2f),
                    testMat);

                CreateSyntheticPrefab(
                    TempArtRoot + "/Characters/CHR_Villager_Male.prefab",
                    new Vector3(0.55f, 1.75f, 0.45f),
                    testMat,
                    ("Socket_Carry", new Vector3(0f, 1.0f, 0.35f)),
                    ("Socket_Weapon", new Vector3(0.35f, 1.1f, 0.25f)));

                CreateSyntheticPrefab(
                    TempArtRoot + "/Characters/CHR_Buffalo.prefab",
                    new Vector3(1.0f, 1.5f, 2.2f),
                    testMat,
                    ("Socket_Cargo", new Vector3(0f, 1.45f, 0f)));

                CreateSyntheticPrefab(
                    TempArtRoot + "/Environment/ENV_BambooGrove.prefab",
                    new Vector3(1.4f, 4.5f, 1.4f),
                    testMat);

                CreateSyntheticPrefab(
                    TempArtRoot + "/Props/PRP_TradeBoat.prefab",
                    new Vector3(2.0f, 2.4f, 5.0f),
                    testMat);

                CreateSyntheticPrefab(
                    TempArtRoot + "/Props/PRP_RiverLantern.prefab",
                    new Vector3(0.5f, 0.38f, 0.5f),
                    testMat);

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                // 3. Run BindFromFolder against temporary in-memory VisualRegistrySO
                BlenderBindReport report = BlenderAssetBinder.BindFromFolder(
                    TempArtRoot,
                    TempPrefabsOut,
                    tempRegistry,
                    switchToBlenderMode: false);

                Assert.IsNotNull(report, "BindFromFolder must return a non-null BlenderBindReport.");
                Assert.GreaterOrEqual(report.BoundBuildings, 1, "Expected BoundBuildings >= 1 (ThatchHut Stage2 & Stage1).");
                Assert.GreaterOrEqual(report.BoundCharacters, 2, "Expected BoundCharacters >= 2 (CHR_Villager_Male & CHR_Buffalo).");
                Assert.GreaterOrEqual(report.BoundNodes, 1, "Expected BoundNodes >= 1 (ENV_BambooGrove).");
                Assert.GreaterOrEqual(report.BoundProps, 2, "Expected BoundProps >= 2 (PRP_TradeBoat & PRP_RiverLantern).");
                Assert.GreaterOrEqual(report.TotalBound, 6, "Expected TotalBound >= 6.");

                // 4. Verify every bound VisualRegistrySO slot is populated cleanly
                Assert.IsTrue(
                    tempRegistry.TryGetBuildingPrefab(BuildingType.ThatchHut, 2, out GameObject hutStage2) && hutStage2 != null,
                    "ThatchHut Stage2 FinishedPrefab was not bound to VisualRegistrySO.");
                Assert.IsTrue(
                    tempRegistry.TryGetBuildingPrefab(BuildingType.ThatchHut, 1, out GameObject hutStage1) && hutStage1 != null,
                    "ThatchHut Stage1 FramePrefab was not bound to VisualRegistrySO.");
                Assert.IsNotNull(tempRegistry.VillagerMalePrefab, "VillagerMalePrefab was not bound.");
                Assert.IsNotNull(tempRegistry.BuffaloPrefab, "BuffaloPrefab was not bound.");
                Assert.IsTrue(
                    tempRegistry.TryGetNodePrefab(WorldNodeType.BambooGrove, out GameObject bambooPrefab) && bambooPrefab != null,
                    "BambooGrove node prefab was not bound.");
                Assert.IsNotNull(tempRegistry.TradeBoatPrefab, "TradeBoatPrefab was not bound.");
                Assert.IsNotNull(tempRegistry.RiverLanternPrefab, "RiverLanternPrefab was not bound.");

                // 5. Verify VillagerAnimatorBridge attached to bound character prefabs
                Assert.IsNotNull(
                    tempRegistry.VillagerMalePrefab.GetComponentInChildren<VillagerAnimatorBridge>(true),
                    "Bound VillagerMalePrefab must have VillagerAnimatorBridge attached.");
                Assert.IsNotNull(
                    tempRegistry.BuffaloPrefab.GetComponentInChildren<VillagerAnimatorBridge>(true),
                    "Bound BuffaloPrefab must have VillagerAnimatorBridge attached.");

                // 6. Audit bound registry and assert zero IsError issues
                List<BlenderAuditIssue> issues = BlenderAssetBinder.AuditVisualRegistry(tempRegistry);
                Assert.IsNotNull(issues, "AuditVisualRegistry must not return null.");
                AssertZeroAuditErrors(issues, "Synthetic bound VisualRegistrySO");
            }
            finally
            {
                if (tempRegistry != null)
                    UnityEngine.Object.DestroyImmediate(tempRegistry);
                CleanupTempAuditFolder();
            }
        }

        [Test]
        public void P4_02_ProjectVisualRegistry_PassesAssetAuditWithZeroErrors()
        {
            VisualRegistrySO registry = AssetDatabase.LoadAssetAtPath<VisualRegistrySO>("Assets/Resources/VisualRegistry.asset")
                ?? Resources.Load<VisualRegistrySO>("VisualRegistry");
            Assert.IsNotNull(registry, "Assets/Resources/VisualRegistry.asset must exist and load cleanly.");

            List<BlenderAuditIssue> issues = BlenderAssetBinder.AuditVisualRegistry(registry);
            Assert.IsNotNull(issues, "AuditVisualRegistry returned null for project VisualRegistry.asset.");
            AssertZeroAuditErrors(issues, "Assets/Resources/VisualRegistry.asset");
        }

        [Test]
        public void P4_03_VillagerAnimatorBridge_SafelySyncsWithAndWithoutAnimatorAndSockets()
        {
            var unexpectedLogs = new List<string>();
            void OnLog(string condition, string stackTrace, LogType type)
            {
                if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                    unexpectedLogs.Add($"[{type}] {condition}\n{stackTrace}");
                else if (type == LogType.Warning && condition.IndexOf("Animator", StringComparison.OrdinalIgnoreCase) >= 0)
                    unexpectedLogs.Add($"[AnimatorWarning] {condition}");
            }

            var root = new GameObject("TempAnimatorBridgeTest");
            Application.logMessageReceived += OnLog;
            try
            {
                var carrySocketGo = new GameObject("Socket_Carry");
                carrySocketGo.transform.SetParent(root.transform, false);

                var weaponSocketGo = new GameObject("Socket_Weapon");
                weaponSocketGo.transform.SetParent(root.transform, false);

                var cargoSocketGo = new GameObject("Socket_Cargo");
                cargoSocketGo.transform.SetParent(root.transform, false);

                var bridge = root.AddComponent<VillagerAnimatorBridge>();
                bridge.InitializeSockets();

                Assert.AreEqual(carrySocketGo.transform, bridge.CarrySocket, "CarrySocket (Socket_Carry) was not discovered.");
                Assert.AreEqual(weaponSocketGo.transform, bridge.WeaponSocket, "WeaponSocket (Socket_Weapon) was not discovered.");
                Assert.AreEqual(cargoSocketGo.transform, bridge.CargoSocket, "CargoSocket (Socket_Cargo) was not discovered.");
                Assert.IsFalse(bridge.HasValidAnimator, "HasValidAnimator should be false when no Animator component exists.");

                // Pass 1: Sync all VillagerState values + Buffalo states WITHOUT an Animator component
                ExerciseAllBridgeStates(bridge, "without Animator");

                // Pass 2: Attach an empty Animator component (no controller) and re-sync all states
                root.AddComponent<Animator>();
                bridge.InitializeSockets();
                Assert.IsFalse(bridge.HasValidAnimator, "HasValidAnimator should remain false when Animator has no RuntimeAnimatorController.");
                ExerciseAllBridgeStates(bridge, "with empty Animator");

                Assert.AreEqual(
                    0,
                    unexpectedLogs.Count,
                    "Unexpected errors or Animator warnings during VillagerAnimatorBridge sync:\n"
                    + string.Join("\n---\n", unexpectedLogs));
            }
            finally
            {
                Application.logMessageReceived -= OnLog;
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void P4_04_CozyVfxController_ConfiguresUrpVolumeBloomAndChimneySmokeCleanly()
        {
            var unexpectedErrors = new List<string>();
            void OnLog(string condition, string stackTrace, LogType type)
            {
                if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                    unexpectedErrors.Add($"[{type}] {condition}\n{stackTrace}");
            }

            var vfxGo = new GameObject("TempCozyVfxControllerTest");
            var smokeHost = new GameObject("TempSmokeHost");
            Application.logMessageReceived += OnLog;
            try
            {
                var vfx = vfxGo.AddComponent<CozyVfxController>();
                vfx.Initialize();

                Assert.IsNotNull(vfx.GlobalVolume, "CozyVfxController.GlobalVolume must not be null after Initialize().");
                Assert.IsNotNull(vfx.GlobalVolume.profile, "GlobalVolume.profile must not be null after Initialize().");

                VolumeProfile profile = vfx.GlobalVolume.profile;
                Assert.IsTrue(profile.TryGet(out Bloom bloom) && bloom != null, "URP VolumeProfile must contain Bloom.");
                Assert.IsTrue(profile.TryGet(out Tonemapping tonemapping) && tonemapping != null, "URP VolumeProfile must contain Tonemapping.");
                Assert.IsTrue(profile.TryGet(out ColorAdjustments colorAdj) && colorAdj != null, "URP VolumeProfile must contain ColorAdjustments.");
                Assert.IsTrue(profile.TryGet(out Vignette vignette) && vignette != null, "URP VolumeProfile must contain Vignette.");

                var time = new TimeAndSeasonSystem();
                Season[] seasons = { Season.Spring, Season.Autumn, Season.Winter };
                float[] hours = { 11.0f, 20.5f };

                for (int s = 0; s < seasons.Length; s++)
                {
                    time.CurrentSeason = seasons[s];
                    for (int h = 0; h < hours.Length; h++)
                    {
                        time.TimeOfDay = hours[h];
                        Assert.DoesNotThrow(
                            () => vfx.SyncAtmosphere(time),
                            $"CozyVfxController.SyncAtmosphere threw for {seasons[s]} at {hours[h]:F1}h.");
                    }
                }

                // Toggle EffectsEnabled false -> true cleanly
                vfx.EffectsEnabled = false;
                Assert.IsFalse(vfx.EffectsEnabled, "CozyVfxController.EffectsEnabled should become false.");
                vfx.SyncAtmosphere(time);

                vfx.EffectsEnabled = true;
                Assert.IsTrue(vfx.EffectsEnabled, "CozyVfxController.EffectsEnabled should become true.");
                vfx.SyncAtmosphere(time);

                // Attach chimney smoke and campfire smoke VFX
                ParticleSystem chimneySmoke = CozyVfxController.AttachChimneySmoke(
                    smokeHost.transform,
                    new Vector3(0f, 1.4f, 0f),
                    isCampfire: false);
                Assert.IsNotNull(chimneySmoke, "AttachChimneySmoke(isCampfire: false) must return a non-null ParticleSystem.");
                Assert.IsNotNull(chimneySmoke.GetComponent<ParticleSystemRenderer>(), "Chimney smoke must have a ParticleSystemRenderer.");

                ParticleSystem campfireSmoke = CozyVfxController.AttachChimneySmoke(
                    smokeHost.transform,
                    new Vector3(0f, 0.8f, 0f),
                    isCampfire: true);
                Assert.IsNotNull(campfireSmoke, "AttachChimneySmoke(isCampfire: true) must return a non-null ParticleSystem.");
                Assert.IsNotNull(campfireSmoke.GetComponent<ParticleSystemRenderer>(), "Campfire smoke must have a ParticleSystemRenderer.");

                Assert.AreEqual(
                    0,
                    unexpectedErrors.Count,
                    "Unexpected LogType.Error/Exception during CozyVfxController test:\n"
                    + string.Join("\n---\n", unexpectedErrors));
            }
            finally
            {
                Application.logMessageReceived -= OnLog;
                UnityEngine.Object.DestroyImmediate(smokeHost);
                UnityEngine.Object.DestroyImmediate(vfxGo);
            }
        }

        [Test]
        public void P4_05_ThumbnailBaker_GeneratesAll25BuildingSpritesCleanly()
        {
            var allBuildings = (BuildingType[])Enum.GetValues(typeof(BuildingType));
            Assert.AreEqual(25, allBuildings.Length, "Expected exactly 25 BuildingType definitions.");

            int bakedCount = ThumbnailBaker.BakeAllBuildingThumbnails();
            Assert.AreEqual(25, bakedCount, "ThumbnailBaker.BakeAllBuildingThumbnails() must bake and return 25 sprites.");

            for (int i = 0; i < allBuildings.Length; i++)
            {
                BuildingType bt = allBuildings[i];
                string resourcePath = $"Thumbnails/Icon_{bt}";
                Sprite sprite = Resources.Load<Sprite>(resourcePath);
                Assert.IsNotNull(sprite, $"Resources.Load<Sprite>(\"{resourcePath}\") returned null.");
                Assert.IsNotNull(sprite.texture, $"Thumbnail sprite texture for {bt} is null.");
                Assert.GreaterOrEqual(sprite.rect.width, 64f, $"Thumbnail sprite width for {bt} must be >= 64px.");
                Assert.GreaterOrEqual(sprite.rect.height, 64f, $"Thumbnail sprite height for {bt} must be >= 64px.");
            }
        }

        // ==================== HELPERS ====================

        private static void ExerciseAllBridgeStates(VillagerAnimatorBridge bridge, string phaseLabel)
        {
            foreach (VillagerState state in Enum.GetValues(typeof(VillagerState)))
            {
                Assert.DoesNotThrow(
                    () => bridge.SyncVillagerState(state, isMoving: false, isCarrying: false, isMilitia: false, moveSpeed01: 0f),
                    $"SyncVillagerState({state}, idle) failed {phaseLabel}.");
                Assert.DoesNotThrow(
                    () => bridge.SyncVillagerState(state, isMoving: true, isCarrying: true, isMilitia: false, moveSpeed01: 0.75f),
                    $"SyncVillagerState({state}, carrying) failed {phaseLabel}.");
                Assert.DoesNotThrow(
                    () => bridge.SyncVillagerState(state, isMoving: true, isCarrying: false, isMilitia: true, moveSpeed01: 1.0f),
                    $"SyncVillagerState({state}, militia) failed {phaseLabel}.");
            }

            Assert.DoesNotThrow(() => bridge.SyncBuffaloState(isMoving: false, isCarrying: false, isPlowing: false), $"SyncBuffaloState(idle) failed {phaseLabel}.");
            Assert.DoesNotThrow(() => bridge.SyncBuffaloState(isMoving: true, isCarrying: true, isPlowing: false), $"SyncBuffaloState(carrying) failed {phaseLabel}.");
            Assert.DoesNotThrow(() => bridge.SyncBuffaloState(isMoving: true, isCarrying: false, isPlowing: true), $"SyncBuffaloState(plowing) failed {phaseLabel}.");
        }

        private static void AssertZeroAuditErrors(List<BlenderAuditIssue> issues, string context)
        {
            var sb = new StringBuilder();
            int errorCount = 0;
            for (int i = 0; i < issues.Count; i++)
            {
                BlenderAuditIssue issue = issues[i];
                if (issue != null && issue.IsError)
                {
                    errorCount++;
                    sb.AppendLine($"- [{issue.AssetName}] {issue.Message}");
                }
            }

            Assert.AreEqual(
                0,
                errorCount,
                $"{context} failed BlenderAssetBinder.AuditVisualRegistry with {errorCount} error(s):\n{sb}");
        }

        private static void EnsureAssetFolder(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath))
                return;

            string[] parts = assetPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }

        private static void CreateSyntheticPrefab(
            string assetPath,
            Vector3 meshSize,
            Material material,
            params (string SocketName, Vector3 LocalPos)[] sockets)
        {
            var root = new GameObject(Path.GetFileNameWithoutExtension(assetPath));
            try
            {
                var visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
                visual.name = "Mesh";
                var collider = visual.GetComponent<Collider>();
                if (collider != null)
                    UnityEngine.Object.DestroyImmediate(collider);

                visual.transform.SetParent(root.transform, false);
                visual.transform.localPosition = new Vector3(0f, meshSize.y * 0.5f, 0f);
                visual.transform.localRotation = Quaternion.identity;
                visual.transform.localScale = meshSize;

                var mr = visual.GetComponent<MeshRenderer>();
                mr.sharedMaterial = material;

                if (sockets != null)
                {
                    for (int i = 0; i < sockets.Length; i++)
                    {
                        var socketGo = new GameObject(sockets[i].SocketName);
                        socketGo.transform.SetParent(root.transform, false);
                        socketGo.transform.localPosition = sockets[i].LocalPos;
                        socketGo.transform.localRotation = Quaternion.identity;
                        socketGo.transform.localScale = Vector3.one;
                    }
                }

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, assetPath);
                Assert.IsNotNull(saved, $"Failed to save synthetic test prefab '{assetPath}'.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void CleanupTempAuditFolder()
        {
            if (AssetDatabase.IsValidFolder(TempRoot))
                AssetDatabase.DeleteAsset(TempRoot);

            if (Directory.Exists(TempRoot))
            {
                Directory.Delete(TempRoot, recursive: true);
                string metaPath = TempRoot + ".meta";
                if (File.Exists(metaPath))
                    File.Delete(metaPath);
            }

            AssetDatabase.Refresh();
        }
    }
}
