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

        private struct PathRequest
        {
            public Vec2f Goal;
            public int MaxIterations;
        }

        private readonly Queue<int> _pendingPathOrder = new Queue<int>();
        private readonly Dictionary<int, PathRequest> _pendingPathRequests = new Dictionary<int, PathRequest>();

        /// <summary>
        /// Maximum A* pathfinding computations executed per VillagerAI.Tick to keep 200+ villagers smooth.
        /// </summary>
        public int MaxPathComputationsPerTick { get; set; } = 10;

        public int PendingPathRequestsCount => _pendingPathRequests.Count;
        public int LastTickPathComputations { get; private set; }

        public void ClearPendingPathRequests(WorldSimulation sim = null)
        {
            _pendingPathOrder.Clear();
            _pendingPathRequests.Clear();
            LastTickPathComputations = 0;
            if (sim != null)
            {
                for (int i = 0; i < sim.Villagers.Count; i++)
                    sim.Villagers[i].HasPendingPathRequest = false;
            }
        }

        public void Tick(WorldSimulation sim, float dt)
        {
            if (sim == null || dt <= 0f) return;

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

            ProcessPendingPathRequests(sim);
        }

        private void ProcessPendingPathRequests(WorldSimulation sim)
        {
            int budget = Math.Max(1, MaxPathComputationsPerTick);
            int computed = 0;
            while (computed < budget && _pendingPathOrder.Count > 0)
            {
                int vid = _pendingPathOrder.Dequeue();
                if (!_pendingPathRequests.TryGetValue(vid, out var req))
                    continue;
                _pendingPathRequests.Remove(vid);

                var v = sim.GetVillagerById(vid);
                if (v == null) continue;

                var path = sim.Grid.FindPath(v.Position, req.Goal, req.MaxIterations);
                v.SetPath(path);
                v.HasPendingPathRequest = false;
                computed++;
            }

            LastTickPathComputations = computed;
        }

        public void CancelPathRequest(VillagerEntity v)
        {
            if (v == null) return;
            v.HasPendingPathRequest = false;
            _pendingPathRequests.Remove(v.Id);
        }

        private void UpdateNeeds(WorldSimulation sim, VillagerEntity v, float dt, bool isWinterCold)
        {
            // Gentle cozy decay rates (never punishingly lethal; cozy floors Hunger >= 10, Warmth >= 15)
            float hungerRate = v.State == VillagerState.Sleeping ? 0.12f : 0.26f;
            v.Hunger = Clamp(v.Hunger - dt * hungerRate, 10f, 100f);

            float restRate = v.State == VillagerState.Sleeping ? -3.4f : (v.State == VillagerState.Working || v.State == VillagerState.Building ? 0.32f : 0.16f);
            v.Rest = Clamp(v.Rest - dt * restRate, 10f, 100f);

            bool nearWarmth = IsNearWarmBuilding(sim, v.Position);
            if (nearWarmth || v.State == VillagerState.Sleeping)
            {
                v.Warmth = Clamp(v.Warmth + dt * 3.4f, 15f, 100f);
            }
            else if (isWinterCold)
            {
                float coldRate = v.HasWarmCoat ? 0.20f : 0.56f;
                v.Warmth = Clamp(v.Warmth - dt * coldRate, 15f, 100f);
            }
            else
            {
                v.Warmth = Clamp(v.Warmth + dt * 0.7f, 15f, 100f);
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
            if (!v.HasTools && !v.IsChild && !v.IsElder && sim.Inventory.TryConsume(ResourceType.Tools, 1))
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
            if (v.HasPendingPathRequest && !_pendingPathRequests.ContainsKey(v.Id))
                v.HasPendingPathRequest = false;

            // 0. Optional Militia Rally (only working-age adults >= 16 and not elders)
            if (sim.Defense.MilitiaRallied && sim.Threats.Count > 0 && v.Age >= 16 && !v.IsElder)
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

            // 1b. Wait calmly if an A* path calculation is already queued in the time-sliced queue
            if (v.HasPendingPathRequest)
                return;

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
                    v.Hunger = Math.Min(100f, v.Hunger + dt * 24f);
                    return;
                }
                if (v.State == VillagerState.WarmingUp)
                {
                    v.Warmth = Math.Min(100f, v.Warmth + dt * 22f);
                    return;
                }
                if (v.State == VillagerState.Socializing)
                {
                    v.Happiness = Math.Min(100f, v.Happiness + dt * 2.5f);
                    if (v.IsElder)
                    {
                        v.Rest = Math.Min(100f, v.Rest + dt * 1.2f);
                        InspireNearbyVillagers(sim, v, dt);
                    }
                    else if (!isEvening && v.StateTimer > 2f)
                    {
                        v.StateTimer = 1f;
                    }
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
            if (v.State == VillagerState.HaulingToSite)
            {
                if (v.IsCarrying)
                {
                    var site = sim.GetBuildingById(v.TargetBuildingId);
                    float reach = site != null ? (site.Definition.IsBridge ? site.Definition.FootprintRadius + 4.2f : site.Definition.FootprintRadius + 3.2f) : 0f;
                    if (site != null && (!site.IsConstructed || site.IsUpgrading) && v.Position.DistanceTo(site.Position) <= reach)
                    {
                        DeliverMaterialToSite(sim, site, v);
                        if (site.AllMaterialsDelivered)
                        {
                            v.State = VillagerState.Building;
                            v.StateTimer = 6f;
                            v.AddLog($"Đang dựng {ViLocalization.GetBuildingName(site.Type)}.");
                            return;
                        }
                        v.State = VillagerState.Idle;
                        v.TargetBuildingId = -1;
                    }
                    else
                    {
                        // Return carried material safely to inventory if site vanished or completed
                        if (v.CarriedAmount > 0)
                            sim.Inventory.AddUnclamped(v.CarriedResource, v.CarriedAmount);
                        v.IsCarrying = false;
                        v.CarriedAmount = 0;
                        v.TargetBuildingId = -1;
                        v.State = VillagerState.Idle;
                    }
                }
                else
                {
                    v.TargetBuildingId = -1;
                    v.State = VillagerState.Idle;
                }
            }
            else if (v.IsCarrying && v.Job == JobType.Laborer)
            {
                // Guard against orphaned carried bundles on laborers after job reassignment/demolition
                if (v.CarriedAmount > 0)
                    sim.Inventory.AddUnclamped(v.CarriedResource, v.CarriedAmount);
                v.IsCarrying = false;
                v.CarriedAmount = 0;
            }

            // 4. Urgent physiological needs (Hunger / Winter Warmth)
            if (v.Hunger < 40f && TryStartEating(sim, v))
                return;

            if (isWinterCold && v.Warmth < 38f && TryStartWarmingUp(sim, v))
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

            // 7. Daytime routines by generation: Children play, Elders socialize & tell stories, Adults work!
            if (v.IsChild)
            {
                WanderNearHomeOrSocial(sim, v, "Chơi đùa quanh nhà & sân làng.");
                return;
            }

            if (v.IsElder)
            {
                StartElderDaytimeRoutine(sim, v);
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
                CancelPathRequest(v);
                FaceTowards(v, threat.Position);
                float dmg = (v.HasTools ? 18f : 12f) * dt;
                threat.Health -= dmg;
                v.AddLog("Cùng dân binh xua đuổi thú dữ/kẻ xấu khỏi làng!");
            }
            else
            {
                // Move briskly toward threat using the time-sliced path queue
                if (!v.HasPendingPathRequest && (v.Path.Count == 0 || v.PathIndex >= v.Path.Count || v.MoveTarget.DistanceTo(threat.Position) > 4.0f))
                {
                    NavigateTo(sim, v, threat.Position, 450);
                }
                if (v.Path != null && v.PathIndex < v.Path.Count)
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
            var home = sim.GetBuildingById(v.HomeBuildingId);
            var warmSpot = (home != null && home.IsConstructed && home.FirewoodFuel > 0.1f) ? home : null;
            warmSpot ??= sim.FindNearestBuilding(v.Position, b => b.IsConstructed && b.Definition.WarmthRadius > 0f && b.FirewoodFuel > 0.1f)
                ?? home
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
            if (sim.Grid.IsWaterAtWorld(seat.X, seat.Z))
                seat = hub.GetEntryPoint();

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

        private void StartElderDaytimeRoutine(WorldSimulation sim, VillagerEntity v)
        {
            // Elders stroll peacefully to CommunalHouse / TeaHouse / VillageWell / Campfire to rest & tell stories
            BuildingInstance hub =
                sim.FindNearestBuilding(v.Position, b => b.IsConstructed && b.Type == BuildingType.CommunalHouse) ??
                sim.FindNearestBuilding(v.Position, b => b.IsConstructed && b.Type == BuildingType.TeaHouse) ??
                sim.FindNearestBuilding(v.Position, b => b.IsConstructed && b.Type == BuildingType.VillageWell) ??
                sim.FindNearestBuilding(v.Position, b => b.IsConstructed && b.Type == BuildingType.Campfire) ??
                sim.GetBuildingById(v.HomeBuildingId);

            if (hub == null)
            {
                WanderNearHomeOrSocial(sim, v, "Ngồi kể chuyện xưa bên sân đình / quán trà.");
                return;
            }

            float angle = (v.Id * 2.13f) % (float)(Math.PI * 2.0);
            float ringR = hub.Definition.FootprintRadius + 1.8f;
            var seat = new Vec2f(hub.X + (float)Math.Cos(angle) * ringR, hub.Z + (float)Math.Sin(angle) * ringR);
            if (sim.Grid.IsWaterAtWorld(seat.X, seat.Z))
                seat = hub.GetEntryPoint();

            if (v.Position.DistanceTo(seat) > 2.4f)
            {
                NavigateTo(sim, v, seat);
                v.State = VillagerState.Moving;
                return;
            }

            FaceTowards(v, hub.Position);
            v.State = VillagerState.Socializing;
            v.StateTimer = 9f;
            v.AddLog("Ngồi kể chuyện xưa bên sân đình / quán trà.");
        }

        private void InspireNearbyVillagers(WorldSimulation sim, VillagerEntity elder, float dt)
        {
            const float auraRadiusSq = 144f; // 12m storytelling warmth
            for (int i = 0; i < sim.Villagers.Count; i++)
            {
                var other = sim.Villagers[i];
                if (other.Id == elder.Id) continue;
                if (elder.Position.SqrDistanceTo(other.Position) <= auraRadiusSq)
                    other.Happiness = Math.Min(100f, other.Happiness + dt * 0.7f);
            }
        }

        private void DecideLaborerTask(WorldSimulation sim, VillagerEntity v)
        {
            // Priority 1: Haul missing materials or build any active construction/upgrade site!
            BuildingInstance site = FindPendingConstructionSite(sim, v.Position);
            if (site != null)
            {
                v.TargetBuildingId = site.Id;
                Vec2f approach = GetBuildingApproachPoint(sim, site, v.Position);

                if (!site.AllMaterialsDelivered && site.Materials != null)
                {
                    // Pick a needed material currently available in village stock
                    for (int m = 0; m < site.Materials.Count; m++)
                    {
                        var req = site.Materials[m];
                        if (req.Remaining <= 0) continue;
                        int stock = sim.Inventory.Get(req.Type);
                        int carry = Math.Min(Math.Min(req.Remaining, 3), stock);
                        if (carry > 0 && sim.Inventory.TryConsume(req.Type, carry))
                        {
                            v.IsCarrying = true;
                            v.CarriedResource = req.Type;
                            v.CarriedAmount = carry;
                            v.State = VillagerState.HaulingToSite;
                            NavigateTo(sim, v, approach);
                            v.AddLog($"Khuân {carry} {ViLocalization.GetResourceName(req.Type)} đến công trường {ViLocalization.GetBuildingName(site.Type)}.");
                            return;
                        }
                    }
                }
                else
                {
                    float buildReach = site.Definition.IsBridge ? site.Definition.FootprintRadius + 4.0f : site.Definition.FootprintRadius + 2.6f;
                    if (v.Position.DistanceTo(site.Position) > buildReach)
                    {
                        NavigateTo(sim, v, approach);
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
                    bool isBulkMaterial = v.CarriedResource == ResourceType.Log || v.CarriedResource == ResourceType.Bamboo || v.CarriedResource == ResourceType.Stone || v.CarriedResource == ResourceType.Iron;
                    bool reservePantry = isBulkMaterial
                        && sim.Inventory.TotalItems >= sim.Inventory.StorageCapacity - 28
                        && (sim.Inventory.TotalFood < 40 || sim.Inventory.Get(ResourceType.Firewood) < 28);
                    if (!reservePantry)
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
            if (site == null || (site.IsConstructed && !site.IsUpgrading) || !site.AllMaterialsDelivered)
            {
                v.State = VillagerState.Idle;
                v.StateTimer = 0f;
                v.TargetBuildingId = -1;
                return;
            }

            float toolBonus = v.HasTools ? 1.38f : 1.0f;
            float moodBonus = 0.75f + 0.35f * (v.Happiness / 100f);
            site.BuildWorkDone += dt * toolBonus * moodBonus;

            if (site.BuildWorkRequired <= 0f || site.BuildWorkDone >= site.BuildWorkRequired)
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
                        float autumnBonus = sim.Time.CurrentSeason == Season.Autumn ? 1.25f : 1.0f;
                        float buffaloYieldBonus = sim.IsFarmAssistedByBuffalo(work.Id) ? 1.35f : 1.0f;
                        int yield = (int)Math.Round((18 + 16 * work.LocalSoilFertility) * autumnBonus * buffaloYieldBonus * efficiency);
                        sim.Inventory.Add(ResourceType.Paddy, yield);
                        work.CropGrowth = 0f;
                        work.IsCropPlanted = sim.Time.CurrentSeason == Season.Spring;
                        work.LocalSoilFertility = Math.Max(0.30f, work.LocalSoilFertility - 0.10f);
                        v.AddLog(buffaloYieldBonus > 1.01f
                            ? $"Cùng trâu cày thu hoạch {yield} lúa thóc vàng ươm (+35%)!"
                            : $"Thu hoạch {yield} lúa thóc vàng ươm!");
                        sim.NotifySfx("harvest");
                        v.State = VillagerState.Idle;
                    }
                }
                else if (work.IsCropPlanted)
                {
                    // Tending boosts crop growth smoothly (+20% when assisted by buffalo!)
                    float buffaloTendBonus = sim.IsFarmAssistedByBuffalo(work.Id) ? 1.20f : 1.0f;
                    work.CropGrowth = Math.Min(1f, work.CropGrowth + dt * 0.008f * efficiency * buffaloTendBonus);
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
                        int baseTake = work.Type == BuildingType.ForagerHut ? 4 : 3;
                        int take = Math.Min(node.RemainingAmount, (int)Math.Ceiling(baseTake * efficiency));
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

            float winterFishPenalty = (work.Type == BuildingType.FishingDock && sim.Time.CurrentSeason == Season.Winter) ? 0.75f : 1.0f;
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

            float speedMult = sim.Grid.GetMovementSpeedMultiplier(v.X, v.Z, sim.MudFactor);
            if (v.IsCarrying) speedMult *= 0.88f;
            float step = BaseWalkSpeed * speedMult * dt;

            if (dist <= step + 0.05f || dist <= 1e-5f)
            {
                v.X = Clamp(target.X, 2f, WorldGrid.WorldSize - 2f);
                v.Z = Clamp(target.Z, 2f, WorldGrid.WorldSize - 2f);
                v.PathIndex++;
            }
            else
            {
                v.X = Clamp(v.X + (dx / dist) * step, 2f, WorldGrid.WorldSize - 2f);
                v.Z = Clamp(v.Z + (dz / dist) * step, 2f, WorldGrid.WorldSize - 2f);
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
            if (site.Materials != null)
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
            }
            if (v.CarriedAmount > 0)
                sim.InventoryAddOverflow(site, v);
            v.IsCarrying = false;
            v.CarriedAmount = 0;
        }

        private void NavigateTo(WorldSimulation sim, VillagerEntity v, Vec2f goal, int maxIterations = 750)
        {
            v.MoveTarget = goal;
            v.ClearPath();
            v.HasPendingPathRequest = true;

            var req = new PathRequest
            {
                Goal = goal,
                MaxIterations = maxIterations
            };

            if (_pendingPathRequests.ContainsKey(v.Id))
            {
                _pendingPathRequests[v.Id] = req;
            }
            else
            {
                _pendingPathRequests[v.Id] = req;
                _pendingPathOrder.Enqueue(v.Id);
            }
        }

        private static Vec2f GetBuildingApproachPoint(WorldSimulation sim, BuildingInstance b, Vec2f fromPos)
        {
            if (!b.Definition.IsBridge)
                return b.GetEntryPoint();

            float rad = b.RotationY * (float)(Math.PI / 180.0);
            float sinR = (float)Math.Sin(rad);
            float cosR = (float)Math.Cos(rad);
            var endA = new Vec2f(b.X + sinR * 4.8f, b.Z + cosR * 4.8f);
            var endB = new Vec2f(b.X - sinR * 4.8f, b.Z - cosR * 4.8f);

            bool dryA = !sim.Grid.IsWaterAtWorld(endA.X, endA.Z);
            bool dryB = !sim.Grid.IsWaterAtWorld(endB.X, endB.Z);
            if (dryA && !dryB) return endA;
            if (dryB && !dryA) return endB;
            return fromPos.SqrDistanceTo(endA) <= fromPos.SqrDistanceTo(endB) ? endA : endB;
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
                if (!actionable && b.Materials != null)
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
