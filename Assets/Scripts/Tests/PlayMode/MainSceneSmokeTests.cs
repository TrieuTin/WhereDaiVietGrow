using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using WhereKingdomsGrow.Core.Model;
using WhereKingdomsGrow.Core.Systems;
using WhereKingdomsGrow.Runtime.Contracts;
using WhereKingdomsGrow.Runtime.Controllers;
using WhereKingdomsGrow.Runtime.Profiles;
using WhereKingdomsGrow.Runtime.UI;
using WhereKingdomsGrow.Runtime.Visuals;

namespace WhereKingdomsGrow.PlayModeTests
{
    public class MainSceneSmokeTests
    {
        [UnityTest]
        public IEnumerator MainScene_BootsInGreyboxPlacesBuildingsSwitchesRenderModeAndRunsCleanly()
        {
            var unexpectedErrors = new List<string>();
            void OnLog(string condition, string stackTrace, LogType type)
            {
                if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                    unexpectedErrors.Add($"[{type}] {condition}\n{stackTrace}");
            }

            Application.logMessageReceived += OnLog;
            try
            {
                // 1. Load MainScene.unity (registered as build index 0 in EditorBuildSettings)
                AsyncOperation loadOp = SceneManager.LoadSceneAsync(0, LoadSceneMode.Single);
                Assert.IsNotNull(loadOp, "Failed to start loading MainScene (build index 0).");
                while (!loadOp.isDone)
                    yield return null;

                // Allow Awake / Start / initial Update to settle cleanly
                yield return null;

                var bootstrap = UnityEngine.Object.FindFirstObjectByType<GameBootstrap>();
                Assert.IsNotNull(bootstrap, "MainScene must contain an active GameBootstrap component.");

                // 2. Verify IGameReadModel & IGameCommandBus contracts and default PrimitiveGreybox boot mode
                IGameReadModel readModel = bootstrap;
                IGameCommandBus commandBus = bootstrap;

                Assert.IsNotNull(readModel.Sim, "IGameReadModel.Sim must be initialized.");
                Assert.AreEqual(
                    VisualRenderMode.PrimitiveGreybox,
                    readModel.ActiveRenderMode,
                    "MainScene should boot in VisualRenderMode.PrimitiveGreybox by default.");

                // 3. Start a deterministic peaceful village without the welcome modal
                commandBus.StartNewVillage(2026, true, showWelcome: false);
                yield return null;

                Assert.AreEqual(6, readModel.Sim.Villagers.Count, "New village should start with 6 villagers.");
                Assert.IsTrue(readModel.Sim.Defense.PeacefulMode, "PeacefulMode should be enabled.");
                Assert.Greater(readModel.Sim.Time.SpeedMultiplier, 0f, "Village should be actively running when showWelcome is false.");

                int buildingCountBefore = readModel.Sim.Buildings.Count;

                // 4. Exercise placement tool command bus & place a ThatchHut and WoodcutterCamp cleanly
                commandBus.BeginPlaceBuilding(BuildingType.ThatchHut);
                yield return null;
                commandBus.CancelTool();

                var hut = PlaceBuildingNearCenter(readModel.Sim, BuildingType.ThatchHut, instant: true);
                var woodcutter = PlaceBuildingNearCenter(readModel.Sim, BuildingType.WoodcutterCamp, instant: true);
                Assert.IsNotNull(hut, "Should place ThatchHut cleanly in PlayMode.");
                Assert.IsNotNull(woodcutter, "Should place WoodcutterCamp cleanly in PlayMode.");
                Assert.AreEqual(buildingCountBefore + 2, readModel.Sim.Buildings.Count);

                yield return null;

                // 5. Hot-swap render modes: PrimitiveGreybox -> ProceduralLowPoly -> PrimitiveGreybox
                commandBus.SetRenderMode(VisualRenderMode.ProceduralLowPoly);
                Assert.AreEqual(VisualRenderMode.ProceduralLowPoly, readModel.ActiveRenderMode);
                yield return null;

                commandBus.SetRenderMode(VisualRenderMode.PrimitiveGreybox);
                Assert.AreEqual(VisualRenderMode.PrimitiveGreybox, readModel.ActiveRenderMode);

                // 6. Step 15 PlayMode frames and verify runtime stability & finite villager state
                commandBus.SetTimeSpeed(1f);
                for (int frame = 0; frame < 15; frame++)
                    yield return null;

                for (int i = 0; i < readModel.Sim.Villagers.Count; i++)
                {
                    var v = readModel.Sim.Villagers[i];
                    Assert.IsFalse(float.IsNaN(v.X) || float.IsInfinity(v.X), $"Villager {v.Id} X became non-finite in PlayMode.");
                    Assert.IsFalse(float.IsNaN(v.Z) || float.IsInfinity(v.Z), $"Villager {v.Id} Z became non-finite in PlayMode.");
                }

                Assert.AreEqual(
                    0,
                    unexpectedErrors.Count,
                    "Unexpected LogType.Error / LogType.Exception encountered during PlayMode smoke test:\n"
                    + string.Join("\n---\n", unexpectedErrors));
            }
            finally
            {
                Application.logMessageReceived -= OnLog;
            }
        }

