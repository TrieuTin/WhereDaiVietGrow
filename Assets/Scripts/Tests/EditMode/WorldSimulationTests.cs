using System;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using WhereKingdomsGrow.Core.Model;
using WhereKingdomsGrow.Core.Systems;
using WhereKingdomsGrow.Runtime.Contracts;
using WhereKingdomsGrow.Runtime.Controllers;
using WhereKingdomsGrow.Runtime.Profiles;
using WhereKingdomsGrow.Runtime.Visuals;

namespace WhereKingdomsGrow.Tests
{
    public class WorldSimulationTests
    {
        [Test]
        public void NewVillage_InitializesCampfireSixVillagersAndDeterministicSeed()
        {
            var simA = new WorldSimulation();
            simA.InitializeNewVillage(2026, peacefulMode: false);

            var simB = new WorldSimulation();
            simB.InitializeNewVillage(2026, peacefulMode: false);

            Assert.AreEqual(simA.VillageName, simB.VillageName);
            Assert.AreEqual(6, simA.Villagers.Count);
            Assert.AreEqual(2, simA.Buildings.Count); // Campfire + starter ThatchHut
            Assert.AreEqual(VillageTier.PioneerCamp, simA.CurrentTier);
            Assert.Greater(simA.Grid.ResourceNodes.Count, 50);
            Assert.AreEqual(simA.Grid.SampleHeight(128f, 128f), simB.Grid.SampleHeight(128f, 128f), 0.0001f);
        }

        [Test]
        public void DesirePaths_FootstepsWearGrassAndIncreaseMovementSpeed()
        {
            var sim = new WorldSimulation();
            sim.InitializeNewVillage(4242, peacefulMode: true);

            float wx = 140f, wz = 140f;
            sim.Grid.WorldToGrid(wx, wz, out int gx, out int gz);
            float initialWear = sim.Grid.DesireWear[gx, gz];
            float initialSpeed = sim.Grid.GetMovementSpeedMultiplier(wx, wz);

            for (int i = 0; i < 20; i++)
                sim.Grid.AddFootstepWear(wx, wz, 0.04f);

            float worn = sim.Grid.DesireWear[gx, gz];
            float wornSpeed = sim.Grid.GetMovementSpeedMultiplier(wx, wz);
            Assert.Greater(worn, initialWear + 0.4f);
            Assert.Greater(wornSpeed, initialSpeed);

            // Stone/Brick upgrade yields even faster speed
            sim.Inventory.Set(ResourceType.Stone, 10);
            Assert.IsTrue(sim.Economy.TryPaintRoad(sim, wx, wz));
            Assert.Greater(sim.Grid.GetMovementSpeedMultiplier(wx, wz), wornSpeed);
        }

        [Test]
        public void ConstructionStages_LaborersHaulMaterialsAndCompleteBuilding()
        {
            var sim = new WorldSimulation();
            sim.InitializeNewVillage(1337, peacefulMode: true);
            sim.Inventory.Set(ResourceType.Log, 50);
            sim.Inventory.Set(ResourceType.Bamboo, 50);

            float cx = WorldGrid.WorldSize * 0.5f;
            float cz = WorldGrid.WorldSize * 0.5f;
            var hut = sim.Economy.PlaceBuilding(sim, BuildingType.ThatchHut, cx + 10f, cz + 2f, 45f, instant: false);
            Assert.IsNotNull(hut);
            Assert.IsFalse(hut.IsConstructed);
            Assert.AreEqual(0, hut.VisualStage);

            // Simulate daytime work so laborers haul logs & bamboo and hammer hut to completion
            for (int step = 0; step < 1200; step++)
                sim.Tick(0.1f);

            Assert.IsTrue(hut.IsConstructed, "Laborers should haul materials and complete the ThatchHut.");
            Assert.AreEqual(2, hut.VisualStage);
            Assert.GreaterOrEqual(sim.GetTotalHousingCapacity(), 8);
        }

