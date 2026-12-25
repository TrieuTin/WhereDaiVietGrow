using System;
using System.Collections.Generic;
using System.Diagnostics;
using NUnit.Framework;
using UnityEngine;
using WhereKingdomsGrow.Core.Model;
using WhereKingdomsGrow.Core.Systems;
using WhereKingdomsGrow.Runtime.Visuals;

namespace WhereKingdomsGrow.Tests
{
    public class StressTests
    {
        [Test]
        public void StressTest_200Villagers_ThreeFullYears_FastTicksAndStableState()
        {
            var sim = new WorldSimulation();
            sim.InitializeNewVillage(2026, peacefulMode: true);
            sim.CurrentTier = VillageTier.ProsperousTown;

            // Build a rich ProsperousTown settlement covering housing, food chains, storage, social hub, and buffaloes
            Assert.IsNotNull(PlaceBuildingNearCenter(sim, BuildingType.CommunalHouse, instant: true), "Failed to place CommunalHouse.");
            Assert.IsNotNull(PlaceBuildingNearCenter(sim, BuildingType.Storehouse, instant: true), "Failed to place first Storehouse.");
            Assert.IsNotNull(PlaceBuildingNearCenter(sim, BuildingType.Storehouse, instant: true), "Failed to place second Storehouse.");
            Assert.IsNotNull(PlaceBuildingNearCenter(sim, BuildingType.BuffaloBarn, instant: true), "Failed to place BuffaloBarn.");
            Assert.IsNotNull(PlaceBuildingNearCenter(sim, BuildingType.RicePaddy, instant: true), "Failed to place first RicePaddy.");
            Assert.IsNotNull(PlaceBuildingNearCenter(sim, BuildingType.RicePaddy, instant: true), "Failed to place second RicePaddy.");
            Assert.IsNotNull(PlaceBuildingNearCenter(sim, BuildingType.RiceMill, instant: true), "Failed to place RiceMill.");
            Assert.IsNotNull(PlaceBuildingNearCenter(sim, BuildingType.VillageKitchen, instant: true), "Failed to place VillageKitchen.");
            Assert.IsNotNull(PlaceBuildingNearCenter(sim, BuildingType.WoodcutterCamp, instant: true), "Failed to place first WoodcutterCamp.");
            Assert.IsNotNull(PlaceBuildingNearCenter(sim, BuildingType.WoodcutterCamp, instant: true), "Failed to place second WoodcutterCamp.");
            Assert.IsNotNull(PlaceBuildingNearCenter(sim, BuildingType.ForagerHut, instant: true), "Failed to place first ForagerHut.");
            Assert.IsNotNull(PlaceBuildingNearCenter(sim, BuildingType.ForagerHut, instant: true), "Failed to place second ForagerHut.");
            Assert.IsNotNull(PlaceBuildingNearCenter(sim, BuildingType.FirewoodYard, instant: true), "Failed to place first FirewoodYard.");
            Assert.IsNotNull(PlaceBuildingNearCenter(sim, BuildingType.FirewoodYard, instant: true), "Failed to place second FirewoodYard.");
            Assert.IsNotNull(PlaceBuildingNearCenter(sim, BuildingType.VillageWell, instant: true), "Failed to place VillageWell.");

            for (int i = 0; i < 4; i++)
                Assert.IsNotNull(PlaceBuildingNearCenter(sim, BuildingType.TileHouse, instant: true), $"Failed to place TileHouse #{i + 1}.");
            for (int i = 0; i < 4; i++)
                Assert.IsNotNull(PlaceBuildingNearCenter(sim, BuildingType.ThatchHut, instant: true), $"Failed to place ThatchHut #{i + 1}.");

            sim.Inventory.Set(ResourceType.Log, 120);
            sim.Inventory.Set(ResourceType.Bamboo, 100);
            sim.Inventory.Set(ResourceType.Firewood, 120);
            sim.Inventory.Set(ResourceType.RawFood, 160);
            sim.Inventory.Set(ResourceType.Rice, 120);
            sim.Inventory.Set(ResourceType.Meal, 160);

            while (sim.Villagers.Count < 200)
                sim.SpawnNewVillager(false);

            Assert.AreEqual(200, sim.Villagers.Count, "Stress test must populate 200 villagers.");
            Assert.GreaterOrEqual(sim.Buffaloes.Count, 2, "BuffaloBarn should provide at least 2 buffaloes.");

            sim.Economy.AssignHomelessVillagers(sim);
            sim.Economy.AutoBalanceAllWorkers(sim);
            sim.Time.TimeOfDay = 9.0f;
            sim.Time.SpeedMultiplier = 1f;

            // Warm up 5 ticks so JIT compilation does not skew single-tick timing
            for (int w = 0; w < 5; w++)
                sim.Tick(0.05f);

            // 1. Measure 40 representative daytime ticks (0.05f each) and enforce < 4.0ms average wall-clock time
            const int measuredTicks = 40;
            var sw = Stopwatch.StartNew();
            for (int i = 0; i < measuredTicks; i++)
                sim.Tick(0.05f);
            sw.Stop();

            double avgTickMs = sw.Elapsed.TotalMilliseconds / measuredTicks;
            TestContext.Out.WriteLine($"[QA_METRIC] 200-Villager AvgTickMs={avgTickMs:F3}ms (total {sw.Elapsed.TotalMilliseconds:F2}ms / {measuredTicks} ticks)");
            Assert.Less(
                avgTickMs,
                4.0,
                $"Average single-tick time for 200 villagers was {avgTickMs:F3}ms (must be < 4.0ms).");

            // 2. Extended 3-year soak (12 seasons = 36 game days) advancing via sim.Tick(0.25f)
            const float stepDt = 0.25f;
            int maxSteps = (int)Math.Ceiling((36f * TimeAndSeasonSystem.RealSecondsPerGameDay) / stepDt) + 128;

            var visitedSeasons = new HashSet<Season> { sim.Time.CurrentSeason };
            Season prevSeason = sim.Time.CurrentSeason;
            int seasonTransitions = 0;
            int totalProducedAcrossSeasons = 0;
            int totalConsumedAcrossSeasons = 0;
            int seasonsWithProduction = 0;
            int seasonsWithConsumption = 0;

            for (int step = 0; step < maxSteps && sim.Time.Year < 4; step++)
            {
                sim.Tick(stepDt);

                if (sim.Time.CurrentSeason != prevSeason)
                {
                    prevSeason = sim.Time.CurrentSeason;
                    visitedSeasons.Add(prevSeason);
                    seasonTransitions++;

                    int lastProd = SumLastSeasonProduced(sim.Stats);
                    int lastCons = SumLastSeasonConsumed(sim.Stats);
                    totalProducedAcrossSeasons += lastProd;
                    totalConsumedAcrossSeasons += lastCons;
                    if (lastProd > 0) seasonsWithProduction++;
                    if (lastCons > 0) seasonsWithConsumption++;
                }

                if ((step & 255) == 0)
                    AssertVillagersAndBuffaloesValidAndInBounds(sim, $"step {step} (Y{sim.Time.Year} {sim.Time.CurrentSeason})");
            }

            Assert.GreaterOrEqual(sim.Time.Year, 4, "3-year stress soak must reach Year >= 4.");
            Assert.GreaterOrEqual(seasonTransitions, 12, "3-year stress soak must traverse at least 12 season transitions.");
            Assert.AreEqual(4, visitedSeasons.Count, "All 4 seasons must be traversed across the 3-year soak.");
            AssertVillagersAndBuffaloesValidAndInBounds(sim, "end of 3-year stress soak");

            Assert.Greater(totalProducedAcrossSeasons, 0, "sim.Stats must record positive production across 3 simulated years.");
            Assert.Greater(totalConsumedAcrossSeasons, 0, "sim.Stats must record positive consumption across 3 simulated years.");
            Assert.GreaterOrEqual(seasonsWithProduction, 4, "Expected positive production across multiple seasons.");
            Assert.GreaterOrEqual(seasonsWithConsumption, 4, "Expected positive consumption across multiple seasons.");
        }

