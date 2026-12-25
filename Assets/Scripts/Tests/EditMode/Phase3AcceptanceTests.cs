using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using WhereKingdomsGrow.Core.Localization;
using WhereKingdomsGrow.Core.Model;
using WhereKingdomsGrow.Core.Systems;
using WhereKingdomsGrow.Runtime.Profiles;
using WhereKingdomsGrow.Runtime.Visuals;

namespace WhereKingdomsGrow.Tests
{
    /// <summary>
    /// Phase 3 Gameplay Lock Acceptance Test Suite (P3-1).
    /// Covers multi-seed generation, full 25-building catalog & Vietnamese localization,
    /// placement rules, demolition cleanup/refunds, all 13 resources & closed production chains,
    /// 4-tier progression + seasonal events, light defense non-destructive guardrails,
    /// and all 3 visual render factories across all 25 buildings & runtime entities.
    /// </summary>
    public class Phase3AcceptanceTests
    {
        [Test]
        public void A01_MultiSeedGeneration_ThreeDistinctSeedsProduceValidPlayableValleys()
        {
            int[] seeds = { 2026, 4242, 99999 };
            var terrainSignatures = new HashSet<string>();
            float cx = WorldGrid.WorldSize * 0.5f;
            float cz = WorldGrid.WorldSize * 0.5f;

            for (int s = 0; s < seeds.Length; s++)
            {
                int seed = seeds[s];
                var simA = new WorldSimulation();
                simA.InitializeNewVillage(seed, peacefulMode: true);

                var simB = new WorldSimulation();
                simB.InitializeNewVillage(seed, peacefulMode: true);

                // 1. Deterministic repeat
                Assert.AreEqual(simA.VillageName, simB.VillageName, $"Seed {seed} VillageName must be deterministic.");
                Assert.AreEqual(simA.Grid.ResourceNodes.Count, simB.Grid.ResourceNodes.Count, $"Seed {seed} ResourceNodes count must be deterministic.");
                Assert.AreEqual(simA.Villagers.Count, simB.Villagers.Count, $"Seed {seed} starter villager count must be deterministic.");
                for (int i = 0; i < simA.Villagers.Count; i++)
                {
                    Assert.AreEqual(simA.Villagers[i].Name, simB.Villagers[i].Name, $"Seed {seed} villager[{i}] name must be deterministic.");
                    Assert.AreEqual(simA.Villagers[i].X, simB.Villagers[i].X, 0.0001f);
                    Assert.AreEqual(simA.Villagers[i].Z, simB.Villagers[i].Z, 0.0001f);
                }

                for (int sample = 16; sample < WorldGrid.GridSize; sample += 24)
                {
                    Assert.AreEqual(
                        simA.Grid.Heights[sample, sample],
                        simB.Grid.Heights[sample, sample],
                        0.0001f,
                        $"Seed {seed} terrain height[{sample},{sample}] must repeat deterministically.");
                }

                // 2. Dry spawn meadow around campfire
                var campfire = simA.Buildings.Find(b => b.Type == BuildingType.Campfire);
                Assert.IsNotNull(campfire, $"Seed {seed} must initialize a starter Campfire.");
                Assert.IsFalse(simA.Grid.IsWaterAtWorld(campfire.X, campfire.Z), $"Seed {seed} Campfire must be on dry land.");

                for (int i = 0; i < 8; i++)
                {
                    float angle = (float)(i * (Math.PI * 2.0 / 8.0));
                    float mx = cx + (float)Math.Cos(angle) * 10f;
                    float mz = cz + (float)Math.Sin(angle) * 10f;
                    Assert.IsFalse(
                        simA.Grid.IsWaterAtWorld(mx, mz),
                        $"Seed {seed} spawn meadow around Campfire must be dry at ({mx:F1}, {mz:F1}).");
                }

                Assert.IsNotNull(
                    PlaceBuildingNearAnchor(simA, BuildingType.WoodcutterCamp, cx, cz, instant: false),
                    $"Seed {seed} spawn meadow should allow placing a starter WoodcutterCamp.");

                // 3. Water cells present for river/pond & dry land abundant
                int waterCells = 0;
                int dryCells = 0;
                double heightSum = 0.0;
                for (int gz = 0; gz < WorldGrid.GridSize; gz++)
                {
                    for (int gx = 0; gx < WorldGrid.GridSize; gx++)
                    {
                        heightSum += simA.Grid.Heights[gx, gz];
                        if (simA.Grid.IsWater(gx, gz)) waterCells++;
                        else dryCells++;
                    }
                }
                Assert.Greater(waterCells, 200, $"Seed {seed} must carve river/pond water cells (found {waterCells}).");
                Assert.Greater(dryCells, 8000, $"Seed {seed} must retain ample dry buildable valley cells (found {dryCells}).");

                // 4. >= 60 natural resource nodes covering all 5 node types
                Assert.GreaterOrEqual(simA.Grid.ResourceNodes.Count, 60, $"Seed {seed} must generate >= 60 natural resource nodes.");
                foreach (WorldNodeType nt in Enum.GetValues(typeof(WorldNodeType)))
                {
                    Assert.IsTrue(
                        simA.Grid.ResourceNodes.Exists(n => n.Type == nt),
                        $"Seed {seed} is missing natural resource node type {nt}.");
                }

                // 5. 6 starter villagers valid & within valley bounds
                Assert.AreEqual(6, simA.Villagers.Count, $"Seed {seed} must spawn 6 starter villagers.");
                for (int i = 0; i < simA.Villagers.Count; i++)
                {
                    var v = simA.Villagers[i];
                    Assert.IsFalse(float.IsNaN(v.X) || float.IsInfinity(v.X));
                    Assert.IsFalse(float.IsNaN(v.Z) || float.IsInfinity(v.Z));
                    Assert.GreaterOrEqual(v.X, 0f);
                    Assert.LessOrEqual(v.X, WorldGrid.WorldSize);
                    Assert.GreaterOrEqual(v.Z, 0f);
                    Assert.LessOrEqual(v.Z, WorldGrid.WorldSize);
                    Assert.IsFalse(simA.Grid.IsWaterAtWorld(v.X, v.Z), $"Seed {seed} villager {v.Name} spawned in water.");
                    Assert.IsFalse(string.IsNullOrWhiteSpace(v.Name));
                }

                string sig = $"{waterCells}:{simA.Grid.ResourceNodes.Count}:{Math.Round(heightSum, 2)}";
                terrainSignatures.Add(sig);
            }

            Assert.AreEqual(seeds.Length, terrainSignatures.Count, "All 3 distinct seeds should produce distinct playable valley layouts.");
        }