        [Test]
        public void ThatchHut_UpgradesToTileHouse_AtAncientVillageTier()
        {
            var sim = new WorldSimulation();
            sim.InitializeNewVillage(999, peacefulMode: true);
            sim.CurrentTier = VillageTier.AncientVillage;
            sim.Inventory.Set(ResourceType.Plank, 30);
            sim.Inventory.Set(ResourceType.Stone, 30);

            var hut = sim.Buildings.Find(b => b.Type == BuildingType.ThatchHut);
            Assert.IsNotNull(hut);

            Assert.IsTrue(sim.Economy.StartUpgradeBuilding(sim, hut, out _));
            Assert.IsTrue(hut.IsUpgrading);

            for (int step = 0; step < 1200; step++)
                sim.Tick(0.1f);

            Assert.IsFalse(hut.IsUpgrading);
            Assert.AreEqual(BuildingType.TileHouse, hut.Type);
            Assert.AreEqual(6, hut.Definition.HousingCapacity);
        }

        [Test]
        public void RicePaddy_GrowsInSpringSummerAndRestsInWinter()
        {
            var sim = new WorldSimulation();
            sim.InitializeNewVillage(777, peacefulMode: true);
            sim.CurrentTier = VillageTier.SmallHamlet;

            float cx = WorldGrid.WorldSize * 0.5f;
            float cz = WorldGrid.WorldSize * 0.5f;
            var paddy = sim.Economy.PlaceBuilding(sim, BuildingType.RicePaddy, cx + 12f, cz - 10f, 0f, instant: true);
            Assert.IsNotNull(paddy);
            paddy.IsCropPlanted = true;
            paddy.CropGrowth = 0.1f;

            sim.Time.CurrentSeason = Season.Summer;
            for (int i = 0; i < 200; i++)
                sim.Economy.Tick(sim, 0.25f);
            Assert.Greater(paddy.CropGrowth, 0.25f);

            float preWinterFert = paddy.LocalSoilFertility = 0.5f;
            sim.Time.CurrentSeason = Season.Winter;
            for (int i = 0; i < 100; i++)
                sim.Economy.Tick(sim, 0.25f);
            Assert.IsFalse(paddy.IsCropPlanted);
            Assert.Greater(paddy.LocalSoilFertility, preWinterFert);
        }

        [Test]
        public void VillagerDailyRoutine_SocializesAtEveningAndSleepsAtNight()
        {
            var sim = new WorldSimulation();
            sim.InitializeNewVillage(555, peacefulMode: true);

            // Jump to cozy evening social time (18:00) and advance 8s -> ~19:04 (mid-evening lantern gathering)
            sim.Time.TimeOfDay = 18.0f;
            for (int i = 0; i < 80; i++)
                sim.Tick(0.1f);

            bool anySocializing = sim.Villagers.Exists(v => v.State == VillagerState.Socializing);
            Assert.IsTrue(anySocializing, "At least one villager should gather around the Campfire in the evening.");

            // Jump to night sleep time (22:15) and advance 10s -> ~23:35 (asleep at home/campfire)
            sim.Time.TimeOfDay = 22.25f;
            for (int i = 0; i < 100; i++)
                sim.Tick(0.1f);

            bool anySleeping = sim.Villagers.Exists(v => v.State == VillagerState.Sleeping);
            Assert.IsTrue(anySleeping, "Villagers should return home / campfire to sleep at night.");
        }

        [Test]
        public void VillageTierProgression_AdvancesFromPioneerCampToSmallHamlet()
        {
            var sim = new WorldSimulation();
            sim.InitializeNewVillage(3141, peacefulMode: true);
            Assert.AreEqual(VillageTier.PioneerCamp, sim.CurrentTier);

            float cx = WorldGrid.WorldSize * 0.5f;
            float cz = WorldGrid.WorldSize * 0.5f;
            sim.Economy.PlaceBuilding(sim, BuildingType.ThatchHut, cx + 12f, cz + 4f, 0f, instant: true);
            sim.Economy.PlaceBuilding(sim, BuildingType.VillageWell, cx + 4f, cz - 10f, 0f, instant: true);
            sim.SpawnNewVillager(false);
            sim.SpawnNewVillager(false);

            for (int i = 0; i < sim.Villagers.Count; i++)
                sim.Villagers[i].Happiness = 75f;

            sim.Progression.EvaluateVillageTier(sim);
            Assert.AreEqual(VillageTier.SmallHamlet, sim.CurrentTier);
        }

