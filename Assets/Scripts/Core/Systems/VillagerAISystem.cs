using System;
using System.Collections.Generic;
using WhereKingdomsGrow.Core.Localization;
using WhereKingdomsGrow.Core.Model;

namespace WhereKingdomsGrow.Core.Systems
{
    /// <summary>
    /// Simulates each villager's daily life rhythm:
    /// Morning work / hauling / stage construction -> Midday meal -> Evening socializing around
    /// Campfire / Đình Làng / Quán Trà -> Sleeping snugly at home. Every footstep imprints Desire Paths!
    /// </summary>
    public class VillagerAISystem
    {
        private const float BaseWalkSpeed = 3.1f;

        public void Tick(WorldSimulation sim, float dt)
        {
            float tempC = sim.Time.AmbientTemperatureC;
            bool isWinterCold = tempC < 10f;
            bool isEvening = sim.Time.IsEveningSocialTime;
            bool isSleep = sim.Time.IsSleepTime;

            for (int i = 0; i < sim.Villagers.Count; i++)
            {
                var v = sim.Villagers[i];
                UpdateNeeds(sim, v, dt, isWinterCold);
                EquipHelpfulGear(sim, v, isWinterCold);
                TickVillagerBehavior(sim, v, dt, isWinterCold, isEvening, isSleep);
            }
        }

        private void UpdateNeeds(WorldSimulation sim, VillagerEntity v, float dt, bool isWinterCold)
        {
            // Gentle cozy decay rates (never punishingly lethal; low needs lower mood & work speed)
            float hungerRate = v.State == VillagerState.Sleeping ? 0.14f : 0.30f;
            v.Hunger = Clamp(v.Hunger - dt * hungerRate, 5f, 100f);

            float restRate = v.State == VillagerState.Sleeping ? -3.2f : (v.State == VillagerState.Working || v.State == VillagerState.Building ? 0.34f : 0.18f);
            v.Rest = Clamp(v.Rest - dt * restRate, 5f, 100f);

            bool nearWarmth = IsNearWarmBuilding(sim, v.Position);
            if (nearWarmth || v.State == VillagerState.Sleeping)
            {
                v.Warmth = Clamp(v.Warmth + dt * 3.0f, 10f, 100f);
            }
            else if (isWinterCold)
            {
                float coldRate = v.HasWarmCoat ? 0.25f : 0.72f;
                v.Warmth = Clamp(v.Warmth - dt * coldRate, 10f, 100f);
            }
            else
            {
                v.Warmth = Clamp(v.Warmth + dt * 0.6f, 10f, 100f);
            }

            // Compute target happiness smoothly from needs + village auras + housing + cozy festival
            float auraBonus = SampleHappinessAura(sim, v.Position);
            float housingBonus = v.HomeBuildingId != -1 ? 10f : -12f;
            float socialBonus = v.State == VillagerState.Socializing ? 12f : 0f;
            float festivalBonus = sim.FestivalHappinessBoost > 0f ? 14f : 0f;
            float baseMood = (v.Hunger * 0.34f + v.Warmth * 0.28f + v.Rest * 0.26f) + housingBonus + auraBonus * 0.55f + socialBonus + festivalBonus;
            float targetHappy = Clamp(baseMood, 12f, 100f);
            v.Happiness += (targetHappy - v.Happiness) * Math.Min(1f, dt * 0.12f);

            // Emotion icon selection
            if (v.State == VillagerState.Defending) v.Emotion = VillagerEmotion.Alert;
            else if (v.Hunger < 30f) v.Emotion = VillagerEmotion.Hungry;
            else if (v.Warmth < 32f) v.Emotion = VillagerEmotion.Cold;
            else if (v.State == VillagerState.Sleeping || v.Rest < 24f) v.Emotion = VillagerEmotion.Tired;
            else if (v.State == VillagerState.Socializing) v.Emotion = VillagerEmotion.Social;
            else if (v.State == VillagerState.Building || v.State == VillagerState.Working) v.Emotion = VillagerEmotion.Working;
            else if (v.Happiness >= 75f) v.Emotion = VillagerEmotion.Happy;
            else v.Emotion = VillagerEmotion.Content;
        }

        private void EquipHelpfulGear(WorldSimulation sim, VillagerEntity v, bool isWinterCold)
        {
            if (isWinterCold && !v.HasWarmCoat && sim.Inventory.TryConsume(ResourceType.Coat, 1))
            {
                v.HasWarmCoat = true;
                v.AddLog("Mặc áo ấm chống gió bấc mùa đông.");
            }
            if (!v.HasTools && v.Age >= 14 && sim.Inventory.TryConsume(ResourceType.Tools, 1))
            {
                v.HasTools = true;
                v.AddLog("Nhận nông cụ mới từ Lò Rèn, làm việc hăng hái hơn!");
            }
        }