        [UnityTest]
        public IEnumerator MainScene_Phase2WidgetsTradeSaveSlotsAndMinimapRunWithoutErrors()
        {
            var unexpectedErrors = new List<string>();
            void OnLog(string condition, string stackTrace, LogType type)
            {
                if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                    unexpectedErrors.Add($"[{type}] {condition}\n{stackTrace}");
            }

            IGameCommandBus commandBus = null;
            bool createdSlot4 = false;

            Application.logMessageReceived += OnLog;
            try
            {
                AsyncOperation loadOp = SceneManager.LoadSceneAsync(0, LoadSceneMode.Single);
                Assert.IsNotNull(loadOp, "Failed to start loading MainScene (build index 0).");
                while (!loadOp.isDone)
                    yield return null;

                yield return null;

                var bootstrap = UnityEngine.Object.FindFirstObjectByType<GameBootstrap>();
                Assert.IsNotNull(bootstrap, "MainScene must contain an active GameBootstrap component.");

                IGameReadModel readModel = bootstrap;
                commandBus = bootstrap;

                commandBus.StartNewVillage(2026, true, showWelcome: false);
                yield return null;

                // 1. Verify GetSaveSlots() returns AutoSave (-1) + 5 manual slots (0..4)
                var slots = readModel.GetSaveSlots();
                Assert.IsNotNull(slots, "IGameReadModel.GetSaveSlots() must not return null.");
                Assert.AreEqual(6, slots.Count, "GetSaveSlots() must return AutoSave (-1) plus 5 manual slots (0..4).");
                Assert.IsNotNull(FindSlot(slots, -1), "AutoSave slot (-1) missing from GetSaveSlots().");
                for (int s = 0; s < 5; s++)
                    Assert.IsNotNull(FindSlot(slots, s), $"Manual save slot {s} missing from GetSaveSlots().");

                // 2. Verify SaveToSlot(4) -> LoadFromSlot(4) -> DeleteSaveSlot(4) roundtrip
                commandBus.DeleteSaveSlot(4);
                readModel.Sim.Inventory.Set(ResourceType.Meal, 77);
                Assert.IsTrue(commandBus.SaveToSlot(4, "QA Smoke Slot"), "SaveToSlot(4) should succeed.");
                createdSlot4 = true;

                var savedSlot4 = FindSlot(readModel.GetSaveSlots(), 4);
                Assert.IsNotNull(savedSlot4);
                Assert.IsTrue(savedSlot4.Exists, "Slot 4 should report Exists == true immediately after SaveToSlot.");
                Assert.IsFalse(string.IsNullOrEmpty(savedSlot4.VillageName), "Saved slot metadata should contain VillageName.");
                Assert.GreaterOrEqual(savedSlot4.Population, 6, "Saved slot metadata should record Population >= 6.");

                readModel.Sim.Inventory.Set(ResourceType.Meal, 3);
                Assert.IsTrue(commandBus.LoadFromSlot(4), "LoadFromSlot(4) should succeed.");
                yield return null;
                Assert.AreEqual(77, readModel.Sim.Inventory.Get(ResourceType.Meal), "LoadFromSlot(4) should restore saved inventory.");

                Assert.IsTrue(commandBus.DeleteSaveSlot(4), "DeleteSaveSlot(4) should succeed.");
                createdSlot4 = false;

                var deletedSlot4 = FindSlot(readModel.GetSaveSlots(), 4);
                Assert.IsNotNull(deletedSlot4);
                Assert.IsFalse(deletedSlot4.Exists, "Slot 4 should report Exists == false after DeleteSaveSlot.");

                // 3. Verify Minimap camera focus & UserSettings commands
                commandBus.FocusCameraAtWorld(120f, 120f);
                yield return null;
                Vector3 focus = readModel.CameraFocusWorldPos;
                Assert.IsFalse(float.IsNaN(focus.x) || float.IsInfinity(focus.x), "CameraFocusWorldPos.x must remain finite.");
                Assert.IsFalse(float.IsNaN(focus.z) || float.IsInfinity(focus.z), "CameraFocusWorldPos.z must remain finite.");

                commandBus.ApplyUserSettings(new UserSettingsData());
                Assert.IsNotNull(readModel.UserSettings, "IGameReadModel.UserSettings must not be null after ApplyUserSettings.");

                // 4. Spawn BuffaloBarn + RiverTradeDock, dock Merchant Boat, activate evening River Lanterns & step 10 frames
                readModel.Sim.CurrentTier = VillageTier.AncientVillage;
                var barn = PlaceBuildingNearCenter(readModel.Sim, BuildingType.BuffaloBarn, instant: true);
                var dock = PlaceWaterEdgeBuilding(readModel.Sim, BuildingType.RiverTradeDock, instant: true);
                Assert.IsNotNull(barn, "Should place BuffaloBarn cleanly in PlayMode.");
                Assert.IsNotNull(dock, "Should place RiverTradeDock cleanly on water edge in PlayMode.");

                readModel.Sim.Trade.ForceDockMerchantBoat(readModel.Sim);
                Assert.IsTrue(readModel.Sim.Trade.IsMerchantBoatDocked, "Merchant boat should be docked after ForceDockMerchantBoat.");

                readModel.Sim.FestivalHappinessBoost = 60f;
                readModel.Sim.Time.TimeOfDay = 19.5f;
                Assert.IsTrue(readModel.Sim.AreRiverLanternsActive, "River lanterns should be active at 19:30 during a festival.");

                commandBus.SetTimeSpeed(1f);
                for (int frame = 0; frame < 10; frame++)
                    yield return null;

                // Execute an active trade offer via IGameCommandBus if offers are present
                if (readModel.Sim.Trade.CurrentOffers.Count > 0)
                {
                    var offer = readModel.Sim.Trade.CurrentOffers[0];
                    readModel.Sim.Inventory.StorageCapacity = Math.Max(readModel.Sim.Inventory.StorageCapacity, readModel.Sim.Inventory.TotalItems + offer.GiveAmount + offer.ReceiveAmount + 100);
                    readModel.Sim.Inventory.Set(offer.GiveType, offer.GiveAmount + 10);
                    Assert.IsTrue(commandBus.ExecuteTradeOffer(0), "ExecuteTradeOffer(0) via command bus should succeed.");
                    yield return null;
                }

                Assert.AreEqual(
                    0,
                    unexpectedErrors.Count,
                    "Unexpected LogType.Error / LogType.Exception encountered during Phase 2 PlayMode smoke test:\n"
                    + string.Join("\n---\n", unexpectedErrors));
            }
            finally
            {
                if (createdSlot4 && commandBus != null)
                    commandBus.DeleteSaveSlot(4);
                Application.logMessageReceived -= OnLog;
            }
        }