        [Test]
        public void BuffaloBarn_AssistsRicePaddyYieldAndHaulsTripleMaterials()
        {
            var sim = new WorldSimulation();
            sim.InitializeNewVillage(2026, peacefulMode: true);
            sim.CurrentTier = VillageTier.AncientVillage;
            sim.Time.CurrentSeason = Season.Summer;
            sim.Time.TimeOfDay = 8.0f;
            sim.Time.CurrentWeather = WeatherType.Clear;
            sim.Time.SpeedMultiplier = 1f;

            sim.Inventory.Set(ResourceType.Log, 60);
            sim.Inventory.Set(ResourceType.Bamboo, 60);
            sim.Inventory.Set(ResourceType.RawFood, 60);
            sim.Inventory.Set(ResourceType.Meal, 40);

            var barn = PlaceBuildingNearCenter(sim, BuildingType.BuffaloBarn, instant: true);
            Assert.IsNotNull(barn, "Failed to place BuffaloBarn at AncientVillage tier.");
            Assert.GreaterOrEqual(sim.Buffaloes.Count, 2, "Constructed BuffaloBarn should spawn at least 2 water buffaloes.");

            var paddy = PlaceBuildingNearAnchor(sim, BuildingType.RicePaddy, barn.X, barn.Z, instant: true);
            Assert.IsNotNull(paddy, "Failed to place RicePaddy near BuffaloBarn.");
            paddy.IsCropPlanted = true;
            paddy.CropGrowth = 0.1f;
            paddy.LocalSoilFertility = 0.75f;

            var woodcutter = PlaceBuildingNearCenter(sim, BuildingType.WoodcutterCamp, instant: true);
            Assert.IsNotNull(woodcutter, "Failed to place WoodcutterCamp.");

            // Assign all 6 starter villagers to workplaces so buffaloes perform the construction hauling exclusively
            sim.Economy.AutoAssignWorkers = false;
            barn.DesiredWorkers = 2;
            sim.Economy.RebalanceWorkersForBuilding(sim, barn);
            paddy.DesiredWorkers = 3;
            sim.Economy.RebalanceWorkersForBuilding(sim, paddy);
            woodcutter.DesiredWorkers = 1;
            sim.Economy.RebalanceWorkersForBuilding(sim, woodcutter);

            var hut = PlaceBuildingNearAnchor(sim, BuildingType.ThatchHut, barn.X, barn.Z, instant: false);
            Assert.IsNotNull(hut, "Failed to place unconstructed ThatchHut near BuffaloBarn.");
            Assert.IsFalse(hut.IsConstructed);

            var prevDelivered = new int[hut.Materials.Count];
            bool sawHeavyCarry = false;
            bool sawHeavySingleTripDelivery = false;
            bool sawFarmAssist = false;

            for (int step = 0; step < 600; step++)
            {
                sim.Time.CurrentSeason = Season.Summer;
                sim.Time.CurrentWeather = WeatherType.Clear;
                if (sim.Time.TimeOfDay > 15.5f || sim.Time.TimeOfDay < 7.5f)
                    sim.Time.TimeOfDay = 9.0f;

                sim.Tick(0.1f);

                for (int b = 0; b < sim.Buffaloes.Count; b++)
                {
                    if (sim.Buffaloes[b].IsCarrying && sim.Buffaloes[b].CarriedAmount > 3)
                        sawHeavyCarry = true;
                }

                for (int m = 0; m < hut.Materials.Count; m++)
                {
                    int cur = hut.Materials[m].Delivered;
                    int delta = cur - prevDelivered[m];
                    if (delta > 3)
                        sawHeavySingleTripDelivery = true;
                    prevDelivered[m] = cur;
                }

                if (sim.IsFarmAssistedByBuffalo(paddy.Id))
                    sawFarmAssist = true;

                if (sawHeavyCarry && sawHeavySingleTripDelivery && sawFarmAssist && hut.AllMaterialsDelivered)
                    break;
            }

            Assert.IsTrue(sawHeavyCarry, "Water buffalo should pick up > 3 construction materials (up to 9) in a single haul.");
            Assert.IsTrue(sawHeavySingleTripDelivery, "Water buffalo heavy hauling should deliver > 3 materials in a single trip to the construction site.");
            Assert.IsTrue(sawFarmAssist, "sim.IsFarmAssistedByBuffalo(paddy.Id) must become true for a nearby RicePaddy.");

            // Controlled comparison: verify buffalo-assisted RicePaddy grows faster than an unassisted RicePaddy
            var simControl = new WorldSimulation();
            simControl.InitializeNewVillage(2026, peacefulMode: true);
            simControl.CurrentTier = VillageTier.AncientVillage;
            simControl.Time.CurrentSeason = Season.Summer;
            simControl.Time.CurrentWeather = WeatherType.Clear;

            var unassistedPaddy = PlaceBuildingNearCenter(simControl, BuildingType.RicePaddy, instant: true);
            Assert.IsNotNull(unassistedPaddy);
            const float startGrowth = 0.1f;
            unassistedPaddy.IsCropPlanted = true;
            unassistedPaddy.CropGrowth = startGrowth;
            unassistedPaddy.LocalSoilFertility = 0.75f;
            Assert.IsFalse(simControl.IsFarmAssistedByBuffalo(unassistedPaddy.Id));

            paddy.IsCropPlanted = true;
            paddy.CropGrowth = startGrowth;
            paddy.LocalSoilFertility = 0.75f;
            sim.Time.CurrentSeason = Season.Summer;
            sim.Time.CurrentWeather = WeatherType.Clear;
            Assert.IsTrue(sim.IsFarmAssistedByBuffalo(paddy.Id));

            for (int i = 0; i < 80; i++)
            {
                sim.Economy.Tick(sim, 0.25f);
                simControl.Economy.Tick(simControl, 0.25f);
            }

            float assistedDelta = paddy.CropGrowth - startGrowth;
            float unassistedDelta = unassistedPaddy.CropGrowth - startGrowth;
            Assert.Greater(unassistedDelta, 0.05f, "Unassisted RicePaddy should still grow in Summer.");
            Assert.Greater(
                assistedDelta,
                unassistedDelta * 1.15f,
                $"Buffalo-assisted RicePaddy growth delta ({assistedDelta:F4}) should outpace unassisted delta ({unassistedDelta:F4}) by ~20%.");
        }