        [Test]
        public void A02_All25BuildingsCatalogAndLocalization_CompleteValidAndBuildable()
        {
            var allBuildings = (BuildingType[])Enum.GetValues(typeof(BuildingType));
            Assert.GreaterOrEqual(allBuildings.Length, 25, "BuildingType catalog must define at least 25 buildings.");

            var categoryCache = new Dictionary<BuildingCategory, List<BuildingDefinition>>();
            foreach (BuildingCategory cat in Enum.GetValues(typeof(BuildingCategory)))
            {
                string catName = ViLocalization.GetCategoryName(cat);
                AssertValidVietnameseText(catName, cat.ToString(), $"BuildingCategory.{cat}");
                categoryCache[cat] = BuildingCatalog.GetBuildableByCategory(cat);
            }

            for (int i = 0; i < allBuildings.Length; i++)
            {
                BuildingType bt = allBuildings[i];
                BuildingDefinition def = BuildingCatalog.Get(bt);
                Assert.IsNotNull(def, $"Missing BuildingCatalog definition for {bt}.");
                Assert.AreEqual(bt, def.Type, $"BuildingDefinition.Type mismatch for {bt}.");

                string viName = ViLocalization.GetBuildingName(bt);
                string viDesc = ViLocalization.GetBuildingDesc(bt);
                AssertValidVietnameseText(viName, bt.ToString(), $"BuildingName.{bt}");
                Assert.IsFalse(string.IsNullOrWhiteSpace(viDesc), $"BuildingDesc for {bt} must not be empty.");

                Assert.GreaterOrEqual(def.FootprintRadius, 1.5f, $"{bt} FootprintRadius must be >= 1.5f.");
                Assert.Greater(def.WorkSecondsRequired, 0f, $"{bt} WorkSecondsRequired must be > 0.");
                Assert.IsNotNull(def.BuildCosts, $"{bt} BuildCosts must not be null.");
                Assert.Greater(def.BuildCosts.Length, 0, $"{bt} BuildCosts must have at least one cost entry.");
                for (int c = 0; c < def.BuildCosts.Length; c++)
                    Assert.Greater(def.BuildCosts[c].Amount, 0, $"{bt} BuildCosts[{c}] amount must be > 0.");

                Assert.IsTrue(def.BuildableInMenu, $"{bt} must be BuildableInMenu == true.");
                Assert.IsTrue(
                    categoryCache[def.Category].Exists(d => d.Type == bt),
                    $"{bt} must appear in BuildingCatalog.GetBuildableByCategory({def.Category}).");
            }

            var allResources = (ResourceType[])Enum.GetValues(typeof(ResourceType));
            Assert.GreaterOrEqual(allResources.Length, 13, "ResourceType must define at least 13 resources.");
            for (int i = 0; i < allResources.Length; i++)
                AssertValidVietnameseText(ViLocalization.GetResourceName(allResources[i]), allResources[i].ToString(), $"ResourceType.{allResources[i]}");

            foreach (JobType jt in Enum.GetValues(typeof(JobType)))
                AssertValidVietnameseText(ViLocalization.GetJobName(jt), jt.ToString(), $"JobType.{jt}");

            foreach (Season s in Enum.GetValues(typeof(Season)))
                AssertValidVietnameseText(ViLocalization.GetSeasonName(s), s.ToString(), $"Season.{s}");

            foreach (WeatherType w in Enum.GetValues(typeof(WeatherType)))
                AssertValidVietnameseText(ViLocalization.GetWeatherName(w), w.ToString(), $"WeatherType.{w}");

            foreach (VillageTier tier in Enum.GetValues(typeof(VillageTier)))
                AssertValidVietnameseText(ViLocalization.GetTierName(tier), tier.ToString(), $"VillageTier.{tier}");

            foreach (VillagerState state in Enum.GetValues(typeof(VillagerState)))
                AssertValidVietnameseText(ViLocalization.GetStateName(state), state.ToString(), $"VillagerState.{state}");
        }