        [UnityTest]
        public IEnumerator MainScene_Phase3UiWidgetsAllRenderModesAndModalExclusivityRunCleanly()
        {
            var unexpectedErrors = new List<string>();
            void OnLog(string condition, string stackTrace, LogType type)
            {
                if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                    unexpectedErrors.Add($"[{type}] {condition}\n{stackTrace}");
            }

            Application.logMessageReceived += OnLog;
            try
            {
                // 1. Load MainScene.unity (build index 0) and start a peaceful village without WelcomeOverlay
                AsyncOperation loadOp = SceneManager.LoadSceneAsync(0, LoadSceneMode.Single);
                Assert.IsNotNull(loadOp, "Failed to start loading MainScene (build index 0).");
                while (!loadOp.isDone)
                    yield return null;

                yield return null;

                var bootstrap = UnityEngine.Object.FindFirstObjectByType<GameBootstrap>();
                Assert.IsNotNull(bootstrap, "MainScene must contain an active GameBootstrap component.");

                var hud = UnityEngine.Object.FindFirstObjectByType<VietnameseHudController>();
                Assert.IsNotNull(hud, "MainScene must contain an active VietnameseHudController component.");

                IGameReadModel readModel = bootstrap;
                IGameCommandBus commandBus = bootstrap;

                commandBus.StartNewVillage(2026, true, showWelcome: false);
                yield return null;
                yield return null;

                // 2. Verify VietnameseHudController created Canvas + all major widget GameObjects
                Transform canvasTr = hud.transform.Find("WKG_HUD_Canvas");
                Assert.IsNotNull(canvasTr, "VietnameseHudController must create WKG_HUD_Canvas.");
                Assert.IsNotNull(canvasTr.GetComponent<Canvas>(), "WKG_HUD_Canvas must have a Canvas component.");

                Transform topBar = canvasTr.Find("TopBar");
                Transform bottomDock = canvasTr.Find("BottomDock");
                Transform buildRow = bottomDock != null ? bottomDock.Find("BuildRow") : null;
                Transform checklist = canvasTr.Find("StarterChecklist") ?? canvasTr.Find("Checklist");
                Transform miniMap = canvasTr.Find("MiniMapPanel") ?? canvasTr.Find("MiniMap");
                Transform welcomeOverlay = canvasTr.Find("WelcomeOverlay");

                Assert.IsNotNull(topBar, "Missing TopBar widget GameObject.");
                Assert.IsNotNull(bottomDock, "Missing BottomDock widget GameObject.");
                Assert.IsNotNull(buildRow, "Missing BuildRow widget GameObject under BottomDock.");
                Assert.Greater(buildRow.childCount, 0, "BuildRow must populate buildable cards.");
                Assert.IsNotNull(checklist, "Missing Checklist widget GameObject (StarterChecklist).");
                Assert.IsNotNull(miniMap, "Missing MiniMap widget GameObject (MiniMapPanel).");
                Assert.IsNotNull(welcomeOverlay, "Missing WelcomeOverlay widget GameObject.");
                Assert.IsFalse(welcomeOverlay.gameObject.activeSelf, "WelcomeOverlay should be hidden when showWelcome is false.");

                // 3. Verify Phase 2/3 modal exclusivity across all 5 TopBar modal triggers
                string[] modalNames =
                {
                    "VillagerDirectoryModal",
                    "TradeModal",
                    "EconomyStatsModal",
                    "SaveLoadModal",
                    "SettingsModal"
                };
                string[] triggerBtnNames =
                {
                    "Btn_Sổ Dân",
                    "Btn_Chợ Phiên",
                    "Btn_Kinh Tế",
                    "Btn_Lưu / Tải",
                    "Btn_Cài Đặt"
                };

                Transform topControls = topBar.Find("TopControls");
                Assert.IsNotNull(topControls, "Missing TopControls button row under TopBar.");

                var modals = new GameObject[modalNames.Length];
                var triggers = new Button[triggerBtnNames.Length];
                for (int i = 0; i < modalNames.Length; i++)
                {
                    Transform mTr = canvasTr.Find(modalNames[i]);
                    Assert.IsNotNull(mTr, $"Missing modal widget GameObject '{modalNames[i]}'.");
                    modals[i] = mTr.gameObject;
                    Assert.IsFalse(modals[i].activeSelf, $"Modal '{modalNames[i]}' must start closed.");

                    Transform btnTr = FindDirectChild(topControls, triggerBtnNames[i]);
                    Assert.IsNotNull(btnTr, $"Missing TopBar modal button '{triggerBtnNames[i]}'.");
                    triggers[i] = btnTr.GetComponent<Button>();
                    Assert.IsNotNull(triggers[i], $"TopBar control '{triggerBtnNames[i]}' is missing Button component.");
                }

                for (int activeIdx = 0; activeIdx < modals.Length; activeIdx++)
                {
                    triggers[activeIdx].onClick.Invoke();
                    yield return null;

                    for (int checkIdx = 0; checkIdx < modals.Length; checkIdx++)
                    {
                        bool expectedOpen = checkIdx == activeIdx;
                        Assert.AreEqual(
                            expectedOpen,
                            modals[checkIdx].activeSelf,
                            $"Modal exclusivity failed after clicking '{triggerBtnNames[activeIdx]}': '{modalNames[checkIdx]}' activeSelf={modals[checkIdx].activeSelf}, expected={expectedOpen}.");
                    }
                }

                // Toggle the currently open SettingsModal closed
                triggers[modals.Length - 1].onClick.Invoke();
                yield return null;
                for (int i = 0; i < modals.Length; i++)
                    Assert.IsFalse(modals[i].activeSelf, $"All modals must be closed after toggling '{triggerBtnNames[modals.Length - 1]}' off.");

                // 4. Cycle ALL 3 RenderModes: PrimitiveGreybox -> ProceduralLowPoly -> BlenderCustomAssets -> PrimitiveGreybox
                Assert.AreEqual(VisualRenderMode.PrimitiveGreybox, readModel.ActiveRenderMode);

                commandBus.SetRenderMode(VisualRenderMode.ProceduralLowPoly);
                Assert.AreEqual(VisualRenderMode.ProceduralLowPoly, readModel.ActiveRenderMode);
                yield return null;

                commandBus.SetRenderMode(VisualRenderMode.BlenderCustomAssets);
                Assert.AreEqual(VisualRenderMode.BlenderCustomAssets, readModel.ActiveRenderMode);
                yield return null;

                commandBus.SetRenderMode(VisualRenderMode.PrimitiveGreybox);
                Assert.AreEqual(VisualRenderMode.PrimitiveGreybox, readModel.ActiveRenderMode);
                yield return null;

                // 5. Select a villager & toggle follow camera ON then OFF
                Assert.Greater(readModel.Sim.Villagers.Count, 0);
                int targetVillagerId = readModel.Sim.Villagers[0].Id;

                commandBus.SelectAndFocusVillager(targetVillagerId, follow: false);
                yield return null;
                Assert.AreEqual(targetVillagerId, readModel.SelectedVillagerId, "SelectAndFocusVillager must select target villager.");
                Assert.IsFalse(readModel.IsFollowingVillager, "Follow camera should remain off when follow=false.");

                commandBus.ToggleFollowSelectedVillager();
                yield return null;
                Assert.IsTrue(readModel.IsFollowingVillager, "ToggleFollowSelectedVillager must enable follow camera for selected villager.");

                commandBus.ToggleFollowSelectedVillager();
                yield return null;
                Assert.IsFalse(readModel.IsFollowingVillager, "Second ToggleFollowSelectedVillager must disable follow camera.");

                // 6. Place WoodenBridge, VillageGate, BuffaloBarn, RiverTradeDock at ProsperousTown & step 15 frames
                readModel.Sim.CurrentTier = VillageTier.ProsperousTown;

                var bridge = PlaceBridgeOnRiverShore(readModel.Sim, instant: true);
                var gate = PlaceBuildingNearCenter(readModel.Sim, BuildingType.VillageGate, instant: true);
                var barn = PlaceBuildingNearCenter(readModel.Sim, BuildingType.BuffaloBarn, instant: true);
                var dock = PlaceWaterEdgeBuilding(readModel.Sim, BuildingType.RiverTradeDock, instant: true);

                Assert.IsNotNull(bridge, "Should place WoodenBridge cleanly at ProsperousTown.");
                Assert.IsNotNull(gate, "Should place VillageGate cleanly at ProsperousTown.");
                Assert.IsNotNull(barn, "Should place BuffaloBarn cleanly at ProsperousTown.");
                Assert.IsNotNull(dock, "Should place RiverTradeDock cleanly at ProsperousTown.");
                Assert.GreaterOrEqual(readModel.Sim.Buffaloes.Count, 2, "BuffaloBarn should spawn buffaloes in PlayMode.");

                commandBus.SetTimeSpeed(1f);
                for (int frame = 0; frame < 15; frame++)
                    yield return null;

                for (int i = 0; i < readModel.Sim.Villagers.Count; i++)
                {
                    var v = readModel.Sim.Villagers[i];
                    Assert.IsFalse(float.IsNaN(v.X) || float.IsInfinity(v.X), $"Villager {v.Id} X became non-finite.");
                    Assert.IsFalse(float.IsNaN(v.Z) || float.IsInfinity(v.Z), $"Villager {v.Id} Z became non-finite.");
                }
                for (int i = 0; i < readModel.Sim.Buffaloes.Count; i++)
                {
                    var bf = readModel.Sim.Buffaloes[i];
                    Assert.IsFalse(float.IsNaN(bf.X) || float.IsInfinity(bf.X), $"Buffalo {bf.Id} X became non-finite.");
                    Assert.IsFalse(float.IsNaN(bf.Z) || float.IsInfinity(bf.Z), $"Buffalo {bf.Id} Z became non-finite.");
                }

                Assert.AreEqual(
                    0,
                    unexpectedErrors.Count,
                    "Unexpected LogType.Error / LogType.Exception encountered during Phase 3 PlayMode smoke test:\n"
                    + string.Join("\n---\n", unexpectedErrors));
            }
            finally
            {
                Application.logMessageReceived -= OnLog;
            }
        }