        [Test]
        public void RiverTradeDock_MerchantBoatDocksAndExecutesActiveTrades()
        {
            var sim = new WorldSimulation();
            sim.InitializeNewVillage(2026, peacefulMode: true);
            sim.CurrentTier = VillageTier.AncientVillage;

            var dock = PlaceWaterEdgeBuilding(sim, BuildingType.RiverTradeDock, instant: true);
            Assert.IsNotNull(dock, "RiverTradeDock should place cleanly on a water-edge cell at AncientVillage tier.");

            sim.Trade.ForceDockMerchantBoat(sim);
            Assert.IsTrue(sim.Trade.IsMerchantBoatDocked, "Merchant boat should be docked after ForceDockMerchantBoat.");
            Assert.GreaterOrEqual(sim.Trade.CurrentOffers.Count, 3, "Docked merchant boat must provide at least 3 active trade offers.");

            var offer = sim.Trade.CurrentOffers[0];
            Assert.IsNotNull(offer);
            Assert.Greater(offer.GiveAmount, 0);
            Assert.Greater(offer.ReceiveAmount, 0);
            Assert.Greater(offer.RemainingTrades, 0);

            sim.Inventory.Set(offer.GiveType, offer.GiveAmount + 15);
            int giveBefore = sim.Inventory.Get(offer.GiveType);
            int receiveBefore = sim.Inventory.Get(offer.ReceiveType);
            int remainingBefore = offer.RemainingTrades;

            bool traded = sim.Trade.TryExecuteOffer(sim, 0);
            Assert.IsTrue(traded, "TryExecuteOffer(sim, 0) should succeed when village inventory has enough GiveAmount.");
            Assert.AreEqual(giveBefore - offer.GiveAmount, sim.Inventory.Get(offer.GiveType), "GiveType inventory must decrease by GiveAmount.");
            Assert.AreEqual(receiveBefore + offer.ReceiveAmount, sim.Inventory.Get(offer.ReceiveType), "ReceiveType inventory must increase by ReceiveAmount.");
            Assert.AreEqual(remainingBefore - 1, offer.RemainingTrades, "Offer RemainingTrades must decrement by 1.");
        }

