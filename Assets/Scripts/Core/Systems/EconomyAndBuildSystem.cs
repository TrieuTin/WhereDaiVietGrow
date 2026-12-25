using System;
using System.Collections.Generic;
using WhereKingdomsGrow.Core.Localization;
using WhereKingdomsGrow.Core.Model;

namespace WhereKingdomsGrow.Core.Systems
{
    public class EconomyAndBuildSystem
    {
        public bool AutoAssignWorkers { get; set; } = true;
        private float _autoAssignTimer = 2f;
        private float _regrowTimer = 10f;
        private float _pathDecayTimer = 25f;

        public bool CanPlaceBuilding(
            WorldSimulation sim,
            BuildingType type,
            float wx,
            float wz,
            out string reason)
        {
            var def = BuildingCatalog.Get(type);

            if ((int)sim.CurrentTier < (int)def.RequiredTier)
            {
                reason = $"Cần đạt cấp {ViLocalization.GetTierName(def.RequiredTier)}";
                return false;
            }

            float margin = def.FootprintRadius + 6f;
            if (wx < margin || wz < margin || wx > WorldGrid.WorldSize - margin || wz > WorldGrid.WorldSize - margin)
            {
                reason = "Quá sát rìa thung lũng";
                return false;
            }

            if (sim.Grid.IsWaterAtWorld(wx, wz))
            {
                reason = "Không thể xây dưới lòng nước";
                return false;
            }

            if (def.RequiresWaterEdge)
            {
                if (!sim.Grid.IsNearWater(wx, wz, def.FootprintRadius + 4.5f))
                {
                    reason = "Cần đặt sát bờ sông hoặc ao cá";
                    return false;
                }
            }
            else
            {
                // Avoid placing non-dock buildings partly inside water
                float rCheck = def.FootprintRadius * 0.7f;
                if (sim.Grid.IsWaterAtWorld(wx + rCheck, wz) ||
                    sim.Grid.IsWaterAtWorld(wx - rCheck, wz) ||
                    sim.Grid.IsWaterAtWorld(wx, wz + rCheck) ||
                    sim.Grid.IsWaterAtWorld(wx, wz - rCheck))
                {
                    reason = "Quá sát mặt nước";
                    return false;
                }
            }

            float slope = sim.Grid.SampleSlope(wx, wz);
            if (slope > 0.58f)
            {
                reason = "Địa hình quá dốc";
                return false;
            }

            // Overlap check against existing buildings
            for (int i = 0; i < sim.Buildings.Count; i++)
            {
                var other = sim.Buildings[i];
                float minDist = def.FootprintRadius + other.Definition.FootprintRadius + 0.6f;
                float dx = other.X - wx;
                float dz = other.Z - wz;
                if (dx * dx + dz * dz < minDist * minDist)
                {
                    reason = "Trùng vị trí công trình khác";
                    return false;
                }
            }

            reason = "Sẵn sàng xây dựng";
            return true;
        }

        public BuildingInstance PlaceBuilding(
            WorldSimulation sim,
            BuildingType type,
            float wx,
            float wz,
            float rotationY,
            bool instant = false)
        {
            if (!instant && !CanPlaceBuilding(sim, type, wx, wz, out _))
                return null;

            var def = BuildingCatalog.Get(type);
            var b = new BuildingInstance
            {
                Id = sim.AllocateId(),
                Type = type,
                X = wx,
                Z = wz,
                RotationY = rotationY,
                IsConstructed = instant,
                BuildWorkDone = instant ? def.WorkSecondsRequired : 0f,
                BuildWorkRequired = def.WorkSecondsRequired,
                DesiredWorkers = def.MaxWorkers > 0 ? Math.Min(def.MaxWorkers, 2) : 0,
                LocalSoilFertility = Math.Max(0.25f, sim.Grid.SampleFertility(wx, wz)),
                Integrity = 100f,
                FirewoodFuel = 15f
            };

            if (!instant && def.BuildCosts != null)
            {
                for (int i = 0; i < def.BuildCosts.Length; i++)
                {
                    b.Materials.Add(new MaterialRequirementProgress
                    {
                        Type = def.BuildCosts[i].Type,
                        Required = def.BuildCosts[i].Amount,
                        Delivered = 0
                    });
                }
            }

            sim.Buildings.Add(b);
            sim.Grid.FlattenFootprint(wx, wz, def.FootprintRadius);
            sim.Grid.ClearNodesInRadius(wx, wz, def.FootprintRadius + 1.5f);
            if (!def.IsFarm)
                sim.Grid.SetFootprintBlocked(wx, wz, def.FootprintRadius, true);

            RecalculateStorageCapacity(sim);
            sim.NotifyBuildingChanged(b);
            return b;
        }