        [Test]
        public void A03_PlacementRules_WaterEdgeBridgeSlopeOverlapAndTierLocks()
        {
            var sim = new WorldSimulation();
            sim.InitializeNewVillage(2026, peacefulMode: true);
            Assert.AreEqual(VillageTier.PioneerCamp, sim.CurrentTier);

            // 1. Tier locks at PioneerCamp
            Assert.IsTrue(TryFindDryFarInlandSpot(sim, 6f, out Vec2f inlandSpot), "Could not locate open dry inland spot.");
            BuildingType[] tierLockedBuildings =
            {
                BuildingType.RicePaddy,
                BuildingType.WoodenBridge,
                BuildingType.CommunalHouse,
                BuildingType.BuffaloBarn,
                BuildingType.RiverTradeDock,
                BuildingType.Blacksmith,
                BuildingType.VillageMarket
            };

            for (int i = 0; i < tierLockedBuildings.Length; i++)
            {
                BuildingType bt = tierLockedBuildings[i];
                bool allowed = sim.Economy.CanPlaceBuilding(sim, bt, inlandSpot.X, inlandSpot.Z, out string reason);
                Assert.IsFalse(allowed, $"{bt} must be rejected at PioneerCamp due to tier lock.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(reason), $"Tier lock rejection for {bt} must provide a Vietnamese reason.");
                StringAssert.Contains("Cần đạt cấp", reason, $"{bt} rejection reason should explain required VillageTier.");
            }

            // Unlock all tiers to verify spatial placement rules
            sim.CurrentTier = VillageTier.ProsperousTown;

            // 2. Water-edge rules: FishingDock & RiverTradeDock reject far inland, accept water edge
            Assert.IsFalse(
                sim.Economy.CanPlaceBuilding(sim, BuildingType.FishingDock, inlandSpot.X, inlandSpot.Z, out _),
                "FishingDock must reject far inland placement.");
            Assert.IsFalse(
                sim.Economy.CanPlaceBuilding(sim, BuildingType.RiverTradeDock, inlandSpot.X, inlandSpot.Z, out _),
                "RiverTradeDock must reject far inland placement.");

            Assert.IsTrue(
                TryFindValidWaterEdgeSpot(sim, BuildingType.FishingDock, out Vec2f fishSpot),
                "FishingDock must accept a valid water-edge spot.");
            Assert.IsTrue(sim.Economy.CanPlaceBuilding(sim, BuildingType.FishingDock, fishSpot.X, fishSpot.Z, out _));

            Assert.IsTrue(
                TryFindValidWaterEdgeSpot(sim, BuildingType.RiverTradeDock, out Vec2f tradeDockSpot),
                "RiverTradeDock must accept a valid water-edge spot.");
            Assert.IsTrue(sim.Economy.CanPlaceBuilding(sim, BuildingType.RiverTradeDock, tradeDockSpot.X, tradeDockSpot.Z, out _));

            // 3. Bridge rules: WoodenBridge rejects dry-only inland spot, accepts spanning water near dry land
            Assert.IsFalse(
                sim.Economy.CanPlaceBuilding(sim, BuildingType.WoodenBridge, inlandSpot.X, inlandSpot.Z, out _),
                "WoodenBridge must reject dry-only inland spot.");

            Assert.IsTrue(
                TryFindRiverShoreBridgeSpot(sim, out Vec2f bridgeSpot),
                "WoodenBridge must accept a river cell bordering dry land.");
            Assert.IsTrue(sim.Economy.CanPlaceBuilding(sim, BuildingType.WoodenBridge, bridgeSpot.X, bridgeSpot.Z, out _));

            // 4. Non-water buildings reject underwater & overlapping spots
            Assert.IsTrue(TryFindDeepWaterSpot(sim, out Vec2f waterSpot), "Could not locate deep water cell.");
            Assert.IsFalse(
                sim.Economy.CanPlaceBuilding(sim, BuildingType.ThatchHut, waterSpot.X, waterSpot.Z, out _),
                "Non-water building ThatchHut must reject underwater spot.");
            Assert.IsFalse(
                sim.Economy.CanPlaceBuilding(sim, BuildingType.Storehouse, waterSpot.X, waterSpot.Z, out _),
                "Non-water building Storehouse must reject underwater spot.");

            var campfire = sim.Buildings.Find(b => b.Type == BuildingType.Campfire);
            Assert.IsNotNull(campfire);
            Assert.IsFalse(
                sim.Economy.CanPlaceBuilding(sim, BuildingType.ThatchHut, campfire.X, campfire.Z, out string overlapReason),
                "ThatchHut must reject overlapping existing Campfire.");
            StringAssert.Contains("Trùng vị trí", overlapReason);

            // 5. Steep slope rejection (> 0.58f) on an otherwise open dry inland cell
            sim.Grid.WorldToGrid(inlandSpot.X, inlandSpot.Z, out int sgx, out int sgz);
            Vec2f slopePos = sim.Grid.GridToWorld(sgx, sgz);
            Assert.IsTrue(
                sim.Economy.CanPlaceBuilding(sim, BuildingType.ThatchHut, slopePos.X, slopePos.Z, out _),
                "Baseline open dry inland spot should accept ThatchHut before steepening slope.");

            float baseH = Math.Max(WorldGrid.WaterLevel + 2.0f, sim.Grid.Heights[sgx, sgz]);
            sim.Grid.Heights[sgx, sgz] = baseH;
            sim.Grid.Heights[sgx + 1, sgz] = baseH + 4.2f;
            sim.Grid.Heights[sgx - 1, sgz] = baseH - 0.6f;
            Assert.Greater(sim.Grid.SampleSlope(slopePos.X, slopePos.Z), 0.58f, "Test terrain slope should exceed 0.58f.");

            Assert.IsFalse(
                sim.Economy.CanPlaceBuilding(sim, BuildingType.ThatchHut, slopePos.X, slopePos.Z, out string slopeReason),
                "ThatchHut must reject steep slope (> 0.58f).");
            StringAssert.Contains("dốc", slopeReason);
        }

        [Test]
        public void A04_DemolishBuilding_RefundsMaterialsProtectsLastCampfireAndCleansReferences()
        {
            var sim = new WorldSimulation();
            sim.InitializeNewVillage(2026, peacefulMode: true);
            sim.CurrentTier = VillageTier.ProsperousTown;
            sim.Economy.AutoAssignWorkers = false;

            // Ensure ample storage room so 40% demolition refunds are never clamped
            PlaceBuildingNearCenter(sim, BuildingType.Storehouse, instant: true);
            PlaceBuildingNearCenter(sim, BuildingType.Storehouse, instant: true);
            sim.Inventory.StorageCapacity = Math.Max(sim.Inventory.StorageCapacity, 2000);

            // 1. Last Campfire protection
            var campfire = sim.Buildings.Find(b => b.Type == BuildingType.Campfire);
            Assert.IsNotNull(campfire);
            Assert.IsFalse(
                sim.Economy.DemolishBuilding(sim, campfire.Id),
                "Demolishing the last remaining Campfire must be rejected.");
            Assert.IsNotNull(sim.GetBuildingById(campfire.Id), "Protected last Campfire must remain in sim.Buildings.");

            // 2. Demolish ThatchHut -> ~40% refund, unblocks grid, releases residents
            // Starter hut is already full (4/4); 2 homeless starter villagers will move into this new hut
            var hut = PlaceBuildingNearCenter(sim, BuildingType.ThatchHut, instant: true);
            Assert.IsNotNull(hut);
            sim.Economy.AssignHomelessVillagers(sim);
            Assert.Greater(hut.ResidentIds.Count, 0, "New ThatchHut should house the remaining homeless starter villagers.");
            var formerResidents = new List<int>(hut.ResidentIds);

            sim.Grid.WorldToGrid(hut.X, hut.Z, out int hutGx, out int hutGz);
            Assert.IsTrue(sim.Grid.Blocked[hutGx, hutGz], "Constructed ThatchHut should block its center grid cell.");

            int logBeforeHut = sim.Inventory.Get(ResourceType.Log);
            int bambooBeforeHut = sim.Inventory.Get(ResourceType.Bamboo);
            Assert.IsTrue(sim.Economy.DemolishBuilding(sim, hut.Id), "Demolishing ThatchHut should succeed.");

            Assert.IsNull(sim.GetBuildingById(hut.Id));
            Assert.IsFalse(sim.Grid.Blocked[hutGx, hutGz], "Demolishing ThatchHut must unblock its grid footprint.");
            Assert.AreEqual(logBeforeHut + ExpectedRefund(BuildingType.ThatchHut, ResourceType.Log), sim.Inventory.Get(ResourceType.Log));
            Assert.AreEqual(bambooBeforeHut + ExpectedRefund(BuildingType.ThatchHut, ResourceType.Bamboo), sim.Inventory.Get(ResourceType.Bamboo));
            for (int i = 0; i < formerResidents.Count; i++)
            {
                var v = sim.GetVillagerById(formerResidents[i]);
                Assert.IsNotNull(v);
                Assert.AreNotEqual(hut.Id, v.HomeBuildingId, "Released resident must no longer reference demolished ThatchHut.");
                Assert.AreEqual(-1, v.HomeBuildingId, "With starter hut full (4/4), released resident should have HomeBuildingId == -1.");
            }

            // 3. Place BuffaloBarn + RicePaddy -> assign worker & tie buffalo to paddy -> demolish paddy
            var barn = PlaceBuildingNearCenter(sim, BuildingType.BuffaloBarn, instant: true);
            Assert.IsNotNull(barn);
            Assert.GreaterOrEqual(sim.Buffaloes.Count, 2, "BuffaloBarn must spawn 2 buffaloes.");

            var paddy = PlaceBuildingNearAnchor(sim, BuildingType.RicePaddy, barn.X, barn.Z, instant: true);
            Assert.IsNotNull(paddy);
            paddy.DesiredWorkers = 1;
            sim.Economy.RebalanceWorkersForBuilding(sim, paddy);
            Assert.AreEqual(1, paddy.AssignedWorkerIds.Count, "RicePaddy should have 1 assigned farmer.");
            int farmerId = paddy.AssignedWorkerIds[0];

            // Tie both buffaloes' AssignedFarmId to the RicePaddy
            for (int i = 0; i < sim.Buffaloes.Count; i++)
                sim.Buffaloes[i].AssignedFarmId = paddy.Id;

            int logBeforePaddy = sim.Inventory.Get(ResourceType.Log);
            int bambooBeforePaddy = sim.Inventory.Get(ResourceType.Bamboo);
            Assert.IsTrue(sim.Economy.DemolishBuilding(sim, paddy.Id), "Demolishing RicePaddy should succeed.");

            Assert.IsNull(sim.GetBuildingById(paddy.Id));
            Assert.AreEqual(logBeforePaddy + ExpectedRefund(BuildingType.RicePaddy, ResourceType.Log), sim.Inventory.Get(ResourceType.Log));
            Assert.AreEqual(bambooBeforePaddy + ExpectedRefund(BuildingType.RicePaddy, ResourceType.Bamboo), sim.Inventory.Get(ResourceType.Bamboo));

            var formerFarmer = sim.GetVillagerById(farmerId);
            Assert.IsNotNull(formerFarmer);
            Assert.AreEqual(-1, formerFarmer.JobBuildingId, "Farmer must be released when RicePaddy is demolished.");
            Assert.AreEqual(JobType.Laborer, formerFarmer.Job, "Released farmer must return to JobType.Laborer.");

            for (int i = 0; i < sim.Buffaloes.Count; i++)
            {
                Assert.AreEqual(
                    -1,
                    sim.Buffaloes[i].AssignedFarmId,
                    $"Demolishing RicePaddy must clear AssignedFarmId on Buffalo {sim.Buffaloes[i].Id}.");
            }

            // 4. Demolish BuffaloBarn -> refunds ~40%, releases herder, removes buffaloes tied to demolished barn
            barn.DesiredWorkers = 1;
            sim.Economy.RebalanceWorkersForBuilding(sim, barn);
            Assert.AreEqual(1, barn.AssignedWorkerIds.Count);
            int herderId = barn.AssignedWorkerIds[0];

            int logBeforeBarn = sim.Inventory.Get(ResourceType.Log);
            int plankBeforeBarn = sim.Inventory.Get(ResourceType.Plank);
            int bambooBeforeBarn = sim.Inventory.Get(ResourceType.Bamboo);
            Assert.IsTrue(sim.Economy.DemolishBuilding(sim, barn.Id), "Demolishing BuffaloBarn should succeed.");

            Assert.IsNull(sim.GetBuildingById(barn.Id));
            Assert.AreEqual(logBeforeBarn + ExpectedRefund(BuildingType.BuffaloBarn, ResourceType.Log), sim.Inventory.Get(ResourceType.Log));
            Assert.AreEqual(plankBeforeBarn + ExpectedRefund(BuildingType.BuffaloBarn, ResourceType.Plank), sim.Inventory.Get(ResourceType.Plank));
            Assert.AreEqual(bambooBeforeBarn + ExpectedRefund(BuildingType.BuffaloBarn, ResourceType.Bamboo), sim.Inventory.Get(ResourceType.Bamboo));
            Assert.AreEqual(0, sim.Buffaloes.Count, "Demolishing BuffaloBarn must remove all buffaloes tied to that barn.");

            var formerHerder = sim.GetVillagerById(herderId);
            Assert.AreEqual(-1, formerHerder.JobBuildingId);
            Assert.AreEqual(JobType.Laborer, formerHerder.Job);

            // 5. Demolish WoodenBridge -> refunds ~40% and clears WorldGrid.Bridges[,]
            Assert.IsTrue(TryFindRiverShoreBridgeSpot(sim, out Vec2f bridgeSpot), "Could not find river shore spot for WoodenBridge.");
            var bridge = sim.Economy.PlaceBuilding(sim, BuildingType.WoodenBridge, bridgeSpot.X, bridgeSpot.Z, 0f, instant: true);
            Assert.IsNotNull(bridge);
            Assert.Greater(CountBridgeCells(sim.Grid), 0, "Constructed WoodenBridge must mark cells in WorldGrid.Bridges.");

            int logBeforeBridge = sim.Inventory.Get(ResourceType.Log);
            int plankBeforeBridge = sim.Inventory.Get(ResourceType.Plank);
            int bambooBeforeBridge = sim.Inventory.Get(ResourceType.Bamboo);
            Assert.IsTrue(sim.Economy.DemolishBuilding(sim, bridge.Id), "Demolishing WoodenBridge should succeed.");

            Assert.IsNull(sim.GetBuildingById(bridge.Id));
            Assert.AreEqual(0, CountBridgeCells(sim.Grid), "Demolishing the only WoodenBridge must clear all WorldGrid.Bridges cells.");
            Assert.AreEqual(logBeforeBridge + ExpectedRefund(BuildingType.WoodenBridge, ResourceType.Log), sim.Inventory.Get(ResourceType.Log));
            Assert.AreEqual(plankBeforeBridge + ExpectedRefund(BuildingType.WoodenBridge, ResourceType.Plank), sim.Inventory.Get(ResourceType.Plank));
            Assert.AreEqual(bambooBeforeBridge + ExpectedRefund(BuildingType.WoodenBridge, ResourceType.Bamboo), sim.Inventory.Get(ResourceType.Bamboo));
        }

        [Test]
        public void A05_All13ResourcesAndClosedProductionChains_ProduceAndTrackStats()
        {
            var producedAllTypes = new HashSet<ResourceType>();

            // 1. Gathering workshops (WoodcutterCamp -> Log & Bamboo, ForagerHut -> RawFood, StoneQuarry -> Stone & Iron)
            VerifyWorkshopProduction(
                BuildingType.WoodcutterCamp,
                new[] { ResourceType.Log, ResourceType.Bamboo },
                producedAllTypes,
                maxSteps: 1600);

            VerifyWorkshopProduction(
                BuildingType.ForagerHut,
                new[] { ResourceType.RawFood },
                producedAllTypes,
                maxSteps: 900);

            VerifyWorkshopProduction(
                BuildingType.StoneQuarry,
                new[] { ResourceType.Stone, ResourceType.Iron },
                producedAllTypes,
                maxSteps: 2200,
                anchorOffset: new Vec2f(-18f, 16f));

            // 2. Water-edge & processing workshops covering full closed production chains
            BuildingType[] processingWorkshops =
            {
                BuildingType.FishingDock,
                BuildingType.FirewoodYard,
                BuildingType.Sawmill,
                BuildingType.RiceMill,
                BuildingType.VillageKitchen,
                BuildingType.TeaHouse,
                BuildingType.Blacksmith,
                BuildingType.TailorWorkshop
            };

            for (int i = 0; i < processingWorkshops.Length; i++)
            {
                BuildingType wt = processingWorkshops[i];
                var def = BuildingCatalog.Get(wt);
                var expectedOutputs = new ResourceType[def.RecipeOutputs.Length];
                for (int k = 0; k < def.RecipeOutputs.Length; k++)
                    expectedOutputs[k] = def.RecipeOutputs[k].Type;

                VerifyWorkshopProduction(wt, expectedOutputs, producedAllTypes, maxSteps: 450);
            }

            // 3. RicePaddy harvest -> Paddy (completes all 13 ResourceTypes!)
            {
                var sim = CreateProductionTestSimulation();
                sim.Time.CurrentSeason = Season.Autumn;
                var paddy = PlaceBuildingNearCenter(sim, BuildingType.RicePaddy, instant: true);
                Assert.IsNotNull(paddy, "Failed to place RicePaddy for harvest production test.");
                sim.Inventory.StorageCapacity = 2000;
                paddy.IsCropPlanted = true;
                paddy.CropGrowth = 0.96f;
                paddy.LocalSoilFertility = 0.85f;
                paddy.DesiredWorkers = paddy.Definition.MaxWorkers;
                sim.Economy.RebalanceWorkersForBuilding(sim, paddy);
                PositionAssignedWorkersNearBuilding(sim, paddy);
                sim.Stats.Reset();

                int beforePaddy = sim.Inventory.Get(ResourceType.Paddy);
                for (int step = 0; step < 300; step++)
                {
                    KeepDaytimeHealthy(sim, Season.Autumn);
                    sim.Tick(0.1f);
                    if (sim.Stats.GetCurrentProduced(ResourceType.Paddy) > 0)
                        break;
                }

                Assert.Greater(sim.Inventory.Get(ResourceType.Paddy), beforePaddy, "RicePaddy harvest must add Paddy to Inventory.");
                Assert.Greater(sim.Stats.GetCurrentProduced(ResourceType.Paddy), 0, "RicePaddy harvest must record Paddy in sim.Stats.");
                producedAllTypes.Add(ResourceType.Paddy);
            }

            // Verify every single one of the 13 ResourceTypes was produced & tracked across the closed chains
            var allTypes = ResourceInventory.AllTypes;
            Assert.AreEqual(13, allTypes.Length, "Expected exactly 13 ResourceTypes.");
            for (int i = 0; i < allTypes.Length; i++)
            {
                Assert.IsTrue(
                    producedAllTypes.Contains(allTypes[i]),
                    $"ResourceType.{allTypes[i]} was not produced across the closed production chain suite.");
            }
        }

        [Test]
        public void A06_VillageTierProgression_AllFourTiersAndSeasonalEvents()
        {
            var sim = new WorldSimulation();
            sim.InitializeNewVillage(2026, peacefulMode: true);
            Assert.AreEqual(VillageTier.PioneerCamp, sim.CurrentTier);

            // Tier 0 -> Tier 1 (SmallHamlet: >= 8 pop, >= 4 constructed, >= 52% happiness)
            PlaceBuildingNearCenter(sim, BuildingType.ThatchHut, instant: true);
            PlaceBuildingNearCenter(sim, BuildingType.VillageWell, instant: true);
            while (sim.Villagers.Count < 8) sim.SpawnNewVillager(false);
            SetAllHappiness(sim, 75f);

            sim.Progression.EvaluateVillageTier(sim);
            Assert.AreEqual(VillageTier.SmallHamlet, sim.CurrentTier, "Village should advance to SmallHamlet.");

            // Tier 1 -> Tier 2 (AncientVillage: >= 14 pop, >= 8 constructed, >= 60% happiness)
            for (int i = 0; i < 4; i++)
                Assert.IsNotNull(PlaceBuildingNearCenter(sim, BuildingType.ThatchHut, instant: true));
            while (sim.Villagers.Count < 14) sim.SpawnNewVillager(false);
            SetAllHappiness(sim, 78f);

            sim.Progression.EvaluateVillageTier(sim);
            Assert.AreEqual(VillageTier.AncientVillage, sim.CurrentTier, "Village should advance to AncientVillage.");

            // Tier 2 -> Tier 3 (ProsperousTown: >= 22 pop, >= 66% happiness, AND CommunalHouse constructed)
            while (sim.Villagers.Count < 22) sim.SpawnNewVillager(false);
            SetAllHappiness(sim, 82f);

            // Without CommunalHouse, must remain AncientVillage
            sim.Progression.EvaluateVillageTier(sim);
            Assert.AreEqual(VillageTier.AncientVillage, sim.CurrentTier, "ProsperousTown must require a constructed CommunalHouse.");

            Assert.IsNotNull(PlaceBuildingNearCenter(sim, BuildingType.CommunalHouse, instant: true));
            sim.Progression.EvaluateVillageTier(sim);
            Assert.AreEqual(VillageTier.ProsperousTown, sim.CurrentTier, "Village should advance to ProsperousTown once CommunalHouse is built.");

            // Seasonal Events: MerchantVisit (decline + insufficient reject + accept)
            sim.Inventory.StorageCapacity = 2000;
            sim.Inventory.Set(ResourceType.Bamboo, 5);
            sim.Inventory.Set(ResourceType.Coat, 2);

            sim.ActiveEvent = new VillageEvent
            {
                Id = sim.AllocateId(),
                Type = VillageEventType.MerchantVisit,
                Title = "Thương Buôn Ghé Chợ",
                Description = "Đổi 10 Tre lấy 4 Áo ấm.",
                RemainingSeconds = 50f,
                OfferGiveType = ResourceType.Bamboo,
                OfferGiveAmount = 10,
                OfferReceiveType = ResourceType.Coat,
                OfferReceiveAmount = 4
            };

            // Insufficient resources -> accept fails cleanly without consuming/resolving
            Assert.IsFalse(sim.Progression.ResolveActiveEvent(sim, accept: true), "MerchantVisit accept must fail when stock is insufficient.");
            Assert.IsNotNull(sim.ActiveEvent);
            Assert.AreEqual(5, sim.Inventory.Get(ResourceType.Bamboo));
            Assert.AreEqual(2, sim.Inventory.Get(ResourceType.Coat));

            // Decline MerchantVisit
            Assert.IsTrue(sim.Progression.ResolveActiveEvent(sim, accept: false), "Declining MerchantVisit should resolve cleanly.");
            Assert.IsNull(sim.ActiveEvent);
            Assert.AreEqual(5, sim.Inventory.Get(ResourceType.Bamboo));
            Assert.AreEqual(2, sim.Inventory.Get(ResourceType.Coat));

            // Accept MerchantVisit with sufficient stock
            sim.Inventory.Set(ResourceType.Bamboo, 20);
            sim.ActiveEvent = new VillageEvent
            {
                Id = sim.AllocateId(),
                Type = VillageEventType.MerchantVisit,
                Title = "Thương Buôn Ghé Chợ",
                Description = "Đổi 10 Tre lấy 4 Áo ấm.",
                RemainingSeconds = 50f,
                OfferGiveType = ResourceType.Bamboo,
                OfferGiveAmount = 10,
                OfferReceiveType = ResourceType.Coat,
                OfferReceiveAmount = 4
            };
            Assert.IsTrue(sim.Progression.ResolveActiveEvent(sim, accept: true), "Accepting MerchantVisit with sufficient stock should succeed.");
            Assert.IsNull(sim.ActiveEvent);
            Assert.AreEqual(10, sim.Inventory.Get(ResourceType.Bamboo));
            Assert.AreEqual(6, sim.Inventory.Get(ResourceType.Coat));

            // Seasonal Events: HarvestFestival (natural Autumn spawn -> decline -> re-spawn -> accept)
            sim.ActiveEvent = null;
            sim.FestivalHappinessBoost = 0f;
            sim.Progression.OnNewSeason(sim, Season.Autumn, 2);
            Assert.IsNotNull(sim.ActiveEvent, "Autumn transition should spawn HarvestFestival event when no event is active.");
            Assert.AreEqual(VillageEventType.HarvestFestival, sim.ActiveEvent.Type);

            Assert.IsTrue(sim.Progression.ResolveActiveEvent(sim, accept: false), "Declining HarvestFestival should succeed.");
            Assert.IsNull(sim.ActiveEvent);
            Assert.AreEqual(0f, sim.FestivalHappinessBoost, 0.001f);

            sim.Inventory.Set(ResourceType.Meal, 10);
            SetAllHappiness(sim, 60f);
            sim.ActiveEvent = new VillageEvent
            {
                Id = sim.AllocateId(),
                Type = VillageEventType.HarvestFestival,
                Title = "Đêm Hội Sân Đình",
                Description = "Mừng mùa gặt bình an.",
                RemainingSeconds = 50f
            };
            Assert.IsTrue(sim.Progression.ResolveActiveEvent(sim, accept: true), "Accepting HarvestFestival should succeed.");
            Assert.IsNull(sim.ActiveEvent);
            Assert.Greater(sim.FestivalHappinessBoost, 0f, "Accepting HarvestFestival must activate FestivalHappinessBoost.");
            Assert.AreEqual(7, sim.Inventory.Get(ResourceType.Meal), "HarvestFestival consumes 3 Meals when available.");
            Assert.GreaterOrEqual(sim.GetAverageHappiness(), 75f, "HarvestFestival must boost villager happiness.");

            // Seasonal Events: MigrantArrival (decline -> accept)
            int popBeforeMigrants = sim.Villagers.Count;
            sim.ActiveEvent = new VillageEvent
            {
                Id = sim.AllocateId(),
                Type = VillageEventType.MigrantArrival,
                Title = "Đoàn Người Di Cư",
                Description = "3 cư dân xin nhập làng.",
                RemainingSeconds = 50f,
                MigrantCount = 3
            };
            Assert.IsTrue(sim.Progression.ResolveActiveEvent(sim, accept: false), "Declining MigrantArrival should succeed.");
            Assert.IsNull(sim.ActiveEvent);
            Assert.AreEqual(popBeforeMigrants, sim.Villagers.Count, "Declining MigrantArrival must not change population.");

            sim.ActiveEvent = new VillageEvent
            {
                Id = sim.AllocateId(),
                Type = VillageEventType.MigrantArrival,
                Title = "Đoàn Người Di Cư",
                Description = "3 cư dân xin nhập làng.",
                RemainingSeconds = 50f,
                MigrantCount = 3
            };
            Assert.IsTrue(sim.Progression.ResolveActiveEvent(sim, accept: true), "Accepting MigrantArrival should succeed.");
            Assert.IsNull(sim.ActiveEvent);
            Assert.AreEqual(popBeforeMigrants + 3, sim.Villagers.Count, "Accepting MigrantArrival must add MigrantCount villagers.");
        }

        [Test]
        public void A07_LightDefense_NonDestructiveGuarantee_PalisadeGateSlowAndMilitiaAutoStandDown()
        {
            Assert.IsTrue(BuildingCatalog.Get(BuildingType.BambooPalisade).IsPalisade, "BambooPalisade must have IsPalisade == true.");
            Assert.IsTrue(BuildingCatalog.Get(BuildingType.VillageGate).IsPalisade, "VillageGate must have IsPalisade == true.");

            var sim = new WorldSimulation();
            sim.InitializeNewVillage(2026, peacefulMode: false);
            sim.CurrentTier = VillageTier.AncientVillage;
            Assert.IsFalse(sim.Defense.PeacefulMode, "Light Defense must be enabled.");

            float cx = WorldGrid.WorldSize * 0.5f;
            float cz = WorldGrid.WorldSize * 0.5f;

            // 1. Verify BOTH BambooPalisade and VillageGate slow nearby threats (~0.35x speed)
            float openDist = MeasureThreatStepDistance(sim, new Vec2f(cx + 26f, cz), dt: 0.5f);

            var palisade = PlaceBuildingNearAnchor(sim, BuildingType.BambooPalisade, cx + 26f, cz, instant: true);
            Assert.IsNotNull(palisade, "Failed to place BambooPalisade.");
            float palisadeDist = MeasureThreatStepDistance(sim, new Vec2f(palisade.X + 1.5f, palisade.Z), dt: 0.5f);
            Assert.Less(
                palisadeDist,
                openDist * 0.5f,
                $"BambooPalisade should slow nearby threat (palisadeDist={palisadeDist:F3} vs openDist={openDist:F3}).");

            var gate = PlaceBuildingNearAnchor(sim, BuildingType.VillageGate, cx - 26f, cz, instant: true);
            Assert.IsNotNull(gate, "Failed to place VillageGate.");
            float gateDist = MeasureThreatStepDistance(sim, new Vec2f(gate.X - 1.5f, gate.Z), dt: 0.5f);
            Assert.Less(
                gateDist,
                openDist * 0.5f,
                $"VillageGate should slow nearby threat (gateDist={gateDist:F3} vs openDist={openDist:F3}).");

            // 2. Non-destructive cozy guarantee: prolonged threat attack NEVER drops any building Integrity < 70f
            var campfire = sim.Buildings.Find(b => b.Type == BuildingType.Campfire);
            Assert.IsNotNull(campfire);
            int buildingCountBefore = sim.Buildings.Count;

            var persistentWolf = new ThreatEntity
            {
                Id = sim.AllocateId(),
                Type = ThreatType.ForestWolf,
                X = campfire.X + 1.8f,
                Z = campfire.Z,
                Health = 500f,
                MaxHealth = 500f,
                SpawnEdge = new Vec2f(20f, 20f)
            };
            sim.Threats.Add(persistentWolf);

            for (int step = 0; step < 200; step++)
            {
                persistentWolf.StolenFood = 0;
                persistentWolf.IsRetreating = false;
                persistentWolf.Health = 500f;
                sim.Defense.Tick(sim, 0.25f);
            }

            Assert.AreEqual(buildingCountBefore, sim.Buildings.Count, "Prolonged threat attacks must NEVER destroy any building.");
            Assert.Less(campfire.Integrity, 100f, "Prolonged threat attack should register minor repairable damage.");
            for (int i = 0; i < sim.Buildings.Count; i++)
            {
                Assert.GreaterOrEqual(
                    sim.Buildings[i].Integrity,
                    70f,
                    $"Building {sim.Buildings[i].Type} Integrity ({sim.Buildings[i].Integrity}) dropped below cozy 70f floor!");
            }

            sim.Threats.Clear();

            // 3. Militia Rally: activates adults, NEVER children or elders, defeats threat, auto-stands down
            var child = sim.SpawnNewVillager(isChild: true);
            child.Age = 8;
            var elder = sim.SpawnNewVillager(isChild: false);
            elder.Age = 65;

            Assert.IsTrue(child.IsChild);
            Assert.IsTrue(elder.IsElder);

            var invader = new ThreatEntity
            {
                Id = sim.AllocateId(),
                Type = ThreatType.ForestWolf,
                X = cx + 4.0f,
                Z = cz + 1.5f,
                Health = 32f,
                MaxHealth = 32f,
                SpawnEdge = new Vec2f(cx + 42f, cz + 42f)
            };
            sim.Threats.Add(invader);

            sim.Time.TimeOfDay = 10.0f;
            sim.Defense.ToggleMilitiaRally(sim, true);
            Assert.IsTrue(sim.Defense.MilitiaRallied);

            bool sawAdultMilitia = false;
            bool threatClearedAndStoodDown = false;

            for (int step = 0; step < 450; step++)
            {
                sim.Tick(0.1f);

                Assert.IsFalse(child.IsMilitiaActive, "Children must NEVER be activated as Militia.");
                Assert.AreNotEqual(VillagerState.Defending, child.State, "Children must NEVER enter Defending state.");
                Assert.IsFalse(elder.IsMilitiaActive, "Elders must NEVER be activated as Militia.");
                Assert.AreNotEqual(VillagerState.Defending, elder.State, "Elders must NEVER enter Defending state.");

                for (int i = 0; i < sim.Villagers.Count; i++)
                {
                    var v = sim.Villagers[i];
                    if (v.Age >= 16 && !v.IsElder && v.IsMilitiaActive && v.State == VillagerState.Defending)
                        sawAdultMilitia = true;
                }

                if (sim.Threats.Count == 0 && !sim.Defense.MilitiaRallied)
                {
                    threatClearedAndStoodDown = true;
                    break;
                }
            }

            Assert.IsTrue(sawAdultMilitia, "Militia Rally must activate working-age adult villagers to defend.");
            Assert.AreEqual(0, sim.Threats.Count, "Rallied adult militia should defeat/clear the active threat.");
            Assert.IsTrue(threatClearedAndStoodDown, "Militia must automatically stand down once all threats clear.");

            // Step a few ticks to verify villagers clear IsMilitiaActive cleanly after stand-down
            for (int i = 0; i < 5; i++)
                sim.Tick(0.1f);

            for (int i = 0; i < sim.Villagers.Count; i++)
                Assert.IsFalse(sim.Villagers[i].IsMilitiaActive, $"Villager {sim.Villagers[i].Name} remained IsMilitiaActive after stand-down.");
        }

        [Test]
        public void A08_AllThreeRenderModes_BuildAll25BuildingsWithinFootprintTolerance()
        {
            var allBuildings = (BuildingType[])Enum.GetValues(typeof(BuildingType));
            Assert.GreaterOrEqual(allBuildings.Length, 25);

            var loadedRegistry = Resources.Load<VisualRegistrySO>("VisualRegistry");
            VisualRegistrySO tempRegistry = loadedRegistry == null ? ScriptableObject.CreateInstance<VisualRegistrySO>() : null;
            VisualRegistrySO registry = loadedRegistry ?? tempRegistry;

            var root = new GameObject("TempPhase3AllRenderModesRoot");
            root.transform.position = Vector3.zero;
            root.transform.rotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;

            try
            {
                var factories = new (string Name, IVillageModelFactory Factory)[]
                {
                    ("PrimitiveGreybox", new GreyboxModelFactory()),
                    ("ProceduralLowPoly", new VietnameseModelFactory(registry, useCustomOverrides: false)),
                    ("BlenderCustomAssets", new VietnameseModelFactory(registry, useCustomOverrides: true))
                };

                for (int f = 0; f < factories.Length; f++)
                {
                    string modeName = factories[f].Name;
                    IVillageModelFactory factory = factories[f].Factory;

                    // 1. All 25 Buildings across Stages 0, 1, 2 + Placement Ghost + Ground/Footprint Bounds
                    for (int i = 0; i < allBuildings.Length; i++)
                    {
                        BuildingType bt = allBuildings[i];
                        BuildingDefinition def = BuildingCatalog.Get(bt);

                        var b = new BuildingInstance
                        {
                            Id = f * 1000 + i + 1,
                            Type = bt,
                            IsConstructed = false,
                            BuildWorkDone = 0f,
                            BuildWorkRequired = 10f
                        };

                        var handle = factory.CreateBuildingVisual(b, root.transform);
                        Assert.IsNotNull(handle, $"{modeName}: null handle for {bt} Stage 0.");
                        Assert.AreEqual(0, handle.CurrentStage, $"{modeName}: expected Stage 0 for {bt}.");
                        AssertValidMeshesAndMaterials(handle.ModelRoot, $"{modeName} {bt} Stage 0");

                        b.BuildWorkDone = 5f;
                        factory.RebuildBuildingStage(handle, b);
                        Assert.AreEqual(1, handle.CurrentStage, $"{modeName}: expected Stage 1 for {bt}.");
                        AssertValidMeshesAndMaterials(handle.ModelRoot, $"{modeName} {bt} Stage 1");

                        b.IsConstructed = true;
                        b.BuildWorkDone = 10f;
                        factory.RebuildBuildingStage(handle, b);
                        Assert.AreEqual(2, handle.CurrentStage, $"{modeName}: expected Stage 2 for {bt}.");
                        Bounds stage2Bounds = AssertValidMeshesAndMaterials(handle.ModelRoot, $"{modeName} {bt} Stage 2");

                        bool hasRiverPilings = bt == BuildingType.WoodenBridge || bt == BuildingType.FishingDock || bt == BuildingType.RiverTradeDock;
                        float minAllowedY = hasRiverPilings ? -2.6f : -0.25f;
                        float maxAllowedBottomY = hasRiverPilings ? 0.45f : 0.25f;

                        Assert.GreaterOrEqual(
                            stage2Bounds.min.y,
                            minAllowedY,
                            $"{modeName} {bt} Stage 2 bottom min.y={stage2Bounds.min.y:F3} sank below tolerance {minAllowedY:F2}.");
                        Assert.LessOrEqual(
                            stage2Bounds.min.y,
                            maxAllowedBottomY,
                            $"{modeName} {bt} Stage 2 bottom min.y={stage2Bounds.min.y:F3} floats above tolerance {maxAllowedBottomY:F2}.");
                        Assert.Greater(stage2Bounds.max.y, 0.15f, $"{modeName} {bt} Stage 2 must have positive height.");

                        float maxHalfXZ = Math.Max(
                            Math.Max(Math.Abs(stage2Bounds.min.x), Math.Abs(stage2Bounds.max.x)),
                            Math.Max(Math.Abs(stage2Bounds.min.z), Math.Abs(stage2Bounds.max.z)));
                        float footprintLimit = Math.Max(def.FootprintRadius * 1.6f, def.FootprintRadius + 1.5f);
                        Assert.LessOrEqual(
                            maxHalfXZ,
                            footprintLimit,
                            $"{modeName} {bt} XZ extent {maxHalfXZ:F2}m exceeds footprint tolerance {footprintLimit:F2}m (FootprintRadius={def.FootprintRadius:F2}m).");

                        var ghost = factory.CreatePlacementGhost(bt);
                        Assert.IsNotNull(ghost, $"{modeName}: null placement ghost for {bt}.");
                        AssertValidMeshesAndMaterials(ghost, $"{modeName} Ghost {bt}");
                        UnityEngine.Object.DestroyImmediate(ghost);
                    }

                    // 2. Villagers (male + female)
                    for (int g = 0; g < 2; g++)
                    {
                        var vHandle = factory.CreateVillagerVisual(
                            new VillagerEntity { Id = f * 100 + g + 1, Name = g == 0 ? "Nguyễn Văn An" : "Trần Thị Mai", IsFemale = g == 1 },
                            root.transform);
                        Assert.IsNotNull(vHandle, $"{modeName}: null villager handle.");
                        Assert.IsNotNull(vHandle.BodyRoot, $"{modeName}: null villager BodyRoot.");
                        Bounds vBounds = AssertValidMeshesAndMaterials(vHandle.BodyRoot.gameObject, $"{modeName} Villager[{g}]");
                        Assert.GreaterOrEqual(vBounds.min.y, -0.15f, $"{modeName} Villager[{g}] bottom sank below y=0.");
                        Assert.LessOrEqual(vBounds.min.y, 0.20f, $"{modeName} Villager[{g}] bottom floats above y=0.");
                    }

                    // 3. Buffalo
                    var buffaloGo = factory.CreateBuffaloVisual(new BuffaloEntity { Id = f + 1, BarnBuildingId = 1 }, root.transform);
                    Bounds bufBounds = AssertValidMeshesAndMaterials(buffaloGo, $"{modeName} Buffalo");
                    Assert.GreaterOrEqual(bufBounds.min.y, -0.15f, $"{modeName} Buffalo bottom sank below y=0.");
                    Assert.LessOrEqual(bufBounds.min.y, 0.20f, $"{modeName} Buffalo bottom floats above y=0.");

                    // 4. TradeBoat
                    var boatGo = factory.CreateTradeBoatVisual(root.transform);
                    Bounds boatBounds = AssertValidMeshesAndMaterials(boatGo, $"{modeName} TradeBoat");
                    Assert.GreaterOrEqual(boatBounds.min.y, -0.35f, $"{modeName} TradeBoat hull sank too far below water surface.");
                    Assert.LessOrEqual(boatBounds.min.y, 0.35f, $"{modeName} TradeBoat hull floats too high above water surface.");

                    // 5. RiverLantern
                    var lanternGo = factory.CreateRiverLanternVisual(root.transform);
                    Bounds lanternBounds = AssertValidMeshesAndMaterials(lanternGo, $"{modeName} RiverLantern");
                    Assert.GreaterOrEqual(lanternBounds.min.y, -0.15f, $"{modeName} RiverLantern bottom sank below water surface.");
                    Assert.LessOrEqual(lanternBounds.min.y, 0.25f, $"{modeName} RiverLantern bottom floats above water surface.");

                    // 6. All 5 Resource Nodes (boulders/ore veins embed gently into sloped hillsides)
                    foreach (WorldNodeType nt in Enum.GetValues(typeof(WorldNodeType)))
                    {
                        var nodeGo = factory.CreateResourceNodeVisual(new WorldResourceNode { Id = f * 10 + (int)nt + 1, Type = nt }, root.transform);
                        Bounds nodeBounds = AssertValidMeshesAndMaterials(nodeGo, $"{modeName} Node {nt}");
                        Assert.GreaterOrEqual(nodeBounds.min.y, -0.55f, $"{modeName} Node {nt} sank below y=0 tolerance.");
                        Assert.LessOrEqual(nodeBounds.min.y, 0.25f, $"{modeName} Node {nt} floats above y=0 tolerance.");
                    }

                    // 7. All 2 Threats
                    foreach (ThreatType tt in Enum.GetValues(typeof(ThreatType)))
                    {
                        var threatGo = factory.CreateThreatVisual(new ThreatEntity { Id = f * 10 + (int)tt + 1, Type = tt }, root.transform);
                        Bounds threatBounds = AssertValidMeshesAndMaterials(threatGo, $"{modeName} Threat {tt}");
                        Assert.GreaterOrEqual(threatBounds.min.y, -0.15f, $"{modeName} Threat {tt} sank below y=0.");
                        Assert.LessOrEqual(threatBounds.min.y, 0.55f, $"{modeName} Threat {tt} floats too high above y=0.");
                    }

                    // 8. Arrow
                    var arrowGo = factory.CreateArrowVisual(root.transform);
                    AssertValidMeshesAndMaterials(arrowGo, $"{modeName} Arrow");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
                if (tempRegistry != null)
                    UnityEngine.Object.DestroyImmediate(tempRegistry);
            }
        }

        // ==================== HELPERS ====================

        private static void AssertValidVietnameseText(string localized, string rawEnumName, string context)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(localized), $"{context} returned null or empty localization.");
            Assert.AreNotEqual(rawEnumName, localized, $"{context} fell back to untranslated enum name '{rawEnumName}'.");
        }