        [Test]
        public void RainMudSlowsOffRoadButBrickRoadAndBridgeAreImmune()
        {
            var sim = new WorldSimulation();
            sim.InitializeNewVillage(2026, peacefulMode: true);
            sim.CurrentTier = VillageTier.SmallHamlet;

            // 1. Dry untouched grass cell: mudFactor == 1f slows movement by ~15%
            Assert.IsTrue(TryFindDryGrassCell(sim, out int grassGx, out int grassGz), "Could not find a dry grass cell.");
            Vec2f grassPos = sim.Grid.GridToWorld(grassGx, grassGz);
            float dryGrassSpeed = sim.Grid.GetMovementSpeedMultiplier(grassPos.X, grassPos.Z, mudFactor: 0f);
            float mudGrassSpeed = sim.Grid.GetMovementSpeedMultiplier(grassPos.X, grassPos.Z, mudFactor: 1f);
            Assert.Less(mudGrassSpeed, dryGrassSpeed, "Mud should slow movement on unpaved grass.");
            Assert.AreEqual(0.85f, mudGrassSpeed / dryGrassSpeed, 0.01f, "Full rain mud (mudFactor=1) should slow off-road travel by ~15%.");

            // 2. BrickStone road cell: immune to mud (constant 1.35f)
            Assert.IsTrue(TryFindDryGrassCell(sim, out int roadGx, out int roadGz, excludeGx: grassGx, excludeGz: grassGz), "Could not find a dry cell for BrickStone road.");
            Vec2f roadPos = sim.Grid.GridToWorld(roadGx, roadGz);
            sim.Inventory.Set(ResourceType.Stone, 10);
            Assert.IsTrue(sim.Economy.TryPaintRoad(sim, roadPos.X, roadPos.Z), "Failed to paint BrickStone road.");
            Assert.AreEqual(RoadType.BrickStone, sim.Grid.Roads[roadGx, roadGz]);
            Assert.AreEqual(1.35f, sim.Grid.GetMovementSpeedMultiplier(roadPos.X, roadPos.Z, mudFactor: 0f), 0.001f);
            Assert.AreEqual(1.35f, sim.Grid.GetMovementSpeedMultiplier(roadPos.X, roadPos.Z, mudFactor: 1f), 0.001f, "BrickStone road must be immune to rain mud.");

            // 3. WoodenBridge cell: immune to mud (constant 1.25f)
            Assert.IsTrue(TryFindRiverShoreCell(sim, out int riverGx, out int riverGz), "Could not find a river shore cell for WoodenBridge.");
            Vec2f bridgeAnchor = sim.Grid.GridToWorld(riverGx, riverGz);
            var bridge = sim.Economy.PlaceBuilding(sim, BuildingType.WoodenBridge, bridgeAnchor.X, bridgeAnchor.Z, 0f, instant: true);
            Assert.IsNotNull(bridge, "Failed to place WoodenBridge.");

            Assert.IsTrue(TryFindBridgeCell(sim.Grid, out int bridgeGx, out int bridgeGz), "Expected at least one grid cell marked in WorldGrid.Bridges.");
            Vec2f bridgePos = sim.Grid.GridToWorld(bridgeGx, bridgeGz);
            Assert.AreEqual(1.25f, sim.Grid.GetMovementSpeedMultiplier(bridgePos.X, bridgePos.Z, mudFactor: 0f), 0.001f);
            Assert.AreEqual(1.25f, sim.Grid.GetMovementSpeedMultiplier(bridgePos.X, bridgePos.Z, mudFactor: 1f), 0.001f, "WoodenBridge must be immune to rain mud.");

            // 4. Evening River Lanterns active only during festival evenings, off at midday
            sim.FestivalHappinessBoost = 60f;
            sim.Time.TimeOfDay = 19.5f;
            Assert.IsTrue(sim.AreRiverLanternsActive, "AreRiverLanternsActive must be true at 19:30 when FestivalHappinessBoost > 0.");

            sim.Time.TimeOfDay = 12.0f;
            Assert.IsFalse(sim.AreRiverLanternsActive, "AreRiverLanternsActive must be false at midday (12:00).");

            sim.FestivalHappinessBoost = 0f;
            sim.Time.TimeOfDay = 19.5f;
            Assert.IsFalse(sim.AreRiverLanternsActive, "AreRiverLanternsActive must be false when no festival is active.");
        }