        public bool StartUpgradeBuilding(WorldSimulation sim, BuildingInstance b, out string reason)
        {
            var def = b.Definition;
            if (!b.IsConstructed || b.IsUpgrading || !def.UpgradesTo.HasValue)
            {
                reason = "Công trình chưa thể nâng cấp";
                return false;
            }

            var targetType = def.UpgradesTo.Value;
            var targetDef = BuildingCatalog.Get(targetType);
            if ((int)sim.CurrentTier < (int)targetDef.RequiredTier)
            {
                reason = $"Cần đạt cấp {ViLocalization.GetTierName(targetDef.RequiredTier)}";
                return false;
            }

            b.IsUpgrading = true;
            b.BuildWorkDone = 0f;
            b.BuildWorkRequired = def.UpgradeWorkSeconds;
            b.Materials.Clear();
            if (def.UpgradeCosts != null)
            {
                for (int i = 0; i < def.UpgradeCosts.Length; i++)
                {
                    b.Materials.Add(new MaterialRequirementProgress
                    {
                        Type = def.UpgradeCosts[i].Type,
                        Required = def.UpgradeCosts[i].Amount,
                        Delivered = 0
                    });
                }
            }
            reason = "Đã lên kế hoạch nâng cấp lên Nhà Gỗ Mái Ngói!";
            sim.NotifyToast(reason);
            return true;
        }

        public void CompleteConstructionOrUpgrade(WorldSimulation sim, BuildingInstance b)
        {
            if (b.IsUpgrading && b.Definition.UpgradesTo.HasValue)
            {
                b.Type = b.Definition.UpgradesTo.Value;
                b.IsUpgrading = false;
                b.IsConstructed = true;
                b.BuildWorkDone = b.BuildWorkRequired;
                b.Materials.Clear();
                sim.NotifyToast($"Đã nâng cấp xong {ViLocalization.GetBuildingName(b.Type)}!");
            }
            else
            {
                b.IsConstructed = true;
                b.BuildWorkDone = b.BuildWorkRequired;
                b.Materials.Clear();
                sim.NotifyToast($"Hoàn thành {ViLocalization.GetBuildingName(b.Type)}!");
            }

            RecalculateStorageCapacity(sim);
            AssignHomelessVillagers(sim);
            sim.NotifyBuildingChanged(b);
            sim.NotifySfx("build_complete");
        }

        public bool DemolishBuilding(WorldSimulation sim, int buildingId)
        {
            var b = sim.GetBuildingById(buildingId);
            if (b == null) return false;
            if (b.Type == BuildingType.Campfire && CountBuildingsOfType(sim, BuildingType.Campfire) <= 1)
            {
                sim.NotifyToast("Không thể phá Bếp Lửa Khai Hoang cuối cùng!");
                return false;
            }

            // Release workers and residents gracefully
            for (int i = 0; i < sim.Villagers.Count; i++)
            {
                var v = sim.Villagers[i];
                if (v.JobBuildingId == buildingId)
                {
                    v.JobBuildingId = -1;
                    v.Job = JobType.Laborer;
                }
                if (v.HomeBuildingId == buildingId)
                    v.HomeBuildingId = -1;
            }

            // Refund 40% of delivered/build costs
            var costs = b.Definition.BuildCosts;
            if (costs != null)
            {
                for (int i = 0; i < costs.Length; i++)
                {
                    int refund = Math.Max(1, costs[i].Amount * 2 / 5);
                    sim.Inventory.Add(costs[i].Type, refund);
                }
            }

            sim.Grid.SetFootprintBlocked(b.X, b.Z, b.Definition.FootprintRadius, false);
            sim.Buildings.Remove(b);
            RecalculateStorageCapacity(sim);
            AssignHomelessVillagers(sim);
            sim.NotifyBuildingChanged(null);
            return true;
        }