        private void TickVillagerBehavior(
            WorldSimulation sim,
            VillagerEntity v,
            float dt,
            bool isWinterCold,
            bool isEvening,
            bool isSleep)
        {
            // 0. Optional Militia Rally (only when Light Defense enabled, threats active, and rally button pressed)
            if (sim.Defense.MilitiaRallied && sim.Threats.Count > 0 && v.Age >= 16)
            {
                v.IsMilitiaActive = true;
                TickMilitiaBehavior(sim, v, dt);
                return;
            }
            if (v.IsMilitiaActive)
            {
                v.IsMilitiaActive = false;
                v.State = VillagerState.Idle;
                v.TargetThreatId = -1;
                v.AddLog("Yên bình trở lại, cất giáo quay về làm ăn.");
            }

            // 1. Continue walking along active path
            if (v.Path != null && v.PathIndex < v.Path.Count)
            {
                if (StepAlongPath(sim, v, dt))
                    return; // Still moving
            }

            // 2. Active timed actions (Eating, WarmingUp, Sleeping, Socializing, Building, Working)
            if (v.StateTimer > 0f)
            {
                v.StateTimer -= dt;
                if (v.State == VillagerState.Building)
                {
                    PerformConstructionTick(sim, v, dt);
                    return;
                }
                if (v.State == VillagerState.Working)
                {
                    PerformWorkplaceTick(sim, v, dt);
                    return;
                }
                if (v.State == VillagerState.Eating)
                {
                    v.Hunger = Math.Min(100f, v.Hunger + dt * 22f);
                    return;
                }
                if (v.State == VillagerState.WarmingUp)
                {
                    v.Warmth = Math.Min(100f, v.Warmth + dt * 20f);
                    return;
                }
                if (v.State == VillagerState.Socializing)
                {
                    v.Happiness = Math.Min(100f, v.Happiness + dt * 2.5f);
                    if (!isEvening && v.StateTimer > 2f) v.StateTimer = 1f;
                    return;
                }
                if (v.State == VillagerState.Sleeping)
                {
                    if (!isSleep && v.Rest > 80f) v.StateTimer = 0f;
                    return;
                }
                if (v.StateTimer > 0f) return;
            }

            // 3. Deliver hauled construction materials upon arrival at site
            if (v.State == VillagerState.HaulingToSite && v.IsCarrying && v.TargetBuildingId != -1)
            {
                var site = sim.GetBuildingById(v.TargetBuildingId);
                if (site != null && (!site.IsConstructed || site.IsUpgrading) && v.Position.DistanceTo(site.Position) <= site.Definition.FootprintRadius + 3.2f)
                {
                    DeliverMaterialToSite(sim, site, v);
                    if (site.AllMaterialsDelivered)
                    {
                        v.State = VillagerState.Building;
                        v.StateTimer = 6f;
                        v.AddLog($"Đang dựng {ViLocalization.GetBuildingName(site.Type)}.");
                        return;
                    }
                }
                else
                {
                    // Return carried material safely to inventory if site vanished
                    if (v.IsCarrying)
                    {
                        sim.Inventory.AddUnclamped(v.CarriedResource, v.CarriedAmount);
                        v.IsCarrying = false;
                        v.CarriedAmount = 0;
                    }
                }
            }

            // 4. Urgent physiological needs (Hunger / Winter Warmth)
            if (v.Hunger < 35f && TryStartEating(sim, v))
                return;

            if (isWinterCold && v.Warmth < 34f && TryStartWarmingUp(sim, v))
                return;

            // 5. Nighttime sleep routine (21:30 - 05:50)
            if (isSleep || v.Rest < 22f)
            {
                StartSleepingRoutine(sim, v);
                return;
            }

            // 6. Cozy evening socializing around Campfire / Đình Làng / Quán Trà / Giếng Nước (17:30 - 21:30)
            if (isEvening && v.Job != JobType.Guard)
            {
                StartEveningSocialRoutine(sim, v);
                return;
            }

            // 7. Daytime work, hauling & construction!
            if (v.Age < 14)
            {
                WanderNearHomeOrSocial(sim, v, "Chơi đùa quanh sân làng.");
                return;
            }

            if (v.Job == JobType.Laborer)
            {
                DecideLaborerTask(sim, v);
            }
            else
            {
                DecideAssignedWorkerTask(sim, v);
            }
        }

