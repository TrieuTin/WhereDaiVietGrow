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
    public class SoakAndBalanceTests
    {
        [Test]
        public void FullYearFourSeasonSoakTest_StableEconomyNeedsAndNoNaN()
        {
            var sim = new WorldSimulation();
            sim.InitializeNewVillage(2026, peacefulMode: true);
            sim.CurrentTier = VillageTier.SmallHamlet;

            // Build a realistic starter settlement in healthy economic priority order:
            // Food -> Wood -> Firewood -> Rice chain -> Storage & Well -> 2 extra ThatchHuts
            Assert.IsNotNull(PlaceBuildingNearCenter(sim, BuildingType.ForagerHut, instant: true), "Failed to place ForagerHut.");
            Assert.IsNotNull(PlaceBuildingNearCenter(sim, BuildingType.WoodcutterCamp, instant: true), "Failed to place WoodcutterCamp.");
            Assert.IsNotNull(PlaceBuildingNearCenter(sim, BuildingType.FirewoodYard, instant: true), "Failed to place FirewoodYard.");
            Assert.IsNotNull(PlaceBuildingNearCenter(sim, BuildingType.RicePaddy, instant: true), "Failed to place RicePaddy.");
            Assert.IsNotNull(PlaceBuildingNearCenter(sim, BuildingType.RiceMill, instant: true), "Failed to place RiceMill.");
            Assert.IsNotNull(PlaceBuildingNearCenter(sim, BuildingType.Storehouse, instant: true), "Failed to place Storehouse.");
            Assert.IsNotNull(PlaceBuildingNearCenter(sim, BuildingType.VillageWell, instant: true), "Failed to place VillageWell.");
            Assert.IsNotNull(PlaceBuildingNearCenter(sim, BuildingType.ThatchHut, instant: true), "Failed to place first ThatchHut.");
            Assert.IsNotNull(PlaceBuildingNearCenter(sim, BuildingType.ThatchHut, instant: true), "Failed to place second ThatchHut.");

            sim.Economy.AssignHomelessVillagers(sim);
            sim.Economy.AutoBalanceAllWorkers(sim);
            sim.Time.SpeedMultiplier = 1f;

            float center = WorldGrid.WorldSize * 0.5f;
            int initialOutsideWearCells = CountWornCellsOutsideRadius(sim.Grid, center, center, 15f, 0.05f);

            const float stepDt = 0.25f;
            float fullYearSeconds = 12f * TimeAndSeasonSystem.RealSecondsPerGameDay;
            int totalSteps = (int)Math.Ceiling(fullYearSeconds / stepDt) + 8;

            var visitedSeasons = new HashSet<Season> { sim.Time.CurrentSeason };
            int maxOutsideWearCells = initialOutsideWearCells;

            for (int step = 0; step < totalSteps; step++)
            {
                sim.Tick(stepDt);
                visitedSeasons.Add(sim.Time.CurrentSeason);

                if ((step & 63) == 0 || step == totalSteps - 1)
                {
                    AssertVillagersValidAndInBounds(sim, $"step {step} (Y{sim.Time.Year} {sim.Time.CurrentSeason})");
                    int outsideWear = CountWornCellsOutsideRadius(sim.Grid, center, center, 15f, 0.05f);
                    if (outsideWear > maxOutsideWearCells)
                        maxOutsideWearCells = outsideWear;
                }
            }

            Assert.GreaterOrEqual(sim.Time.Year, 2, "Full year soak (12 game days) should advance into Year 2.");
            Assert.AreEqual(4, visitedSeasons.Count, "All 4 seasons must be visited during a full year soak.");
            Assert.IsTrue(visitedSeasons.Contains(Season.Spring));
            Assert.IsTrue(visitedSeasons.Contains(Season.Summer));
            Assert.IsTrue(visitedSeasons.Contains(Season.Autumn));
            Assert.IsTrue(visitedSeasons.Contains(Season.Winter));

            AssertVillagersValidAndInBounds(sim, "end of full-year soak");
            Assert.GreaterOrEqual(sim.Villagers.Count, 6, "Village population should remain healthy over a full year.");
            Assert.Greater(sim.Inventory.TotalFood, 0, "Village should retain positive TotalFood across all 4 seasons.");
            Assert.GreaterOrEqual(sim.GetAverageHappiness(), 45f, "Average villager happiness should remain >= 45 across all 4 seasons.");

            int finalOutsideWearCells = CountWornCellsOutsideRadius(sim.Grid, center, center, 15f, 0.05f);
            Assert.Greater(finalOutsideWearCells, initialOutsideWearCells, "Desire Paths should visibly wear into the terrain beyond the starter clearing over a full year.");
            Assert.Greater(maxOutsideWearCells, initialOutsideWearCells, "Desire Paths should accumulate during villager daily travel.");
            AssertGridDesireWearValid(sim.Grid);
        }

        [Test]
        public void TimeSlicedPathfinding_Handles200VillagersWithinBudgetPerTick()
        {
            var sim = new WorldSimulation();
            sim.InitializeNewVillage(2026, peacefulMode: true);

            PlaceBuildingNearCenter(sim, BuildingType.WoodcutterCamp, instant: true);
            PlaceBuildingNearCenter(sim, BuildingType.ForagerHut, instant: true);
            PlaceBuildingNearCenter(sim, BuildingType.ThatchHut, instant: true);

            while (sim.Villagers.Count < 200)
                sim.SpawnNewVillager(false);

            Assert.AreEqual(200, sim.Villagers.Count);
            Assert.Greater(sim.VillagerAI.MaxPathComputationsPerTick, 0, "MaxPathComputationsPerTick must be configured > 0.");

            sim.Time.TimeOfDay = 9f;
            sim.Time.SpeedMultiplier = 1f;

            var sw = Stopwatch.StartNew();
            int totalPathComputations = 0;

            // Step 20 ticks at 0.05s (one deterministic sub-step per tick) so every AI tick's budget is validated.
            for (int tick = 0; tick < 20; tick++)
            {
                sim.Tick(0.05f);
                int used = sim.VillagerAI.LastTickPathComputations;
                Assert.LessOrEqual(
                    used,
                    sim.VillagerAI.MaxPathComputationsPerTick,
                    $"Tick {tick} exceeded pathfinding budget ({used} > {sim.VillagerAI.MaxPathComputationsPerTick}).");
                totalPathComputations += used;
            }
            sw.Stop();

            Assert.Greater(totalPathComputations, 0, "200 daytime villagers should trigger time-sliced pathfinding requests.");
            Assert.Less(sw.ElapsedMilliseconds, 2000, $"20 ticks for 200 villagers took {sw.ElapsedMilliseconds}ms (budget < 2000ms).");
            AssertVillagersValidAndInBounds(sim, "200-villager pathfinding stress");
        }

        [Test]
        public void WoodenBridgeAndVillageGate_PlacementPathingAndVisuals()
        {
            var sim = new WorldSimulation();
            sim.InitializeNewVillage(2026, peacefulMode: true);
            sim.CurrentTier = VillageTier.SmallHamlet;

            // 1. Find a river cell bordering dry land and place WoodenBridge
            Assert.IsTrue(
                TryFindRiverShoreCell(sim, out int bridgeGx, out int bridgeGz),
                "Could not locate a river cell bordering dry land on WorldGrid.");

            Vec2f bridgeWorld = sim.Grid.GridToWorld(bridgeGx, bridgeGz);
            var bridge = sim.Economy.PlaceBuilding(sim, BuildingType.WoodenBridge, bridgeWorld.X, bridgeWorld.Z, 0f, instant: true);
            Assert.IsNotNull(bridge, "WoodenBridge should be placed cleanly on river cell bordering dry land.");

            int bridgeCellsNear = 0;
            for (int dz = -4; dz <= 4; dz++)
            {
                for (int dx = -4; dx <= 4; dx++)
                {
                    int gx = bridgeGx + dx;
                    int gz = bridgeGz + dz;
                    if (sim.Grid.InBounds(gx, gz) && sim.Grid.Bridges[gx, gz])
                    {
                        bridgeCellsNear++;
                        Assert.IsFalse(sim.Grid.Blocked[gx, gz], $"Bridge cell ({gx},{gz}) must not be blocked.");
                    }
                }
            }
            Assert.Greater(bridgeCellsNear, 0, "WorldGrid.Bridges must contain at least one true cell under the placed WoodenBridge.");

            // 2. Place VillageGate on dry land and verify it does NOT block villagers from passing
            var gate = PlaceBuildingNearCenter(sim, BuildingType.VillageGate, instant: true);
            Assert.IsNotNull(gate, "VillageGate should place cleanly on dry land.");

            sim.Grid.WorldToGrid(gate.X, gate.Z, out int gateGx, out int gateGz);
            Assert.IsFalse(sim.Grid.Blocked[gateGx, gateGz], "VillageGate must not block villagers on its center cell.");

            // Verify A* can path directly through/across the VillageGate
            Assert.IsTrue(
                TryGetPassableGateEndpoints(sim.Grid, gate, out Vec2f gateStart, out Vec2f gateEnd),
                "Could not find passable endpoints on opposite sides of VillageGate.");
            var gatePath = sim.Grid.FindPath(gateStart, gateEnd, 400);
            Assert.IsNotNull(gatePath);
            Assert.Greater(gatePath.Count, 0);
            Assert.LessOrEqual(
                gatePath[gatePath.Count - 1].DistanceTo(gateEnd),
                2.5f,
                "Villagers must be able to path cleanly across/through a placed VillageGate.");

            // 3. Verify both GreyboxModelFactory and VietnameseModelFactory build valid visuals for both buildings
            var root = new GameObject("TempPhase1VisualVerifyRoot");
            try
            {
                IVillageModelFactory[] factories =
                {
                    new GreyboxModelFactory(),
                    new VietnameseModelFactory(null)
                };
                BuildingType[] phase1Types =
                {
                    BuildingType.WoodenBridge,
                    BuildingType.VillageGate
                };

                for (int f = 0; f < factories.Length; f++)
                {
                    var factory = factories[f];
                    string factoryName = factory.GetType().Name;

                    for (int t = 0; t < phase1Types.Length; t++)
                    {
                        BuildingType bt = phase1Types[t];
                        var sample = new BuildingInstance
                        {
                            Id = 900 + f * 10 + t,
                            Type = bt,
                            IsConstructed = true,
                            BuildWorkDone = 10f,
                            BuildWorkRequired = 10f
                        };

                        var handle = factory.CreateBuildingVisual(sample, root.transform);
                        Assert.IsNotNull(handle, $"{factoryName} returned null visual handle for {bt}.");

                        var mf = handle.GetComponentInChildren<MeshFilter>();
                        Assert.IsNotNull(mf, $"{factoryName} missing MeshFilter for {bt}.");
                        Assert.IsNotNull(mf.sharedMesh, $"{factoryName} missing sharedMesh for {bt}.");
                        Assert.Greater(mf.sharedMesh.vertexCount, 0, $"{factoryName} generated empty mesh for {bt}.");

                        var ghost = factory.CreatePlacementGhost(bt);
                        Assert.IsNotNull(ghost, $"{factoryName} returned null placement ghost for {bt}.");
                        UnityEngine.Object.DestroyImmediate(ghost);
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FamilyGenerations_PairingBirthChildGrowthAndElderRetirement()
        {
            var sim = new WorldSimulation();
            sim.InitializeNewVillage(2026, peacefulMode: true);

            // Ensure ample open housing and an active workplace
            var familyHouse = PlaceBuildingNearCenter(sim, BuildingType.ThatchHut, instant: true);
            var spareHouse = PlaceBuildingNearCenter(sim, BuildingType.ThatchHut, instant: true);
            var workplace = PlaceBuildingNearCenter(sim, BuildingType.WoodcutterCamp, instant: true);
            Assert.IsNotNull(familyHouse);
            Assert.IsNotNull(spareHouse);
            Assert.IsNotNull(workplace);

            for (int i = 0; i < sim.Villagers.Count; i++)
            {
                sim.Villagers[i].Happiness = 80f;
                sim.Villagers[i].Hunger = 92f;
                sim.Villagers[i].Warmth = 95f;
                sim.Villagers[i].Rest = 95f;
            }

            // Configure 2 opposite-gender adults (age 24) sharing familyHouse with 2 free beds for offspring
            var adultMale = sim.Villagers[0];
            var adultFemale = sim.Villagers[1];
            RemoveVillagerFromAllHomes(sim, adultMale.Id);
            RemoveVillagerFromAllHomes(sim, adultFemale.Id);

            adultMale.IsFemale = false;
            adultMale.Age = 24;
            adultMale.HomeBuildingId = familyHouse.Id;
            familyHouse.ResidentIds.Add(adultMale.Id);

            adultFemale.IsFemale = true;
            adultFemale.Age = 24;
            adultFemale.HomeBuildingId = familyHouse.Id;
            familyHouse.ResidentIds.Add(adultFemale.Id);

            // Configure 1 elder candidate (age 59) assigned to workplace
            var elderWorker = sim.Villagers[2];
            elderWorker.Age = 59;
            workplace.DesiredWorkers = 2;
            elderWorker.JobBuildingId = workplace.Id;
            elderWorker.Job = workplace.Definition.WorkerJob;
            if (!workplace.AssignedWorkerIds.Contains(elderWorker.Id))
                workplace.AssignedWorkerIds.Add(elderWorker.Id);

            // Configure 1 youth (age 13) who will grow up to working age (14) on Spring transition
            var growingChild = sim.Villagers[3];
            growingChild.Age = 13;
            growingChild.JobBuildingId = -1;
            growingChild.Job = JobType.Laborer;

            Assert.AreEqual(59, elderWorker.Age);
            Assert.IsFalse(elderWorker.IsElder, "Age 59 villager should not be Elder yet.");
            Assert.AreEqual(workplace.Id, elderWorker.JobBuildingId);

            int popBefore = sim.Villagers.Count;

            // Trigger Spring Year 2 transition
            sim.Time.CurrentSeason = Season.Spring;
            sim.Time.Year = 2;
            sim.Progression.OnNewSeason(sim, Season.Spring, 2);

            // 1. Elder ages to 60 and retires cleanly
            Assert.AreEqual(60, elderWorker.Age, "Age 59 worker should age to 60 on Spring transition.");
            Assert.IsTrue(elderWorker.IsElder, "Age 60 villager must report IsElder == true.");
            Assert.AreEqual(-1, elderWorker.JobBuildingId, "Elder reaching age 60 must retire cleanly (JobBuildingId == -1).");
            Assert.IsFalse(workplace.AssignedWorkerIds.Contains(elderWorker.Id), "Retired elder must be removed from workplace AssignedWorkerIds.");

            // Auto-balance must never re-assign retired elders to jobs
            sim.Economy.AutoBalanceAllWorkers(sim);
            Assert.AreEqual(-1, elderWorker.JobBuildingId, "AutoBalanceAllWorkers must keep retired elders unassigned.");

            // 2. Child grows cleanly from 13 to 14
            Assert.AreEqual(14, growingChild.Age, "Age 13 child should grow to age 14 on Spring year transition.");
            Assert.IsFalse(growingChild.IsElder);

            // 3. Family pairing & child spawning over seasonal cycles with high happiness & open housing
            Season[] extraSeasons = { Season.Summer, Season.Autumn, Season.Winter, Season.Spring };
            int yearCursor = 2;
            for (int s = 0; s < extraSeasons.Length; s++)
            {
                bool hasNewPopulation = sim.Villagers.Count > popBefore;
                bool hasChild = sim.Villagers.Exists(v => v.Age < 14);
                if (hasNewPopulation && hasChild)
                    break;

                for (int i = 0; i < sim.Villagers.Count; i++)
                    sim.Villagers[i].Happiness = 80f;

                if (extraSeasons[s] == Season.Spring)
                    yearCursor++;
                sim.Time.CurrentSeason = extraSeasons[s];
                sim.Time.Year = yearCursor;
                sim.Progression.OnNewSeason(sim, extraSeasons[s], yearCursor);
            }

            Assert.Greater(sim.Villagers.Count, popBefore, "Happy village with open housing and adult couple should grow.");
            Assert.IsTrue(sim.Villagers.Exists(v => v.Age < 14), "Expected at least one child (Age < 14) to be spawned cleanly.");

            // 4. Validate all villager IDs and building references (no negative/zero/dangling IDs)
            var seenIds = new HashSet<int>();
            for (int i = 0; i < sim.Villagers.Count; i++)
            {
                var v = sim.Villagers[i];
                Assert.Greater(v.Id, 0, $"Villager '{v.Name}' has invalid non-positive Id {v.Id}.");
                Assert.IsTrue(seenIds.Add(v.Id), $"Duplicate villager Id detected: {v.Id}.");
                Assert.GreaterOrEqual(v.Age, 0, $"Villager '{v.Name}' has negative Age {v.Age}.");
                Assert.IsFalse(string.IsNullOrEmpty(v.Name), "Villager Name must not be null or empty.");
                Assert.IsFalse(string.IsNullOrEmpty(v.FamilySurname), "Villager FamilySurname must not be null or empty.");

                if (v.HomeBuildingId != -1)
                {
                    Assert.Greater(v.HomeBuildingId, 0, $"Invalid negative HomeBuildingId {v.HomeBuildingId}.");
                    Assert.IsNotNull(sim.GetBuildingById(v.HomeBuildingId), $"Dangling HomeBuildingId {v.HomeBuildingId} on '{v.Name}'.");
                }

                if (v.JobBuildingId != -1)
                {
                    Assert.Greater(v.JobBuildingId, 0, $"Invalid negative JobBuildingId {v.JobBuildingId}.");
                    Assert.IsNotNull(sim.GetBuildingById(v.JobBuildingId), $"Dangling JobBuildingId {v.JobBuildingId} on '{v.Name}'.");
                    Assert.IsFalse(v.IsElder, $"Elder '{v.Name}' (age {v.Age}) should not hold JobBuildingId {v.JobBuildingId}.");
                }
            }

            // 5. Tick briefly to verify elders, youths, and children all behave cleanly in VillagerAI
            for (int step = 0; step < 40; step++)
                sim.Tick(0.1f);

            AssertVillagersValidAndInBounds(sim, "post-family-generations AI tick");
        }

        private static BuildingInstance PlaceBuildingNearCenter(WorldSimulation sim, BuildingType type, bool instant)
        {
            float cx = WorldGrid.WorldSize * 0.5f;
            float cz = WorldGrid.WorldSize * 0.5f;

            for (float radius = 8f; radius <= 72f; radius += 3f)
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

        private static bool TryFindRiverShoreCell(WorldSimulation sim, out int outGx, out int outGz)
        {
            int fallbackGx = -1;
            int fallbackGz = -1;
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

                    if (fallbackGx == -1)
                    {
                        fallbackGx = gx;
                        fallbackGz = gz;
                    }

                    Vec2f worldPos = sim.Grid.GridToWorld(gx, gz);
                    if (sim.Economy.CanPlaceBuilding(sim, BuildingType.WoodenBridge, worldPos.X, worldPos.Z, out _))
                    {
                        outGx = gx;
                        outGz = gz;
                        return true;
                    }
                }
            }

            outGx = fallbackGx;
            outGz = fallbackGz;
            return fallbackGx != -1;
        }

        private static bool TryGetPassableGateEndpoints(WorldGrid grid, BuildingInstance gate, out Vec2f start, out Vec2f end)
        {
            float[] offsets = { 6f, 4.5f };
            for (int o = 0; o < offsets.Length; o++)
            {
                float d = offsets[o];
                Vec2f[] starts = { new Vec2f(gate.X - d, gate.Z), new Vec2f(gate.X, gate.Z - d) };
                Vec2f[] ends = { new Vec2f(gate.X + d, gate.Z), new Vec2f(gate.X, gate.Z + d) };
                for (int i = 0; i < starts.Length; i++)
                {
                    grid.WorldToGrid(starts[i].X, starts[i].Z, out int sx, out int sz);
                    grid.WorldToGrid(ends[i].X, ends[i].Z, out int ex, out int ez);
                    if (!grid.IsWater(sx, sz) && !grid.Blocked[sx, sz] &&
                        !grid.IsWater(ex, ez) && !grid.Blocked[ex, ez])
                    {
                        start = starts[i];
                        end = ends[i];
                        return true;
                    }
                }
            }
            start = default;
            end = default;
            return false;
        }

        private static void RemoveVillagerFromAllHomes(WorldSimulation sim, int villagerId)
        {
            for (int i = 0; i < sim.Buildings.Count; i++)
                sim.Buildings[i].ResidentIds.Remove(villagerId);
        }

        private static int CountWornCellsOutsideRadius(WorldGrid grid, float cx, float cz, float minRadius, float threshold)
        {
            float minRadiusSq = minRadius * minRadius;
            int count = 0;
            for (int gz = 0; gz < WorldGrid.GridSize; gz++)
            {
                for (int gx = 0; gx < WorldGrid.GridSize; gx++)
                {
                    if (grid.DesireWear[gx, gz] <= threshold) continue;
                    Vec2f p = grid.GridToWorld(gx, gz);
                    float dx = p.X - cx;
                    float dz = p.Z - cz;
                    if (dx * dx + dz * dz >= minRadiusSq)
                        count++;
                }
            }
            return count;
        }

        private static void AssertGridDesireWearValid(WorldGrid grid)
        {
            for (int gz = 0; gz < WorldGrid.GridSize; gz++)
            {
                for (int gx = 0; gx < WorldGrid.GridSize; gx++)
                {
                    float w = grid.DesireWear[gx, gz];
                    Assert.IsFalse(float.IsNaN(w) || float.IsInfinity(w), $"DesireWear[{gx},{gz}] is non-finite: {w}.");
                    Assert.GreaterOrEqual(w, 0f, $"DesireWear[{gx},{gz}] is negative: {w}.");
                    Assert.LessOrEqual(w, 1.001f, $"DesireWear[{gx},{gz}] exceeds 1.0: {w}.");
                }
            }
        }

        private static void AssertVillagersValidAndInBounds(WorldSimulation sim, string context)
        {
            for (int i = 0; i < sim.Villagers.Count; i++)
            {
                var v = sim.Villagers[i];
                Assert.IsFalse(float.IsNaN(v.X) || float.IsInfinity(v.X), $"Villager {v.Id} X is non-finite at {context}.");
                Assert.IsFalse(float.IsNaN(v.Z) || float.IsInfinity(v.Z), $"Villager {v.Id} Z is non-finite at {context}.");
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
        }
    }
}