        public bool TryPaintRoad(WorldSimulation sim, float wx, float wz)
        {
            if (!sim.Inventory.Has(ResourceType.Stone, 1))
                return false;

            if (sim.Grid.PaintStoneRoad(wx, wz, 0))
            {
                sim.Inventory.TryConsume(ResourceType.Stone, 1);
                sim.NotifySfx("place_road");
                return true;
            }
            return false;
        }

        public void AdjustDesiredWorkers(WorldSimulation sim, BuildingInstance b, int delta)
        {
            if (b == null || b.Definition.MaxWorkers <= 0) return;
            int target = Math.Max(0, Math.Min(b.Definition.MaxWorkers, b.DesiredWorkers + delta));
            b.DesiredWorkers = target;
            RebalanceWorkersForBuilding(sim, b);
        }

        public void Tick(WorldSimulation sim, float dt)
        {
            // 1. Seasonal Rice Paddy growth & fertility cycle
            TickRicePaddies(sim, dt);

            // 2. Auto-repair gentle raid damage & burn cozy winter firewood in homes
            TickBuildingUpkeep(sim, dt);

            // 3. Auto-assign workers & homeless placement
            _autoAssignTimer -= dt;
            if (_autoAssignTimer <= 0f)
            {
                _autoAssignTimer = 3.0f;
                AssignHomelessVillagers(sim);
                if (AutoAssignWorkers)
                    AutoBalanceAllWorkers(sim);
            }

            // 4. Natural bamboo/tree regeneration so cozy village never runs barren
            _regrowTimer -= dt;
            if (_regrowTimer <= 0f)
            {
                _regrowTimer = 14f;
                TickNaturalRegrowth(sim, 14f);
            }

            // 5. Gentle grass regrowth on unused Desire Paths in Spring/Summer
            _pathDecayTimer -= dt;
            if (_pathDecayTimer <= 0f)
            {
                _pathDecayTimer = 28f;
                if (sim.Time.CurrentSeason == Season.Spring || sim.Time.CurrentSeason == Season.Summer)
                    sim.Grid.DecayUnusedPaths(0.015f);
            }
        }

        private void TickRicePaddies(WorldSimulation sim, float dt)
        {
            var season = sim.Time.CurrentSeason;
            for (int i = 0; i < sim.Buildings.Count; i++)
            {
                var b = sim.Buildings[i];
                if (!b.IsConstructed || !b.Definition.IsFarm) continue;

                if (season == Season.Winter)
                {
                    b.IsCropPlanted = false;
                    b.CropGrowth = 0f;
                    // Winter fallow gently restores soil fertility!
                    b.LocalSoilFertility = Math.Min(1.0f, b.LocalSoilFertility + dt * 0.0018f);
                }
                else if (b.IsCropPlanted && b.CropGrowth < 1f)
                {
                    float seasonRate = season == Season.Summer ? 1.25f : (season == Season.Spring ? 0.9f : 0.7f);
                    float rainBonus = sim.Time.CurrentWeather == WeatherType.Rain ? 1.25f : 1.0f;
                    // Full growth takes ~1.5 game days so Spring plant -> Summer grow -> Autumn golden harvest!
                    float growthDelta = (dt / 150f) * seasonRate * rainBonus * (0.65f + 0.5f * b.LocalSoilFertility);
                    b.CropGrowth = Math.Min(1f, b.CropGrowth + growthDelta);
                }
            }
        }