        [Test]
        public void OptionalLightDefense_PeacefulClearsThreats_WatchtowerFiresArrows()
        {
            var sim = new WorldSimulation();
            sim.InitializeNewVillage(888, peacefulMode: false);
            sim.CurrentTier = VillageTier.AncientVillage;

            float cx = WorldGrid.WorldSize * 0.5f;
            float cz = WorldGrid.WorldSize * 0.5f;
            var tower = sim.Economy.PlaceBuilding(sim, BuildingType.Watchtower, cx + 10f, cz + 10f, 0f, instant: true);
            Assert.IsNotNull(tower);

            // Spawn a forest wolf right near watchtower range
            var wolf = new ThreatEntity
            {
                Id = sim.AllocateId(),
                Type = ThreatType.ForestWolf,
                X = cx + 18f,
                Z = cz + 10f,
                Health = 40f,
                MaxHealth = 40f,
                SpawnEdge = new Vec2f(20f, 20f)
            };
            sim.Threats.Add(wolf);

            sim.Defense.Tick(sim, 0.2f);
            Assert.Less(wolf.Health, 40f, "Watchtower should automatically fire arrows at nearby wolves.");
            Assert.Greater(sim.ActiveArrows.Count, 0);

            // Toggling Peaceful mode immediately clears all threats
            sim.Defense.SetPeacefulMode(sim, true);
            Assert.AreEqual(0, sim.Threats.Count);
        }

        [Test]
        public void SaveAndLoad_JsonRoundtripPreservesVillageStateAndDesirePaths()
        {
            var sim1 = new WorldSimulation();
            sim1.InitializeNewVillage(2026, peacefulMode: false);
            sim1.Inventory.Set(ResourceType.Meal, 44);
            sim1.Grid.AddFootstepWear(134f, 134f, 0.72f);
            sim1.Economy.TryPaintRoad(sim1, 136f, 136f);

            var exported = sim1.ExportSaveData();
            string json = JsonUtility.ToJson(exported);
            var restoredDto = JsonUtility.FromJson<SimulationSaveData>(json);

            var sim2 = new WorldSimulation();
            sim2.LoadSaveData(restoredDto);

            Assert.AreEqual(sim1.VillageName, sim2.VillageName);
            Assert.AreEqual(44, sim2.Inventory.Get(ResourceType.Meal));
            Assert.AreEqual(sim1.Buildings.Count, sim2.Buildings.Count);
            Assert.AreEqual(sim1.Villagers.Count, sim2.Villagers.Count);

            sim2.Grid.WorldToGrid(134f, 134f, out int gx, out int gz);
            Assert.Greater(sim2.Grid.DesireWear[gx, gz], 0.5f);

            sim2.Grid.WorldToGrid(136f, 136f, out int rx, out int rz);
            Assert.AreEqual(RoadType.BrickStone, sim2.Grid.Roads[rx, rz]);
        }