        private void TickMilitiaBehavior(WorldSimulation sim, VillagerEntity v, float dt)
        {
            var threat = sim.FindNearestThreat(v.Position);
            if (threat == null)
            {
                v.State = VillagerState.Idle;
                return;
            }

            v.State = VillagerState.Defending;
            v.TargetThreatId = threat.Id;
            float dist = v.Position.DistanceTo(threat.Position);
            if (dist <= 2.3f)
            {
                v.ClearPath();
                FaceTowards(v, threat.Position);
                float dmg = (v.HasTools ? 18f : 12f) * dt;
                threat.Health -= dmg;
                v.AddLog("Cùng dân binh xua đuổi thú dữ/kẻ xấu khỏi làng!");
            }
            else
            {
                // Move briskly toward threat
                if (v.Path.Count == 0 || v.PathIndex >= v.Path.Count || v.MoveTarget.DistanceTo(threat.Position) > 3f)
                {
                    v.MoveTarget = threat.Position;
                    v.SetPath(sim.Grid.FindPath(v.Position, threat.Position, 450));
                }
                StepAlongPath(sim, v, dt * 1.25f);
            }
        }

        private bool TryStartEating(WorldSimulation sim, VillagerEntity v)
        {
            // Prefer hot Meals first, then Rice, then RawFood
            ResourceType? food = null;
            float restore = 52f;
            float happyBoost = 0f;

            if (sim.Inventory.TryConsume(ResourceType.Meal, 1))
            {
                food = ResourceType.Meal;
                restore = 72f;
                happyBoost = 8f;
            }
            else if (sim.Inventory.TryConsume(ResourceType.Rice, 1))
            {
                food = ResourceType.Rice;
                restore = 55f;
                happyBoost = 3f;
            }
            else if (sim.Inventory.TryConsume(ResourceType.RawFood, 1))
            {
                food = ResourceType.RawFood;
                restore = 46f;
            }

            if (!food.HasValue) return false;

            var eatSpot = sim.GetBuildingById(v.HomeBuildingId) ?? sim.FindNearestBuilding(v.Position, b => b.IsConstructed && (b.Type == BuildingType.Campfire || b.Type == BuildingType.VillageKitchen || b.Type == BuildingType.Storehouse));
            if (eatSpot != null && v.Position.DistanceTo(eatSpot.Position) > eatSpot.Definition.FootprintRadius + 3.5f)
            {
                // Refund until arrived? Easier: eat right after walking there — give partial nourishment now so they stay happy!
                NavigateTo(sim, v, eatSpot.GetEntryPoint());
            }

            v.State = VillagerState.Eating;
            v.StateTimer = 3.2f;
            v.Hunger = Math.Min(100f, v.Hunger + restore * 0.55f);
            v.Happiness = Math.Min(100f, v.Happiness + happyBoost);
            v.AddLog($"Dùng bữa ({ViLocalization.GetResourceName(food.Value)}).");
            return true;
        }

        private bool TryStartWarmingUp(WorldSimulation sim, VillagerEntity v)
        {
            var warmSpot = sim.GetBuildingById(v.HomeBuildingId)
                ?? sim.FindNearestBuilding(v.Position, b => b.IsConstructed && b.Definition.WarmthRadius > 0f);
            if (warmSpot == null) return false;

            if (v.Position.DistanceTo(warmSpot.Position) > warmSpot.Definition.FootprintRadius + 3.5f)
            {
                NavigateTo(sim, v, warmSpot.GetEntryPoint());
            }
            v.State = VillagerState.WarmingUp;
            v.StateTimer = 4.5f;
            v.AddLog($"Sưởi ấm bên {ViLocalization.GetBuildingName(warmSpot.Type)}.");
            return true;
        }

        private void StartSleepingRoutine(WorldSimulation sim, VillagerEntity v)
        {
            var home = sim.GetBuildingById(v.HomeBuildingId)
                ?? sim.FindNearestBuilding(v.Position, b => b.IsConstructed && b.Type == BuildingType.Campfire);
            if (home != null && v.Position.DistanceTo(home.Position) > home.Definition.FootprintRadius + 2.8f)
            {
                NavigateTo(sim, v, home.GetEntryPoint());
                v.State = VillagerState.Moving;
                return;
            }
            v.State = VillagerState.Sleeping;
            v.StateTimer = 10f;
            v.AddLog(v.HomeBuildingId != -1 ? "Về nhà nghỉ ngơi ban đêm." : "Ngủ tạm bên ánh Bếp Lửa.");
        }