        private void TickBuildingUpkeep(WorldSimulation sim, float dt)
        {
            bool isCold = sim.Time.AmbientTemperatureC < 12f;
            for (int i = 0; i < sim.Buildings.Count; i++)
            {
                var b = sim.Buildings[i];
                if (!b.IsConstructed) continue;

                if (b.Integrity < 100f)
                {
                    // Gentle automatic maintenance when villagers are around
                    b.Integrity = Math.Min(100f, b.Integrity + dt * 0.9f);
                }

                if ((b.Definition.HousingCapacity > 0 || b.Type == BuildingType.Campfire) && isCold)
                {
                    b.FirewoodFuel -= dt * 0.09f;
                    if (b.FirewoodFuel <= 2f && sim.Inventory.TryConsume(ResourceType.Firewood, 1))
                        b.FirewoodFuel += 18f;
                    if (b.FirewoodFuel < 0f) b.FirewoodFuel = 0f;
                }
                else if (b.FirewoodFuel < 10f)
                {
                    b.FirewoodFuel = Math.Min(10f, b.FirewoodFuel + dt * 0.2f);
                }
            }
        }

        private void TickNaturalRegrowth(WorldSimulation sim, float elapsed)
        {
            for (int i = 0; i < sim.Grid.ResourceNodes.Count; i++)
            {
                var n = sim.Grid.ResourceNodes[i];
                if (n.Type == WorldNodeType.StoneBoulder || n.Type == WorldNodeType.IronVein)
                    continue;

                if (n.IsDepleted)
                {
                    n.RegrowTimer += elapsed;
                    if (n.RegrowTimer >= 75f)
                    {
                        n.RegrowTimer = 0f;
                        n.RemainingAmount = n.MaxAmount;
                    }
                }
                else if (n.RemainingAmount < n.MaxAmount && sim.Time.CurrentSeason == Season.Spring)
                {
                    n.RemainingAmount = Math.Min(n.MaxAmount, n.RemainingAmount + 1);
                }
            }
        }

        public void AssignHomelessVillagers(WorldSimulation sim)
        {
            // Clean invalid residents
            for (int i = 0; i < sim.Buildings.Count; i++)
            {
                var b = sim.Buildings[i];
                b.ResidentIds.RemoveAll(vid => sim.GetVillagerById(vid) == null);
            }

            for (int i = 0; i < sim.Villagers.Count; i++)
            {
                var v = sim.Villagers[i];
                if (v.HomeBuildingId != -1 && sim.GetBuildingById(v.HomeBuildingId) != null)
                    continue;

                // Prefer a house with matching family surname first, then any open house
                BuildingInstance bestHouse = null;
                for (int j = 0; j < sim.Buildings.Count; j++)
                {
                    var b = sim.Buildings[j];
                    if (!b.IsConstructed || b.Definition.HousingCapacity <= 0) continue;
                    if (b.ResidentIds.Count >= b.Definition.HousingCapacity) continue;

                    bool sameFamily = false;
                    for (int r = 0; r < b.ResidentIds.Count; r++)
                    {
                        var res = sim.GetVillagerById(b.ResidentIds[r]);
                        if (res != null && res.FamilySurname == v.FamilySurname)
                        {
                            sameFamily = true;
                            break;
                        }
                    }

                    if (sameFamily)
                    {
                        bestHouse = b;
                        break;
                    }
                    if (bestHouse == null)
                        bestHouse = b;
                }

                if (bestHouse != null)
                {
                    v.HomeBuildingId = bestHouse.Id;
                    bestHouse.ResidentIds.Add(v.Id);
                    v.AddLog($"Chuyển vào sinh sống tại {ViLocalization.GetBuildingName(bestHouse.Type)}.");
                }
            }
        }