        private static Bounds AssertValidMeshesAndMaterials(GameObject go, string context)
        {
            Assert.IsNotNull(go, $"{context} GameObject is null.");
            var filters = go.GetComponentsInChildren<MeshFilter>(includeInactive: false);
            Assert.Greater(filters.Length, 0, $"{context} has zero active MeshFilter components.");

            bool hasBounds = false;
            Bounds combined = default;

            for (int i = 0; i < filters.Length; i++)
            {
                MeshFilter mf = filters[i];
                Assert.IsNotNull(mf.sharedMesh, $"{context} ({mf.name}) has null sharedMesh.");
                Assert.Greater(mf.sharedMesh.vertexCount, 0, $"{context} ({mf.name}) has empty mesh (0 vertices).");

                var mr = mf.GetComponent<MeshRenderer>();
                Assert.IsNotNull(mr, $"{context} ({mf.name}) is missing MeshRenderer.");
                Assert.IsNotNull(mr.sharedMaterial, $"{context} ({mf.name}) has null sharedMaterial.");
                Assert.IsNotNull(mr.sharedMaterial.shader, $"{context} ({mf.name}) material has null shader.");

                Bounds localBounds = mf.sharedMesh.bounds;
                Matrix4x4 mtx = mf.transform.localToWorldMatrix;
                Vector3 c = localBounds.center;
                Vector3 e = localBounds.extents;

                for (int sx = -1; sx <= 1; sx += 2)
                {
                    for (int sy = -1; sy <= 1; sy += 2)
                    {
                        for (int sz = -1; sz <= 1; sz += 2)
                        {
                            Vector3 corner = mtx.MultiplyPoint3x4(new Vector3(c.x + sx * e.x, c.y + sy * e.y, c.z + sz * e.z));
                            if (!hasBounds)
                            {
                                combined = new Bounds(corner, Vector3.zero);
                                hasBounds = true;
                            }
                            else
                            {
                                combined.Encapsulate(corner);
                            }
                        }
                    }
                }
            }

            Assert.IsTrue(hasBounds, $"{context} produced no geometric bounds.");
            return combined;
        }