        private void StartEveningSocialRoutine(WorldSimulation sim, VillagerEntity v)
        {
            // Prefer TeaHouse -> CommunalHouse -> VillageWell -> Campfire
            BuildingInstance hub =
                sim.FindNearestBuilding(v.Position, b => b.IsConstructed && b.Type == BuildingType.TeaHouse) ??
                sim.FindNearestBuilding(v.Position, b => b.IsConstructed && b.Type == BuildingType.CommunalHouse) ??
                sim.FindNearestBuilding(v.Position, b => b.IsConstructed && b.Type == BuildingType.VillageWell) ??
                sim.FindNearestBuilding(v.Position, b => b.IsConstructed && b.Type == BuildingType.Campfire);

            if (hub == null)
            {
                v.State = VillagerState.Idle;
                v.StateTimer = 4f;
                return;
            }

            float angle = (v.Id * 1.618f) % (float)(Math.PI * 2.0);
            float ringR = hub.Definition.FootprintRadius + 1.8f;
            var seat = new Vec2f(hub.X + (float)Math.Cos(angle) * ringR, hub.Z + (float)Math.Sin(angle) * ringR);

            if (v.Position.DistanceTo(seat) > 2.2f)
            {
                NavigateTo(sim, v, seat);
                v.State = VillagerState.Moving;
                return;
            }

            FaceTowards(v, hub.Position);
            v.State = VillagerState.Socializing;
            v.StateTimer = 9f;
            if (hub.Type == BuildingType.TeaHouse && sim.Inventory.TryConsume(ResourceType.TeaAle, 1))
            {
                v.Happiness = Math.Min(100f, v.Happiness + 10f);
                v.AddLog("Thưởng trà & trò chuyện vui vẻ tại Quán Trà buổi tối.");
            }
            else
            {
                v.AddLog($"Quây quần trò chuyện buổi tối bên {ViLocalization.GetBuildingName(hub.Type)}.");
            }
        }

        private void DecideLaborerTask(WorldSimulation sim, VillagerEntity v)
        {
            // Priority 1: Haul missing materials or build any active construction/upgrade site!
            BuildingInstance site = FindPendingConstructionSite(sim, v.Position);
            if (site != null)
            {
                v.TargetBuildingId = site.Id;

                if (!site.AllMaterialsDelivered)
                {
                    // Pick a needed material currently available in village stock
                    for (int m = 0; m < site.Materials.Count; m++)
                    {
                        var req = site.Materials[m];
                        if (req.Remaining <= 0) continue;
                        int carry = Math.Min(req.Remaining, 3);
                        if (sim.Inventory.TryConsume(req.Type, carry))
                        {
                            v.IsCarrying = true;
                            v.CarriedResource = req.Type;
                            v.CarriedAmount = carry;
                            v.State = VillagerState.HaulingToSite;
                            NavigateTo(sim, v, site.GetEntryPoint());
                            v.AddLog($"Khuân {carry} {ViLocalization.GetResourceName(req.Type)} đến công trường {ViLocalization.GetBuildingName(site.Type)}.");
                            return;
                        }
                    }
                }
                else
                {
                    if (v.Position.DistanceTo(site.Position) > site.Definition.FootprintRadius + 2.6f)
                    {
                        NavigateTo(sim, v, site.GetEntryPoint());
                        v.State = VillagerState.Moving;
                        return;
                    }
                    FaceTowards(v, site.Position);
                    v.State = VillagerState.Building;
                    v.StateTimer = 6f;
                    v.AddLog($"Đang đóng khung dựng {ViLocalization.GetBuildingName(site.Type)}.");
                    return;
                }
            }

            // Priority 2: Light gathering (pick nearby Timber/Bamboo/Berries if village is low)
            WorldNodeType gatherType = sim.Inventory.TotalFood < 25
                ? WorldNodeType.BerryBush
                : (sim.Inventory.Get(ResourceType.Bamboo) < sim.Inventory.Get(ResourceType.Log)
                    ? WorldNodeType.BambooGrove
                    : WorldNodeType.TimberTree);

            var node = sim.Grid.FindNearestNode(v.Position.X, v.Position.Z, gatherType, 45f);
            if (node != null)
            {
                v.TargetNodeId = node.Id;
                var nodePos = new Vec2f(node.X, node.Z);
                if (v.Position.DistanceTo(nodePos) > 2.6f)
                {
                    NavigateTo(sim, v, nodePos);
                    v.State = VillagerState.Moving;
                    return;
                }
                FaceTowards(v, nodePos);
                v.State = VillagerState.Working;
                v.StateTimer = 5.5f;
                v.AddLog("Phụ giúp thu gom nguyên liệu quanh bìa làng.");
                return;
            }

            WanderNearHomeOrSocial(sim, v, "Dạo quanh làng xem xét việc cần giúp.");
        }