        [UnityTest]
        public IEnumerator MainScene_Phase4PostProcessingIconsSmokeVfxAndAnimatorBridgeRunCleanly()
        {
            var unexpectedErrors = new List<string>();
            void OnLog(string condition, string stackTrace, LogType type)
            {
                if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                    unexpectedErrors.Add($"[{type}] {condition}\n{stackTrace}");
            }

            Application.logMessageReceived += OnLog;
            try
            {
                // 1. Load MainScene.unity (build index 0), start peaceful village without welcome modal, step 5 frames
                AsyncOperation loadOp = SceneManager.LoadSceneAsync(0, LoadSceneMode.Single);
                Assert.IsNotNull(loadOp, "Failed to start loading MainScene (build index 0).");
                while (!loadOp.isDone)
                    yield return null;

                yield return null;

                var bootstrap = UnityEngine.Object.FindFirstObjectByType<GameBootstrap>();
                Assert.IsNotNull(bootstrap, "MainScene must contain an active GameBootstrap component.");

                IGameReadModel readModel = bootstrap;
                IGameCommandBus commandBus = bootstrap;

                commandBus.StartNewVillage(2026, true, showWelcome: false);
                for (int frame = 0; frame < 5; frame++)
                    yield return null;

                // 2. Verify Camera.main has URP UniversalAdditionalCameraData with post-processing enabled
                Camera mainCam = Camera.main;
                Assert.IsNotNull(mainCam, "MainScene must have an active Camera.main.");
                var urpCamData = mainCam.GetComponent<UniversalAdditionalCameraData>();
                Assert.IsNotNull(urpCamData, "Camera.main must have UniversalAdditionalCameraData.");
                Assert.IsTrue(
                    urpCamData.renderPostProcessing,
                    "Camera.main UniversalAdditionalCameraData.renderPostProcessing must be enabled.");

                // 3. Verify CozyVfxController exists in scene with active GlobalVolume
                var vfx = UnityEngine.Object.FindFirstObjectByType<CozyVfxController>();
                Assert.IsNotNull(vfx, "MainScene must contain an active CozyVfxController component.");
                Assert.IsNotNull(vfx.GlobalVolume, "CozyVfxController.GlobalVolume must be initialized.");
                Assert.IsTrue(
                    vfx.GlobalVolume.gameObject.activeInHierarchy && vfx.GlobalVolume.enabled,
                    "CozyVfxController.GlobalVolume must be active and enabled.");
                Assert.IsNotNull(vfx.GlobalVolume.profile, "CozyVfxController.GlobalVolume.profile must not be null.");

                VolumeProfile profile = vfx.GlobalVolume.profile;
                Assert.IsTrue(
                    profile.TryGet(out Bloom bloom) && bloom != null,
                    "MainScene CozyVfxController GlobalVolume must include Bloom.");

                // 4. Verify IGameReadModel.GetBuildingIcon(bt) resolves a valid non-null Sprite for ALL 25 BuildingTypes
                var allBuildings = (BuildingType[])Enum.GetValues(typeof(BuildingType));
                Assert.AreEqual(25, allBuildings.Length, "Expected 25 BuildingType definitions.");
                for (int i = 0; i < allBuildings.Length; i++)
                {
                    BuildingType bt = allBuildings[i];
                    Sprite icon = readModel.GetBuildingIcon(bt);
                    Assert.IsNotNull(icon, $"IGameReadModel.GetBuildingIcon({bt}) returned null.");
                    Assert.IsNotNull(icon.texture, $"Icon texture for {bt} must not be null.");
                }

                // 5. Switch to ProceduralLowPoly and BlenderCustomAssets at evening (19:30) so Campfire smoke VFX & warm lanterns activate
                readModel.Sim.Time.TimeOfDay = 19.5f;
                commandBus.SetTimeSpeed(1f);

                commandBus.SetRenderMode(VisualRenderMode.ProceduralLowPoly);
                Assert.AreEqual(VisualRenderMode.ProceduralLowPoly, readModel.ActiveRenderMode);
                for (int frame = 0; frame < 5; frame++)
                    yield return null;

                var activeParticles = UnityEngine.Object.FindObjectsByType<ParticleSystem>(
                    FindObjectsInactive.Include,
                    FindObjectsSortMode.None);
                Assert.Greater(
                    activeParticles.Length,
                    0,
                    "Expected Campfire/chimney smoke or atmospheric ParticleSystem instances in ProceduralLowPoly mode.");

                commandBus.SetRenderMode(VisualRenderMode.BlenderCustomAssets);
                Assert.AreEqual(VisualRenderMode.BlenderCustomAssets, readModel.ActiveRenderMode);
                readModel.Sim.Time.TimeOfDay = 19.5f;

                for (int frame = 0; frame < 10; frame++)
                    yield return null;

                for (int i = 0; i < readModel.Sim.Villagers.Count; i++)
                {
                    var v = readModel.Sim.Villagers[i];
                    Assert.IsFalse(float.IsNaN(v.X) || float.IsInfinity(v.X), $"Villager {v.Id} X became non-finite.");
                    Assert.IsFalse(float.IsNaN(v.Z) || float.IsInfinity(v.Z), $"Villager {v.Id} Z became non-finite.");
                }

                Assert.AreEqual(
                    0,
                    unexpectedErrors.Count,
                    "Unexpected LogType.Error / LogType.Exception encountered during Phase 4 PlayMode smoke test:\n"
                    + string.Join("\n---\n", unexpectedErrors));
            }
            finally
            {
                Application.logMessageReceived -= OnLog;
            }
        }