        [Test]
        public void SaveAndLoadV2_PreservesBuffaloesTradeMudStatsAndBackwardCompat()
        {
            var sim1 = new WorldSimulation();
            sim1.InitializeNewVillage(2026, peacefulMode: true);
            sim1.CurrentTier = VillageTier.AncientVillage;

            var barn = PlaceBuildingNearCenter(sim1, BuildingType.BuffaloBarn, instant: true);
            var dock = PlaceWaterEdgeBuilding(sim1, BuildingType.RiverTradeDock, instant: true);
            Assert.IsNotNull(barn);
            Assert.IsNotNull(dock);
            Assert.GreaterOrEqual(sim1.Buffaloes.Count, 2);

            sim1.MudFactor = 0.75f;
            sim1.Trade.ForceDockMerchantBoat(sim1);
            Assert.IsTrue(sim1.Trade.IsMerchantBoatDocked);
            Assert.GreaterOrEqual(sim1.Trade.CurrentOffers.Count, 3);

            sim1.Stats.RecordProduced(ResourceType.Log, 27);
            sim1.Stats.RecordProduced(ResourceType.Rice, 19);
            sim1.Stats.RecordConsumed(ResourceType.Meal, 13);

            int expectedLogProduced = sim1.Stats.GetCurrentProduced(ResourceType.Log);
            int expectedRiceProduced = sim1.Stats.GetCurrentProduced(ResourceType.Rice);
            int expectedMealConsumed = sim1.Stats.GetCurrentConsumed(ResourceType.Meal);

            SimulationSaveData exported = sim1.ExportSaveData();
            Assert.AreEqual(2, exported.SaveVersion, "ExportSaveData must stamp SaveVersion == 2.");

            string json = JsonUtility.ToJson(exported);
            SimulationSaveData restoredDto = JsonUtility.FromJson<SimulationSaveData>(json);
            Assert.IsNotNull(restoredDto);

            var sim2 = new WorldSimulation();
            sim2.LoadSaveData(restoredDto);

            Assert.AreEqual(sim1.Buffaloes.Count, sim2.Buffaloes.Count, "Buffalo count must survive Save/Load v2 roundtrip.");
            Assert.AreEqual(0.75f, sim2.MudFactor, 0.001f, "MudFactor must survive Save/Load v2 roundtrip.");
            Assert.AreEqual(sim1.Trade.IsMerchantBoatDocked, sim2.Trade.IsMerchantBoatDocked, "Merchant boat docked state must survive Save/Load v2 roundtrip.");
            Assert.AreEqual(sim1.Trade.CurrentOffers.Count, sim2.Trade.CurrentOffers.Count, "Trade CurrentOffers count must survive Save/Load v2 roundtrip.");
            Assert.AreEqual(expectedLogProduced, sim2.Stats.GetCurrentProduced(ResourceType.Log), "Stats produced (Log) must match after Load.");
            Assert.AreEqual(expectedRiceProduced, sim2.Stats.GetCurrentProduced(ResourceType.Rice), "Stats produced (Rice) must match after Load.");
            Assert.AreEqual(expectedMealConsumed, sim2.Stats.GetCurrentConsumed(ResourceType.Meal), "Stats consumed (Meal) must match after Load.");

            // Legacy v1 JSON backward compatibility (SaveVersion = 0, null Phase 2 lists/arrays)
            const string legacyV1Json =
                "{\"SaveVersion\":0,\"Seed\":2026,\"VillageName\":\"Làng Cổ V1\",\"NextEntityId\":20,\"CurrentTier\":1," +
                "\"PeacefulMode\":true,\"AutoAssignWorkers\":true,\"TimeOfDay\":10.5,\"DayOfSeason\":2," +
                "\"CurrentSeason\":1,\"Year\":2,\"CurrentWeather\":0,\"FestivalHappinessBoost\":0.0," +
                "\"ResourceAmounts\":[20,5,15,20,10,0,25,0,0,10,0,0,2]," +
                "\"Buildings\":[],\"Villagers\":[],\"Threats\":[]}";

            SimulationSaveData legacyDto = JsonUtility.FromJson<SimulationSaveData>(legacyV1Json);
            Assert.IsNotNull(legacyDto);
            Assert.AreEqual(0, legacyDto.SaveVersion);
            legacyDto.Buffaloes = null;
            legacyDto.CurrentTradeOffers = null;
            legacyDto.StatsCurrentProduced = null;
            legacyDto.StatsCurrentConsumed = null;
            legacyDto.StatsLastProduced = null;
            legacyDto.StatsLastConsumed = null;

            var legacySim = new WorldSimulation();
            Assert.DoesNotThrow(() => legacySim.LoadSaveData(legacyDto), "Loading a legacy v1 save DTO must succeed without exceptions.");
            Assert.AreEqual("Làng Cổ V1", legacySim.VillageName);
            Assert.AreEqual(2, legacySim.Time.Year);
            Assert.AreEqual(0, legacySim.Buffaloes.Count);
            Assert.IsFalse(legacySim.Trade.IsMerchantBoatDocked);
            Assert.AreEqual(0, legacySim.Trade.CurrentOffers.Count);
            Assert.DoesNotThrow(() => legacySim.Tick(0.05f), "Ticking a loaded legacy v1 village must succeed cleanly.");
        }