        private void DecideAssignedWorkerTask(WorldSimulation sim, VillagerEntity v)
        {
            var work = sim.GetBuildingById(v.JobBuildingId);
            if (work == null || !work.IsConstructed)
            {
                v.JobBuildingId = -1;
                v.Job = JobType.Laborer;
                return;
            }

            v.TargetBuildingId = work.Id;

            // Rice Paddy seasonal farming logic!
            if (work.Definition.IsFarm)
            {
                var season = sim.Time.CurrentSeason;
                if (season == Season.Winter)
                {
                    // Farmers help as temporary laborers in Winter (very Banished / Manor Lords!)
                    DecideLaborerTask(sim, v);
                    return;
                }

                Vec2f fieldSpot = new Vec2f(
                    work.X + ((v.Id % 3) - 1) * 1.8f,
                    work.Z + (((v.Id / 3) % 3) - 1) * 1.8f);

                if (v.Position.DistanceTo(fieldSpot) > 2.4f)
                {
                    NavigateTo(sim, v, fieldSpot);
                    v.State = VillagerState.Moving;
                    return;
                }

                v.State = VillagerState.Working;
                v.StateTimer = 6.5f;
                v.AddLog(work.CropGrowth >= 0.95f ? "Gặt lúa chín vàng trên đồng." : "Cấy và chăm sóc ruộng lúa nước.");
                return;
            }

            // Watchtower guard stays posted at tower
            if (work.Definition.IsDefenseTower)
            {
                if (v.Position.DistanceTo(work.Position) > work.Definition.FootprintRadius + 1.8f)
                {
                    NavigateTo(sim, v, work.GetEntryPoint());
                    v.State = VillagerState.Moving;
                    return;
                }
                v.State = VillagerState.Working;
                v.StateTimer = 8f;
                return;
            }

            // Gathering workplaces (Woodcutter / Forager / Quarry) visit nearby resource nodes organically!
            if (work.Type == BuildingType.WoodcutterCamp || work.Type == BuildingType.ForagerHut || work.Type == BuildingType.StoneQuarry)
            {
                if (!v.IsCarrying)
                {
                    WorldNodeType targetNodeType = work.Type switch
                    {
                        BuildingType.WoodcutterCamp => sim.Rng.NextDouble() < 0.52 ? WorldNodeType.TimberTree : WorldNodeType.BambooGrove,
                        BuildingType.ForagerHut => WorldNodeType.BerryBush,
                        _ => sim.Rng.NextDouble() < 0.72 ? WorldNodeType.StoneBoulder : WorldNodeType.IronVein
                    };

                    var node = sim.Grid.FindNearestNode(work.X, work.Z, targetNodeType, 50f);
                    if (node != null)
                    {
                        v.TargetNodeId = node.Id;
                        var nPos = new Vec2f(node.X, node.Z);
                        if (v.Position.DistanceTo(nPos) > 2.5f)
                        {
                            NavigateTo(sim, v, nPos);
                            v.State = VillagerState.Moving;
                            return;
                        }
                        FaceTowards(v, nPos);
                        v.State = VillagerState.Working;
                        v.StateTimer = 5.5f;
                        v.AddLog($"Khai thác nguyên liệu cho {ViLocalization.GetBuildingName(work.Type)}.");
                        return;
                    }
                }
                else
                {
                    // Return carried resource to workplace or nearest storehouse
                    var drop = sim.FindNearestBuilding(v.Position, b => b.IsConstructed && (b.Type == BuildingType.Storehouse || b.Type == BuildingType.Campfire)) ?? work;
                    if (v.Position.DistanceTo(drop.Position) > drop.Definition.FootprintRadius + 2.4f)
                    {
                        NavigateTo(sim, v, drop.GetEntryPoint());
                        v.State = VillagerState.Moving;
                        return;
                    }
                    sim.Inventory.Add(v.CarriedResource, v.CarriedAmount);
                    v.IsCarrying = false;
                    v.CarriedAmount = 0;
                    v.State = VillagerState.Idle;
                    v.StateTimer = 0.6f;
                    return;
                }
            }

            // Standard workshop / Fishing dock: walk to workplace and run production cycle
            if (v.Position.DistanceTo(work.Position) > work.Definition.FootprintRadius + 2.4f)
            {
                NavigateTo(sim, v, work.GetEntryPoint());
                v.State = VillagerState.Moving;
                return;
            }

            FaceTowards(v, work.Position);
            v.State = VillagerState.Working;
            v.StateTimer = 6.5f;
            v.AddLog($"Làm việc tại {ViLocalization.GetBuildingName(work.Type)}.");
        }