        private static WorldSimulation CreateProductionTestSimulation()
        {
            var sim = new WorldSimulation();
            sim.InitializeNewVillage(2026, peacefulMode: true);
            sim.CurrentTier = VillageTier.ProsperousTown;
            sim.Economy.AutoAssignWorkers = false;
            sim.Time.CurrentSeason = Season.Summer;
            sim.Time.TimeOfDay = 8.0f;
            sim.Time.CurrentWeather = WeatherType.Clear;
            sim.Time.SpeedMultiplier = 1f;

            for (int i = 0; i < sim.Villagers.Count; i++)
            {
                var v = sim.Villagers[i];
                v.HasTools = true;
                v.HasWarmCoat = true;
                v.Hunger = 95f;
                v.Warmth = 95f;
                v.Rest = 95f;
                v.Happiness = 85f;
            }
            return sim;
        }

        private static void VerifyWorkshopProduction(
            BuildingType workshopType,
            ResourceType[] expectedOutputs,
            HashSet<ResourceType> producedTracker,
            int maxSteps,
            Vec2f? anchorOffset = null)
        {
            var sim = CreateProductionTestSimulation();
            var def = BuildingCatalog.Get(workshopType);

            BuildingInstance work;
            if (def.RequiresWaterEdge)
            {
                Assert.IsTrue(TryFindValidWaterEdgeSpot(sim, workshopType, out Vec2f spot), $"Could not find water-edge spot for {workshopType}.");
                work = sim.Economy.PlaceBuilding(sim, workshopType, spot.X, spot.Z, 0f, instant: true);
            }
            else if (anchorOffset.HasValue)
            {
                float cx = WorldGrid.WorldSize * 0.5f + anchorOffset.Value.X;
                float cz = WorldGrid.WorldSize * 0.5f + anchorOffset.Value.Z;
                work = PlaceBuildingNearAnchor(sim, workshopType, cx, cz, instant: true);
            }
            else
            {
                work = PlaceBuildingNearCenter(sim, workshopType, instant: true);
            }
            Assert.IsNotNull(work, $"Failed to place {workshopType}.");

            sim.Inventory.StorageCapacity = 2000;
            sim.Inventory.Set(ResourceType.Log, 40);
            sim.Inventory.Set(ResourceType.Bamboo, 40);
            sim.Inventory.Set(ResourceType.Firewood, 40);
            sim.Inventory.Set(ResourceType.Iron, 40);
            sim.Inventory.Set(ResourceType.RawFood, 40);
            sim.Inventory.Set(ResourceType.Paddy, 40);
            sim.Inventory.Set(ResourceType.Rice, 40);
            sim.Inventory.Set(ResourceType.Meal, 40);

            work.DesiredWorkers = def.MaxWorkers;
            sim.Economy.RebalanceWorkersForBuilding(sim, work);
            Assert.Greater(work.AssignedWorkerIds.Count, 0, $"{workshopType} must have assigned workers.");
            PositionAssignedWorkersNearBuilding(sim, work);
            sim.Stats.Reset();

            var invBefore = new Dictionary<ResourceType, int>();
            for (int i = 0; i < expectedOutputs.Length; i++)
                invBefore[expectedOutputs[i]] = sim.Inventory.Get(expectedOutputs[i]);

            for (int step = 0; step < maxSteps; step++)
            {
                KeepDaytimeHealthy(sim, Season.Summer);
                sim.Tick(0.1f);

                bool allProduced = true;
                for (int i = 0; i < expectedOutputs.Length; i++)
                {
                    if (sim.Stats.GetCurrentProduced(expectedOutputs[i]) <= 0)
                    {
                        allProduced = false;
                        break;
                    }
                }
                if (allProduced)
                    break;
            }

            for (int i = 0; i < expectedOutputs.Length; i++)
            {
                ResourceType outType = expectedOutputs[i];
                Assert.Greater(
                    sim.Stats.GetCurrentProduced(outType),
                    0,
                    $"{workshopType} must record produced {outType} in sim.Stats.");
                Assert.Greater(
                    sim.Inventory.Get(outType),
                    invBefore[outType],
                    $"{workshopType} must increase {outType} in Inventory.");
                producedTracker.Add(outType);
            }

            if (def.RecipeInputs != null)
            {
                for (int i = 0; i < def.RecipeInputs.Length; i++)
                {
                    ResourceType inType = def.RecipeInputs[i].Type;
                    Assert.Greater(
                        sim.Stats.GetCurrentConsumed(inType),
                        0,
                        $"{workshopType} must record consumed input {inType} in sim.Stats.");
                }
            }
        }