        public void RebalanceWorkersForBuilding(WorldSimulation sim, BuildingInstance b)
        {
            b.AssignedWorkerIds.RemoveAll(id => sim.GetVillagerById(id) == null);

            // Release excess workers back to Laborer
            while (b.AssignedWorkerIds.Count > b.DesiredWorkers)
            {
                int vid = b.AssignedWorkerIds[b.AssignedWorkerIds.Count - 1];
                b.AssignedWorkerIds.RemoveAt(b.AssignedWorkerIds.Count - 1);
                var v = sim.GetVillagerById(vid);
                if (v != null)
                {
                    v.JobBuildingId = -1;
                    v.Job = JobType.Laborer;
                    v.AddLog("Chuyển về làm Lao động tự do & Thợ xây.");
                }
            }

            // Assign free laborers up to desired count
            while (b.AssignedWorkerIds.Count < b.DesiredWorkers && b.IsConstructed)
            {
                VillagerEntity laborer = FindAvailableLaborer(sim, b.Position);
                if (laborer == null) break;
                laborer.JobBuildingId = b.Id;
                laborer.Job = b.Definition.WorkerJob;
                b.AssignedWorkerIds.Add(laborer.Id);
                laborer.AddLog($"Nhận việc {ViLocalization.GetJobName(laborer.Job)} tại {ViLocalization.GetBuildingName(b.Type)}.");
            }
        }

        public void AutoBalanceAllWorkers(WorldSimulation sim)
        {
            // Keep at least 1-2 free laborers when constructions are pending!
            bool hasPendingBuild = false;
            for (int i = 0; i < sim.Buildings.Count; i++)
            {
                if (!sim.Buildings[i].IsConstructed || sim.Buildings[i].IsUpgrading)
                {
                    hasPendingBuild = true;
                    break;
                }
            }

            int freeLaborers = 0;
            for (int i = 0; i < sim.Villagers.Count; i++)
            {
                if (sim.Villagers[i].Job == JobType.Laborer && sim.Villagers[i].Age >= 14)
                    freeLaborers++;
            }

            int reserveLaborers = hasPendingBuild ? Math.Min(2, Math.Max(1, sim.Villagers.Count / 5)) : 1;

            // Priority order: Food -> Firewood -> Wood -> Other workshops -> Watchtower
            for (int i = 0; i < sim.Buildings.Count; i++)
            {
                var b = sim.Buildings[i];
                if (!b.IsConstructed || b.Definition.MaxWorkers <= 0) continue;
                b.AssignedWorkerIds.RemoveAll(id => sim.GetVillagerById(id) == null);

                while (b.AssignedWorkerIds.Count < b.DesiredWorkers && freeLaborers > reserveLaborers)
                {
                    var laborer = FindAvailableLaborer(sim, b.Position);
                    if (laborer == null) break;
                    laborer.JobBuildingId = b.Id;
                    laborer.Job = b.Definition.WorkerJob;
                    b.AssignedWorkerIds.Add(laborer.Id);
                    laborer.AddLog($"Nhận việc {ViLocalization.GetJobName(laborer.Job)}.");
                    freeLaborers--;
                }
            }
        }

        private VillagerEntity FindAvailableLaborer(WorldSimulation sim, Vec2f near)
        {
            VillagerEntity best = null;
            float bestSq = float.MaxValue;
            for (int i = 0; i < sim.Villagers.Count; i++)
            {
                var v = sim.Villagers[i];
                if (v.Job != JobType.Laborer || v.Age < 14) continue;
                float dSq = v.Position.SqrDistanceTo(near);
                if (dSq < bestSq)
                {
                    bestSq = dSq;
                    best = v;
                }
            }
            return best;
        }

        public void RecalculateStorageCapacity(WorldSimulation sim)
        {
            int cap = 160;
            for (int i = 0; i < sim.Buildings.Count; i++)
            {
                var b = sim.Buildings[i];
                if (b.IsConstructed)
                    cap += b.Definition.StorageBonus;
            }
            sim.Inventory.StorageCapacity = cap;
        }

        public int CountBuildingsOfType(WorldSimulation sim, BuildingType type)
        {
            int count = 0;
            for (int i = 0; i < sim.Buildings.Count; i++)
                if (sim.Buildings[i].Type == type) count++;
            return count;
        }
    }
}