        private static Transform FindDirectChild(Transform parent, string exactName)
        {
            if (parent == null) return null;
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform child = parent.GetChild(i);
                if (child.name == exactName)
                    return child;
            }
            return null;
        }

        private static SaveSlotInfo FindSlot(IReadOnlyList<SaveSlotInfo> slots, int slotIndex)
        {
            if (slots == null) return null;
            for (int i = 0; i < slots.Count; i++)
                if (slots[i] != null && slots[i].SlotIndex == slotIndex)
                    return slots[i];
            return null;
        }

        private static BuildingInstance PlaceBuildingNearCenter(WorldSimulation sim, BuildingType type, bool instant)
        {
            float cx = WorldGrid.WorldSize * 0.5f;
            float cz = WorldGrid.WorldSize * 0.5f;

            for (float radius = 8f; radius <= 64f; radius += 3f)
            {
                int samples = Math.Max(12, (int)(radius * 1.5f));
                for (int i = 0; i < samples; i++)
                {
                    float angle = (float)(i * (Math.PI * 2.0 / samples));
                    float wx = cx + (float)Math.Cos(angle) * radius;
                    float wz = cz + (float)Math.Sin(angle) * radius;

                    if (sim.Economy.CanPlaceBuilding(sim, type, wx, wz, out _))
                        return sim.Economy.PlaceBuilding(sim, type, wx, wz, 0f, instant: instant);
                }
            }
            return null;
        }