        private static void PositionAssignedWorkersNearBuilding(WorldSimulation sim, BuildingInstance work)
        {
            for (int i = 0; i < work.AssignedWorkerIds.Count; i++)
            {
                var w = sim.GetVillagerById(work.AssignedWorkerIds[i]);
                if (w == null) continue;
                w.X = work.X;
                w.Z = work.Z;
                w.ClearPath();
                w.State = VillagerState.Idle;
                w.StateTimer = 0f;
            }
        }

        private static void KeepDaytimeHealthy(WorldSimulation sim, Season season)
        {
            sim.Time.CurrentSeason = season;
            sim.Time.CurrentWeather = WeatherType.Clear;
            if (sim.Time.TimeOfDay > 15.5f || sim.Time.TimeOfDay < 7.5f)
                sim.Time.TimeOfDay = 9.0f;

            for (int i = 0; i < sim.Villagers.Count; i++)
            {
                var v = sim.Villagers[i];
                if (v.Hunger < 85f) v.Hunger = 95f;
                if (v.Warmth < 85f) v.Warmth = 95f;
                if (v.Rest < 85f) v.Rest = 95f;
                if (v.Happiness < 80f) v.Happiness = 85f;
            }
        }

        private static void SetAllHappiness(WorldSimulation sim, float value)
        {
            for (int i = 0; i < sim.Villagers.Count; i++)
                sim.Villagers[i].Happiness = value;
        }