        private void PerformConstructionTick(WorldSimulation sim, VillagerEntity v, float dt)
        {
            var site = sim.GetBuildingById(v.TargetBuildingId);
            if (site == null || (site.IsConstructed && !site.IsUpgrading))
            {
                v.State = VillagerState.Idle;
                v.StateTimer = 0f;
                return;
            }

            float toolBonus = v.HasTools ? 1.38f : 1.0f;
            float moodBonus = 0.75f + 0.35f * (v.Happiness / 100f);
            site.BuildWorkDone += dt * toolBonus * moodBonus;

            if (site.BuildWorkDone >= site.BuildWorkRequired)
            {
                sim.Economy.CompleteConstructionOrUpgrade(sim, site);
                v.State = VillagerState.Idle;
                v.StateTimer = 0f;
                v.TargetBuildingId = -1;
            }
        }

        private void PerformWorkplaceTick(WorldSimulation sim, VillagerEntity v, float dt)
        {
            float efficiency = (v.HasTools ? 1.4f : 1.0f) * (0.72f + 0.38f * (v.Happiness / 100f));

            // Loose laborer gathering from node
            if (v.Job == JobType.Laborer)
            {
                if (v.StateTimer <= 0f)
                {
                    var node = FindNodeById(sim, v.TargetNodeId);
                    if (node != null && !node.IsDepleted)
                    {
                        node.RemainingAmount = Math.Max(0, node.RemainingAmount - 2);
                        ResourceType yielded = node.Type switch
                        {
                            WorldNodeType.TimberTree => ResourceType.Log,
                            WorldNodeType.BambooGrove => ResourceType.Bamboo,
                            WorldNodeType.BerryBush => ResourceType.RawFood,
                            WorldNodeType.StoneBoulder => ResourceType.Stone,
                            _ => ResourceType.Iron
                        };
                        sim.Inventory.Add(yielded, 2);
                        sim.NotifySfx(node.Type == WorldNodeType.TimberTree || node.Type == WorldNodeType.BambooGrove ? "chop" : "gather");
                    }
                    v.TargetNodeId = -1;
                    v.State = VillagerState.Idle;
                }
                return;
            }

            var work = sim.GetBuildingById(v.JobBuildingId);
            if (work == null || !work.IsConstructed)
            {
                v.State = VillagerState.Idle;
                v.StateTimer = 0f;
                return;
            }

            // Rice Paddy farming actions
            if (work.Definition.IsFarm)
            {
                if (!work.IsCropPlanted && (sim.Time.CurrentSeason == Season.Spring || sim.Time.CurrentSeason == Season.Summer))
                {
                    work.IsCropPlanted = true;
                    work.CropGrowth = 0.08f;
                }
                else if (work.IsCropPlanted && work.CropGrowth >= 0.92f)
                {
                    if (v.StateTimer <= 0f)
                    {
                        int yield = (int)Math.Round((14 + 14 * work.LocalSoilFertility) * efficiency);
                        sim.Inventory.Add(ResourceType.Paddy, yield);
                        work.CropGrowth = 0f;
                        work.IsCropPlanted = sim.Time.CurrentSeason == Season.Spring;
                        work.LocalSoilFertility = Math.Max(0.30f, work.LocalSoilFertility - 0.10f);
                        v.AddLog($"Thu hoạch {yield} lúa thóc vàng ươm!");
                        sim.NotifySfx("harvest");
                        v.State = VillagerState.Idle;
                    }
                }
                else if (work.IsCropPlanted)
                {
                    // Tending boosts crop growth smoothly
                    work.CropGrowth = Math.Min(1f, work.CropGrowth + dt * 0.008f * efficiency);
                }
                return;
            }

            // Node-gathering jobs pick up visual bundle & haul back to storehouse
            if (work.Type == BuildingType.WoodcutterCamp || work.Type == BuildingType.ForagerHut || work.Type == BuildingType.StoneQuarry)
            {
                if (v.StateTimer <= 0f)
                {
                    var node = FindNodeById(sim, v.TargetNodeId);
                    if (node != null && !node.IsDepleted)
                    {
                        int take = Math.Min(node.RemainingAmount, (int)Math.Ceiling(3 * efficiency));
                        node.RemainingAmount -= take;
                        ResourceType res = node.Type switch
                        {
                            WorldNodeType.TimberTree => ResourceType.Log,
                            WorldNodeType.BambooGrove => ResourceType.Bamboo,
                            WorldNodeType.BerryBush => ResourceType.RawFood,
                            WorldNodeType.StoneBoulder => ResourceType.Stone,
                            _ => ResourceType.Iron
                        };
                        v.IsCarrying = true;
                        v.CarriedResource = res;
                        v.CarriedAmount = take;
                        sim.NotifySfx(node.Type == WorldNodeType.TimberTree ? "chop" : "gather");
                    }
                    else
                    {
                        // Fallback workshop production even if local cluster regrowing
                        var outs = work.Definition.RecipeOutputs;
                        if (outs != null && outs.Length > 0)
                        {
                            v.IsCarrying = true;
                            v.CarriedResource = outs[0].Type;
                            v.CarriedAmount = outs[0].Amount;
                        }
                    }
                    v.TargetNodeId = -1;
                    v.State = VillagerState.Idle;
                }
                return;
            }

            // Processing workshops (Sawmill, FirewoodYard, RiceMill, VillageKitchen, TeaHouse, Blacksmith, Tailor, FishingDock)
            var def = work.Definition;
            if (def.RecipeOutputs == null || def.RecipeOutputs.Length == 0 || def.ProductionCycleSeconds <= 0f)
                return;

            float winterFishPenalty = (work.Type == BuildingType.FishingDock && sim.Time.CurrentSeason == Season.Winter) ? 0.65f : 1.0f;
            work.ProductionProgress += dt * efficiency * winterFishPenalty;
            if (work.ProductionProgress >= def.ProductionCycleSeconds)
            {
                if (def.RecipeInputs == null || sim.Inventory.HasAll(def.RecipeInputs))
                {
                    sim.Inventory.TryConsumeAll(def.RecipeInputs);
                    for (int k = 0; k < def.RecipeOutputs.Length; k++)
                        sim.Inventory.Add(def.RecipeOutputs[k].Type, def.RecipeOutputs[k].Amount);
                    work.ProductionProgress = 0f;
                    sim.NotifySfx("craft");
                }
                else
                {
                    // Wait smoothly for inputs without losing progress
                    work.ProductionProgress = def.ProductionCycleSeconds * 0.9f;
                }
            }
        }