        private static BuildingInstance PlaceWaterEdgeBuilding(WorldSimulation sim, BuildingType type, bool instant)
        {
            for (int gz = 18; gz < WorldGrid.GridSize - 18; gz++)
            {
                for (int gx = 18; gx < WorldGrid.GridSize - 18; gx++)
                {
                    if (sim.Grid.IsWater(gx, gz)) continue;
                    Vec2f pos = sim.Grid.GridToWorld(gx, gz);
                    if (sim.Economy.CanPlaceBuilding(sim, type, pos.X, pos.Z, out _))
                        return sim.Economy.PlaceBuilding(sim, type, pos.X, pos.Z, 0f, instant: instant);
                }
            }
            return null;
        }

        private static BuildingInstance PlaceBridgeOnRiverShore(WorldSimulation sim, bool instant)
        {
            int[] dxs = { 1, -1, 0, 0 };
            int[] dzs = { 0, 0, 1, -1 };

            for (int gz = 18; gz < WorldGrid.GridSize - 18; gz++)
            {
                for (int gx = 18; gx < WorldGrid.GridSize - 18; gx++)
                {
                    if (!sim.Grid.IsWater(gx, gz)) continue;
                    bool bordersLand = false;
                    for (int d = 0; d < 4; d++)
                    {
                        int nx = gx + dxs[d];
                        int nz = gz + dzs[d];
                        if (sim.Grid.InBounds(nx, nz) && !sim.Grid.IsWater(nx, nz))
                        {
                            bordersLand = true;
                            break;
                        }
                    }
                    if (!bordersLand) continue;

                    Vec2f pos = sim.Grid.GridToWorld(gx, gz);
                    if (sim.Economy.CanPlaceBuilding(sim, BuildingType.WoodenBridge, pos.X, pos.Z, out _))
                        return sim.Economy.PlaceBuilding(sim, BuildingType.WoodenBridge, pos.X, pos.Z, 0f, instant: instant);
                }
            }
            return null;
        }
    }
}