        private static float MeasureThreatStepDistance(WorldSimulation sim, Vec2f startPos, float dt)
        {
            sim.Threats.Clear();
            var wolf = new ThreatEntity
            {
                Id = sim.AllocateId(),
                Type = ThreatType.ForestWolf,
                X = startPos.X,
                Z = startPos.Z,
                Health = 42f,
                MaxHealth = 42f,
                SpawnEdge = new Vec2f(15f, 15f)
            };
            sim.Threats.Add(wolf);
            sim.Defense.Tick(sim, dt);
            float moved = startPos.DistanceTo(wolf.Position);
            sim.Threats.Clear();
            return moved;
        }

        private static int ExpectedRefund(BuildingType type, ResourceType res)
        {
            var costs = BuildingCatalog.Get(type).BuildCosts;
            for (int i = 0; i < costs.Length; i++)
            {
                if (costs[i].Type == res)
                    return Math.Max(1, costs[i].Amount * 2 / 5);
            }
            return 0;
        }

        private static int CountBridgeCells(WorldGrid grid)
        {
            int count = 0;
            for (int gz = 0; gz < WorldGrid.GridSize; gz++)
                for (int gx = 0; gx < WorldGrid.GridSize; gx++)
                    if (grid.Bridges[gx, gz]) count++;
            return count;
        }