        [Test]
        public void CustomUrpShadersAndAllProceduralVietnameseModels_CompileAndBuildCleanly()
        {
            string[] shaders =
            {
                "WhereKingdomsGrow/URP/StylizedVertexLit",
                "WhereKingdomsGrow/URP/TerrainDesirePath",
                "WhereKingdomsGrow/URP/StylizedWater"
            };

            foreach (string shaderName in shaders)
            {
                Shader s = Shader.Find(shaderName);
                Assert.IsNotNull(s, $"Missing shader: {shaderName}");
                Assert.IsFalse(ShaderUtil.ShaderHasError(s), $"Shader compile error in {shaderName}");
            }

            var root = new GameObject("TempVisualVerifyRoot");
            try
            {
                var factory = new VietnameseModelFactory(null);
                foreach (BuildingType bt in Enum.GetValues(typeof(BuildingType)))
                {
                    var b = new BuildingInstance
                    {
                        Id = (int)bt + 1,
                        Type = bt,
                        IsConstructed = true,
                        BuildWorkDone = 10f,
                        BuildWorkRequired = 10f
                    };
                    var handle = factory.CreateBuildingVisual(b, root.transform);
                    Assert.IsNotNull(handle);
                    var mf = handle.GetComponentInChildren<MeshFilter>();
                    Assert.IsNotNull(mf, $"Missing MeshFilter for {bt}");
                    Assert.Greater(mf.sharedMesh.vertexCount, 12, $"Empty mesh for {bt}");
                }

                var vHandle = factory.CreateVillagerVisual(new VillagerEntity { Id = 1, Name = "Nguyễn Văn An" }, root.transform);
                Assert.IsNotNull(vHandle);
                Assert.Greater(vHandle.GetComponentInChildren<MeshFilter>().sharedMesh.vertexCount, 24);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void GreyboxModelFactory_BuildsAllBuildingsStagesVillagersNodesAndThreats()
        {
            var root = new GameObject("TempGreyboxVerifyRoot");
            try
            {
                IVillageModelFactory greybox = new GreyboxModelFactory();

                foreach (BuildingType bt in Enum.GetValues(typeof(BuildingType)))
                {
                    // Test Stage 0 -> Stage 1 -> Stage 2 transitions cleanly
                    var b = new BuildingInstance
                    {
                        Id = (int)bt + 100,
                        Type = bt,
                        IsConstructed = false,
                        BuildWorkDone = 0f,
                        BuildWorkRequired = 10f
                    };
                    var handle = greybox.CreateBuildingVisual(b, root.transform);
                    Assert.IsNotNull(handle, $"Null greybox handle for {bt}");
                    Assert.AreEqual(0, handle.CurrentStage);

                    b.BuildWorkDone = 5f;
                    greybox.RebuildBuildingStage(handle, b);
                    Assert.AreEqual(1, handle.CurrentStage);

                    b.IsConstructed = true;
                    b.BuildWorkDone = 10f;
                    greybox.RebuildBuildingStage(handle, b);
                    Assert.AreEqual(2, handle.CurrentStage);

                    if (bt == BuildingType.RicePaddy)
                        Assert.IsNotNull(handle.CropLayer, "RicePaddy greybox must provide CropLayer for seasonal color/growth.");

                    var ghost = greybox.CreatePlacementGhost(bt);
                    Assert.IsNotNull(ghost);
                    UnityEngine.Object.DestroyImmediate(ghost);
                }

                var vHandle = greybox.CreateVillagerVisual(new VillagerEntity { Id = 1, Name = "Trần Thị Mai", IsFemale = true }, root.transform);
                Assert.IsNotNull(vHandle.BodyRoot);
                Assert.IsNotNull(vHandle.CarriedBundle);
                Assert.IsNotNull(vHandle.MilitiaSpear);
                Assert.IsNotNull(vHandle.EmotionBadge);

                foreach (WorldNodeType nt in Enum.GetValues(typeof(WorldNodeType)))
                {
                    var nodeGo = greybox.CreateResourceNodeVisual(new WorldResourceNode { Id = (int)nt + 1, Type = nt }, root.transform);
                    Assert.IsNotNull(nodeGo);
                }

                foreach (ThreatType tt in Enum.GetValues(typeof(ThreatType)))
                {
                    var tGo = greybox.CreateThreatVisual(new ThreatEntity { Id = (int)tt + 1, Type = tt }, root.transform);
                    Assert.IsNotNull(tGo);
                }

                Assert.IsNotNull(greybox.CreateArrowVisual(root.transform));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void VisualRegistryAndContracts_DefaultToPrimitiveGreyboxAndImplementInterfaces()
        {
            var registry = ScriptableObject.CreateInstance<VisualRegistrySO>();
            try
            {
                Assert.AreEqual(VisualRenderMode.PrimitiveGreybox, registry.DefaultRenderMode);
                Assert.IsTrue(typeof(IGameReadModel).IsAssignableFrom(typeof(GameBootstrap)));
                Assert.IsTrue(typeof(IGameCommandBus).IsAssignableFrom(typeof(GameBootstrap)));
                Assert.IsTrue(typeof(IVillageModelFactory).IsAssignableFrom(typeof(GreyboxModelFactory)));
                Assert.IsTrue(typeof(IVillageModelFactory).IsAssignableFrom(typeof(VietnameseModelFactory)));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(registry);
            }
        }
    }
}