        [Test]
        public void Phase2Visuals_GreyboxAndLowPolyBuildBuffaloBarnRiverTradeDockBuffaloBoatAndLantern()
        {
            var root = new GameObject("TempPhase2VisualVerifyRoot");
            try
            {
                IVillageModelFactory[] factories =
                {
                    new GreyboxModelFactory(),
                    new VietnameseModelFactory(null)
                };
                BuildingType[] phase2Buildings =
                {
                    BuildingType.BuffaloBarn,
                    BuildingType.RiverTradeDock
                };

                for (int f = 0; f < factories.Length; f++)
                {
                    var factory = factories[f];
                    string factoryName = factory.GetType().Name;

                    for (int t = 0; t < phase2Buildings.Length; t++)
                    {
                        BuildingType bt = phase2Buildings[t];
                        var b = new BuildingInstance
                        {
                            Id = 1200 + f * 10 + t,
                            Type = bt,
                            IsConstructed = false,
                            BuildWorkDone = 0f,
                            BuildWorkRequired = 10f
                        };

                        var handle = factory.CreateBuildingVisual(b, root.transform);
                        Assert.IsNotNull(handle, $"{factoryName} returned null handle for {bt}.");
                        Assert.AreEqual(0, handle.CurrentStage);

                        b.BuildWorkDone = 5f;
                        factory.RebuildBuildingStage(handle, b);
                        Assert.AreEqual(1, handle.CurrentStage);

                        b.IsConstructed = true;
                        b.BuildWorkDone = 10f;
                        factory.RebuildBuildingStage(handle, b);
                        Assert.AreEqual(2, handle.CurrentStage);

                        AssertHasValidMesh(handle.gameObject, $"{factoryName} building {bt}");

                        var ghost = factory.CreatePlacementGhost(bt);
                        AssertHasValidMesh(ghost, $"{factoryName} placement ghost {bt}");
                        UnityEngine.Object.DestroyImmediate(ghost);
                    }

                    var buffaloGo = factory.CreateBuffaloVisual(new BuffaloEntity { Id = 2000 + f, BarnBuildingId = 1 }, root.transform);
                    AssertHasValidMesh(buffaloGo, $"{factoryName}.CreateBuffaloVisual");

                    var boatGo = factory.CreateTradeBoatVisual(root.transform);
                    AssertHasValidMesh(boatGo, $"{factoryName}.CreateTradeBoatVisual");

                    var lanternGo = factory.CreateRiverLanternVisual(root.transform);
                    AssertHasValidMesh(lanternGo, $"{factoryName}.CreateRiverLanternVisual");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertHasValidMesh(GameObject go, string context)
        {
            Assert.IsNotNull(go, $"{context} returned null GameObject.");
            var mf = go.GetComponentInChildren<MeshFilter>();
            Assert.IsNotNull(mf, $"{context} is missing a MeshFilter.");
            Assert.IsNotNull(mf.sharedMesh, $"{context} has a null sharedMesh.");
            Assert.Greater(mf.sharedMesh.vertexCount, 0, $"{context} generated an empty mesh.");
        }

        private static int SumLastSeasonProduced(EconomyStatsTracker stats)
        {
            int sum = 0;
            var all = ResourceInventory.AllTypes;
            for (int i = 0; i < all.Length; i++)
                sum += stats.GetLastProduced(all[i]);
            return sum;
        }

        private static int SumLastSeasonConsumed(EconomyStatsTracker stats)
        {
            int sum = 0;
            var all = ResourceInventory.AllTypes;
            for (int i = 0; i < all.Length; i++)
                sum += stats.GetLastConsumed(all[i]);
            return sum;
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

        private static bool TryFindDryGrassCell(WorldSimulation sim, out int outGx, out int outGz, int excludeGx = -1, int excludeGz = -1)
        {
            for (int gz = 24; gz < WorldGrid.GridSize - 24; gz++)
            {
                for (int gx = 24; gx < WorldGrid.GridSize - 24; gx++)
                {
                    if (gx == excludeGx && gz == excludeGz) continue;
                    if (sim.Grid.IsWater(gx, gz)) continue;
                    if (sim.Grid.Blocked[gx, gz] || sim.Grid.Bridges[gx, gz]) continue;
                    if (sim.Grid.Roads[gx, gz] != RoadType.None) continue;
                    if (sim.Grid.DesireWear[gx, gz] > 0.001f) continue;

                    outGx = gx;
                    outGz = gz;
                    return true;
                }
            }
            outGx = -1;
            outGz = -1;
            return false;
        }

        private static bool TryFindRiverShoreCell(WorldSimulation sim, out int outGx, out int outGz)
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
                        outGx = gx;
                        outGz = gz;
                        return true;
                    }
                }
            }
            outGx = -1;
            outGz = -1;
            return false;
        }