        private bool StepAlongPath(WorldSimulation sim, VillagerEntity v, float dt)
        {
            if (v.Path == null || v.PathIndex >= v.Path.Count)
                return false;

            Vec2f target = v.Path[v.PathIndex];
            float dx = target.X - v.X;
            float dz = target.Z - v.Z;
            float dist = (float)Math.Sqrt(dx * dx + dz * dz);

            float speedMult = sim.Grid.GetMovementSpeedMultiplier(v.X, v.Z);
            if (v.IsCarrying) speedMult *= 0.88f;
            float step = BaseWalkSpeed * speedMult * dt;

            if (dist <= step + 0.05f)
            {
                v.X = target.X;
                v.Z = target.Z;
                v.PathIndex++;
            }
            else
            {
                v.X += (dx / dist) * step;
                v.Z += (dz / dist) * step;
                v.FacingY = (float)(Math.Atan2(dx, dz) * 180.0 / Math.PI);
            }

            // Organic Desire Path wear! Every ~1.6m walked wears a subtle trail into the grass
            v.FootstepAccum += step;
            if (v.FootstepAccum >= 1.55f)
            {
                v.FootstepAccum = 0f;
                sim.Grid.AddFootstepWear(v.X, v.Z, v.IsCarrying ? 0.042f : 0.026f);
            }

            return v.PathIndex < v.Path.Count;
        }

        private void DeliverMaterialToSite(WorldSimulation sim, BuildingInstance site, VillagerEntity v)
        {
            for (int i = 0; i < site.Materials.Count; i++)
            {
                var req = site.Materials[i];
                if (req.Type == v.CarriedResource && req.Remaining > 0)
                {
                    int apply = Math.Min(req.Remaining, v.CarriedAmount);
                    req.Delivered += apply;
                    v.CarriedAmount -= apply;
                    break;
                }
            }
            if (v.CarriedAmount > 0)
                sim.InventoryAddOverflow(site, v);
            v.IsCarrying = false;
            v.CarriedAmount = 0;
        }