        private static BuildingInstance PlaceBuildingNearCenter(WorldSimulation sim, BuildingType type, bool instant)
        {
            float cx = WorldGrid.WorldSize * 0.5f;
            float cz = WorldGrid.WorldSize * 0.5f;
            return PlaceBuildingNearAnchor(sim, type, cx, cz, instant);
        }

        private static BuildingInstance PlaceBuildingNearAnchor(WorldSimulation sim, BuildingType type, float ax, float az, bool instant)
        {
            for (float radius = 6f; radius <= 84f; radius += 3f)
            {
                int samples = Math.Max(12, (int)(radius * 1.5f));
                for (int i = 0; i < samples; i++)
                {
                    float angle = (float)(i * (Math.PI * 2.0 / samples));
                    float wx = ax + (float)Math.Cos(angle) * radius;
                    float wz = az + (float)Math.Sin(angle) * radius;

                    if (sim.Economy.CanPlaceBuilding(sim, type, wx, wz, out _))
                        return sim.Economy.PlaceBuilding(sim, type, wx, wz, 0f, instant: instant);
                }
            }
            return null;
        }

        private static bool TryFindDryFarInlandSpot(WorldSimulation sim, float extraClearance, out Vec2f spot)
        {
            float cx = WorldGrid.WorldSize * 0.5f;
            float cz = WorldGrid.WorldSize * 0.5f;

            for (float radius = 10f; radius <= 40f; radius += 2f)
            {
                int samples = 24;
                for (int i = 0; i < samples; i++)
                {
                    float angle = (float)(i * (Math.PI * 2.0 / samples));
                    float wx = cx + (float)Math.Cos(angle) * radius;
                    float wz = cz + (float)Math.Sin(angle) * radius;

                    if (sim.Grid.IsWaterAtWorld(wx, wz)) continue;
                    if (sim.Grid.IsNearWater(wx, wz, extraClearance + 5f)) continue;
                    if (sim.Grid.SampleSlope(wx, wz) > 0.35f) continue;

                    bool overlaps = false;
                    for (int b = 0; b < sim.Buildings.Count; b++)
                    {
                        var other = sim.Buildings[b];
                        float minDist = extraClearance + other.Definition.FootprintRadius + 1.5f;
                        if (other.Position.DistanceTo(new Vec2f(wx, wz)) < minDist)
                        {
                            overlaps = true;
                            break;
                        }
                    }
                    if (!overlaps)
                    {
                        spot = new Vec2f(wx, wz);
                        return true;
                    }
                }
            }

            spot = default;
            return false;
        }

        private static bool TryFindValidWaterEdgeSpot(WorldSimulation sim, BuildingType type, out Vec2f spot)
        {
            for (int gz = 18; gz < WorldGrid.GridSize - 18; gz++)
            {
                for (int gx = 18; gx < WorldGrid.GridSize - 18; gx++)
                {
                    if (sim.Grid.IsWater(gx, gz)) continue;
                    Vec2f pos = sim.Grid.GridToWorld(gx, gz);
                    if (sim.Economy.CanPlaceBuilding(sim, type, pos.X, pos.Z, out _))
                    {
                        spot = pos;
                        return true;
                    }
                }
            }
            spot = default;
            return false;
        }

        private static bool TryFindRiverShoreBridgeSpot(WorldSimulation sim, out Vec2f spot)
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
                    {
                        spot = pos;
                        return true;
                    }
                }
            }

            spot = default;
            return false;
        }

        private static bool TryFindDeepWaterSpot(WorldSimulation sim, out Vec2f spot)
        {
            for (int gz = 18; gz < WorldGrid.GridSize - 18; gz++)
            {
                for (int gx = 18; gx < WorldGrid.GridSize - 18; gx++)
                {
                    if (sim.Grid.IsWater(gx, gz))
                    {
                        spot = sim.Grid.GridToWorld(gx, gz);
                        return true;
                    }
                }
            }
            spot = default;
            return false;
        }
    }
}