        private static bool TryFindBridgeCell(WorldGrid grid, out int outGx, out int outGz)
        {
            for (int gz = 0; gz < WorldGrid.GridSize; gz++)
            {
                for (int gx = 0; gx < WorldGrid.GridSize; gx++)
                {
                    if (grid.Bridges[gx, gz] && grid.Roads[gx, gz] == RoadType.None)
                    {
                        outGx = gx;
                        outGz = gz;
                        return true;
                    }
                }
            }
            outGx = -1;
            outGz = -1;
            return false;
        }

        private static void AssertVillagersAndBuffaloesValidAndInBounds(WorldSimulation sim, string context)
        {
            for (int i = 0; i < sim.Villagers.Count; i++)
            {
                var v = sim.Villagers[i];
                Assert.IsFalse(float.IsNaN(v.X) || float.IsInfinity(v.X), $"Villager {v.Id} X non-finite at {context}.");
                Assert.IsFalse(float.IsNaN(v.Z) || float.IsInfinity(v.Z), $"Villager {v.Id} Z non-finite at {context}.");
                Assert.GreaterOrEqual(v.X, 0f, $"Villager {v.Id} X out of bounds ({v.X}) at {context}.");
                Assert.LessOrEqual(v.X, WorldGrid.WorldSize, $"Villager {v.Id} X out of bounds ({v.X}) at {context}.");
                Assert.GreaterOrEqual(v.Z, 0f, $"Villager {v.Id} Z out of bounds ({v.Z}) at {context}.");
                Assert.LessOrEqual(v.Z, WorldGrid.WorldSize, $"Villager {v.Id} Z out of bounds ({v.Z}) at {context}.");

                Assert.IsFalse(float.IsNaN(v.Hunger) || float.IsInfinity(v.Hunger), $"Villager {v.Id} Hunger non-finite at {context}.");
                Assert.IsFalse(float.IsNaN(v.Warmth) || float.IsInfinity(v.Warmth), $"Villager {v.Id} Warmth non-finite at {context}.");
                Assert.IsFalse(float.IsNaN(v.Rest) || float.IsInfinity(v.Rest), $"Villager {v.Id} Rest non-finite at {context}.");
                Assert.IsFalse(float.IsNaN(v.Happiness) || float.IsInfinity(v.Happiness), $"Villager {v.Id} Happiness non-finite at {context}.");
                Assert.IsFalse(float.IsNaN(v.Health) || float.IsInfinity(v.Health), $"Villager {v.Id} Health non-finite at {context}.");
            }

            for (int i = 0; i < sim.Buffaloes.Count; i++)
            {
                var b = sim.Buffaloes[i];
                Assert.IsFalse(float.IsNaN(b.X) || float.IsInfinity(b.X), $"Buffalo {b.Id} X non-finite at {context}.");
                Assert.IsFalse(float.IsNaN(b.Z) || float.IsInfinity(b.Z), $"Buffalo {b.Id} Z non-finite at {context}.");
                Assert.GreaterOrEqual(b.X, 0f, $"Buffalo {b.Id} X out of bounds ({b.X}) at {context}.");
                Assert.LessOrEqual(b.X, WorldGrid.WorldSize, $"Buffalo {b.Id} X out of bounds ({b.X}) at {context}.");
                Assert.GreaterOrEqual(b.Z, 0f, $"Buffalo {b.Id} Z out of bounds ({b.Z}) at {context}.");
                Assert.LessOrEqual(b.Z, WorldGrid.WorldSize, $"Buffalo {b.Id} Z out of bounds ({b.Z}) at {context}.");
            }
        }
    }
}