        private void NavigateTo(WorldSimulation sim, VillagerEntity v, Vec2f goal)
        {
            v.MoveTarget = goal;
            v.SetPath(sim.Grid.FindPath(v.Position, goal, 750));
        }

        private void WanderNearHomeOrSocial(WorldSimulation sim, VillagerEntity v, string log)
        {
            var anchor = sim.GetBuildingById(v.HomeBuildingId)
                ?? sim.FindNearestBuilding(v.Position, b => b.IsConstructed && b.Definition.IsSocialHub);
            float cx = anchor != null ? anchor.X : WorldGrid.WorldSize * 0.5f;
            float cz = anchor != null ? anchor.Z : WorldGrid.WorldSize * 0.5f;
            float a = (float)(sim.Rng.NextDouble() * Math.PI * 2.0);
            float r = 3.5f + (float)sim.Rng.NextDouble() * 6.5f;
            var dest = new Vec2f(
                Clamp(cx + (float)Math.Cos(a) * r, 8f, WorldGrid.WorldSize - 8f),
                Clamp(cz + (float)Math.Sin(a) * r, 8f, WorldGrid.WorldSize - 8f));
            if (!sim.Grid.IsWaterAtWorld(dest.X, dest.Z))
                NavigateTo(sim, v, dest);
            v.State = VillagerState.Idle;
            v.StateTimer = 4f + (float)sim.Rng.NextDouble() * 4f;
            v.AddLog(log);
        }

        private BuildingInstance FindPendingConstructionSite(WorldSimulation sim, Vec2f pos)
        {
            BuildingInstance best = null;
            float bestSq = float.MaxValue;
            for (int i = 0; i < sim.Buildings.Count; i++)
            {
                var b = sim.Buildings[i];
                if (b.IsConstructed && !b.IsUpgrading) continue;

                // Can either build (all materials ready) or haul a material currently in stock
                bool actionable = b.AllMaterialsDelivered;
                if (!actionable)
                {
                    for (int m = 0; m < b.Materials.Count; m++)
                    {
                        if (b.Materials[m].Remaining > 0 && sim.Inventory.Has(b.Materials[m].Type, 1))
                        {
                            actionable = true;
                            break;
                        }
                    }
                }
                if (!actionable) continue;

                float dSq = pos.SqrDistanceTo(b.Position);
                if (dSq < bestSq)
                {
                    bestSq = dSq;
                    best = b;
                }
            }
            return best;
        }

        private bool IsNearWarmBuilding(WorldSimulation sim, Vec2f pos)
        {
            for (int i = 0; i < sim.Buildings.Count; i++)
            {
                var b = sim.Buildings[i];
                if (!b.IsConstructed || b.Definition.WarmthRadius <= 0f || b.FirewoodFuel <= 0.1f) continue;
                float r = b.Definition.WarmthRadius;
                if (pos.SqrDistanceTo(b.Position) <= r * r)
                    return true;
            }
            return false;
        }

        private float SampleHappinessAura(WorldSimulation sim, Vec2f pos)
        {
            float sum = 0f;
            for (int i = 0; i < sim.Buildings.Count; i++)
            {
                var b = sim.Buildings[i];
                if (!b.IsConstructed || b.Definition.HappinessAura <= 0f) continue;
                float r = b.Definition.HappinessRadius;
                if (pos.SqrDistanceTo(b.Position) <= r * r)
                    sum += b.Definition.HappinessAura;
            }
            return Math.Min(30f, sum);
        }

        private static WorldResourceNode FindNodeById(WorldSimulation sim, int id)
        {
            for (int i = 0; i < sim.Grid.ResourceNodes.Count; i++)
                if (sim.Grid.ResourceNodes[i].Id == id) return sim.Grid.ResourceNodes[i];
            return null;
        }

        private static void FaceTowards(VillagerEntity v, Vec2f target)
        {
            float dx = target.X - v.X;
            float dz = target.Z - v.Z;
            if (dx * dx + dz * dz > 0.001f)
                v.FacingY = (float)(Math.Atan2(dx, dz) * 180.0 / Math.PI);
        }

        private static float Clamp(float v, float min, float max) => v < min ? min : (v > max ? max : v);
    }

    internal static class VillagerSiteOverflowHelper
    {
        public static void InventoryAddOverflow(this WorldSimulation sim, BuildingInstance _, VillagerEntity v)
        {
            if (v.CarriedAmount > 0)
                sim.Inventory.AddUnclamped(v.CarriedResource, v.CarriedAmount);
        }
    }
}
