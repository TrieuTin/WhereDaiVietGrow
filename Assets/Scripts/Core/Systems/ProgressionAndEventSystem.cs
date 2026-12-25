using System;
using System.Collections.Generic;
using WhereKingdomsGrow.Core.Localization;
using WhereKingdomsGrow.Core.Model;

namespace WhereKingdomsGrow.Core.Systems
{
    public class ProgressionAndEventSystem
    {
        private float _checkTimer = 4f;
        private float _eventCooldown = 55f;

        public void Tick(WorldSimulation sim, float dt)
        {
            if (sim.FestivalHappinessBoost > 0f)
                sim.FestivalHappinessBoost = Math.Max(0f, sim.FestivalHappinessBoost - dt);

            if (sim.ActiveEvent != null && !sim.ActiveEvent.IsResolved)
            {
                sim.ActiveEvent.RemainingSeconds -= dt;
                if (sim.ActiveEvent.RemainingSeconds <= 0f)
                {
                    sim.ActiveEvent.IsResolved = true;
                    sim.ActiveEvent = null;
                }
            }

            _checkTimer -= dt;
            if (_checkTimer <= 0f)
            {
                _checkTimer = 4.0f;
                EvaluateVillageTier(sim);
            }

            _eventCooldown -= dt;
            if (_eventCooldown <= 0f && sim.ActiveEvent == null)
            {
                _eventCooldown = 75f + (float)sim.Rng.NextDouble() * 45f;
                TrySpawnSeasonalEvent(sim);
            }
        }

        public void OnNewSeason(WorldSimulation sim, Season newSeason, int year)
        {
            // 1. Age villagers once per year in Spring (coming-of-age at 14, graceful retirement at 60)
            if (newSeason == Season.Spring && year > 1)
            {
                for (int i = 0; i < sim.Villagers.Count; i++)
                {
                    var v = sim.Villagers[i];
                    v.Age++;
                    if (v.Age == 14)
                    {
                        v.AddLog("Trưởng thành tuổi 14, bắt đầu phụ giúp việc làng!");
                    }
                    else if (v.Age == 60)
                    {
                        RetireVillager(sim, v);
                    }
                }
            }

            SyncHouseResidents(sim);

            // 2. Pair eligible single adults living in the same house
            PairEligibleCouples(sim);

            // 3. Partnered couples with open home capacity & happy village welcome newborn children
            int newborns = TryWelcomeNewbornChildren(sim);

            // 4. Natural cozy village migration when open housing remains & villagers are happy
            int cap = sim.GetTotalHousingCapacity();
            int pop = sim.Villagers.Count;
            float avgHappy = sim.GetAverageHappiness();
            int newcomers = 0;
            if (pop < cap && pop < 220 && avgHappy >= 55f)
            {
                newcomers = Math.Min(cap - pop, avgHappy >= 72f ? 2 : 1);
                for (int i = 0; i < newcomers; i++)
                    sim.SpawnNewVillager(isChild: sim.Rng.NextDouble() < 0.35);
            }

            if (newborns > 0 && newcomers > 0)
                sim.NotifyToast($"{ViLocalization.GetSeasonName(newSeason)} về — chào đón {newborns} em bé và {newcomers} nhân khẩu mới vào làng!");
            else if (newborns > 0)
                sim.NotifyToast($"{ViLocalization.GetSeasonName(newSeason)} về — làng hân hoan chào đón {newborns} em bé mới ra đời!");
            else if (newcomers > 0)
                sim.NotifyToast($"{ViLocalization.GetSeasonName(newSeason)} về — đón thêm {newcomers} nhân khẩu mới vào làng!");
            else
                sim.NotifyToast($"Chào đón {ViLocalization.GetSeasonName(newSeason)}, Năm {year}!");

            // Autumn Harvest Festival opportunity!
            if (newSeason == Season.Autumn && sim.ActiveEvent == null)
            {
                SpawnHarvestFestivalEvent(sim);
            }
        }

        private static void RetireVillager(WorldSimulation sim, VillagerEntity v)
        {
            if (v.JobBuildingId != -1)
            {
                var work = sim.GetBuildingById(v.JobBuildingId);
                if (work != null)
                    work.AssignedWorkerIds.Remove(v.Id);
            }
            if (v.IsCarrying && v.CarriedAmount > 0)
            {
                sim.Inventory.AddUnclamped(v.CarriedResource, v.CarriedAmount);
                v.IsCarrying = false;
                v.CarriedAmount = 0;
            }
            v.JobBuildingId = -1;
            v.TargetBuildingId = -1;
            v.Job = JobType.Laborer;
            v.IsMilitiaActive = false;
            v.State = VillagerState.Idle;
            v.StateTimer = 0f;
            v.AddLog("Bước sang tuổi 60, an nhàn nghỉ hưu bên sân đình & quán trà.");
        }

        private static void SyncHouseResidents(WorldSimulation sim)
        {
            for (int i = 0; i < sim.Buildings.Count; i++)
            {
                var b = sim.Buildings[i];
                for (int r = b.ResidentIds.Count - 1; r >= 0; r--)
                {
                    var rv = sim.GetVillagerById(b.ResidentIds[r]);
                    if (rv == null || rv.HomeBuildingId != b.Id)
                        b.ResidentIds.RemoveAt(r);
                }
            }

            for (int i = 0; i < sim.Villagers.Count; i++)
            {
                var v = sim.Villagers[i];
                if (v.HomeBuildingId == -1) continue;
                var home = sim.GetBuildingById(v.HomeBuildingId);
                if (home != null && !home.ResidentIds.Contains(v.Id))
                    home.ResidentIds.Add(v.Id);
            }
        }

        private static bool AreCloseRelatives(VillagerEntity a, VillagerEntity b)
        {
            if (a.ParentIdA == b.Id || a.ParentIdB == b.Id || b.ParentIdA == a.Id || b.ParentIdB == a.Id)
                return true;
            if (a.ParentIdA != -1 && (a.ParentIdA == b.ParentIdA || a.ParentIdA == b.ParentIdB))
                return true;
            if (a.ParentIdB != -1 && (a.ParentIdB == b.ParentIdA || a.ParentIdB == b.ParentIdB))
                return true;
            return false;
        }

        private static void PairEligibleCouples(WorldSimulation sim)
        {
            for (int i = 0; i < sim.Villagers.Count; i++)
            {
                var a = sim.Villagers[i];
                if (a.PartnerVillagerId != -1 && sim.GetVillagerById(a.PartnerVillagerId) == null)
                    a.PartnerVillagerId = -1;
                if (a.PartnerVillagerId != -1 || a.HomeBuildingId == -1 || a.Age < 18 || a.Age > 52)
                    continue;

                for (int j = i + 1; j < sim.Villagers.Count; j++)
                {
                    var b = sim.Villagers[j];
                    if (b.PartnerVillagerId != -1 && sim.GetVillagerById(b.PartnerVillagerId) == null)
                        b.PartnerVillagerId = -1;
                    if (b.PartnerVillagerId != -1 || b.HomeBuildingId != a.HomeBuildingId)
                        continue;
                    if (b.Age < 18 || b.Age > 52 || b.IsFemale == a.IsFemale)
                        continue;
                    if (AreCloseRelatives(a, b))
                        continue;

                    a.PartnerVillagerId = b.Id;
                    b.PartnerVillagerId = a.Id;
                    a.Happiness = Math.Min(100f, a.Happiness + 6f);
                    b.Happiness = Math.Min(100f, b.Happiness + 6f);
                    a.AddLog($"Nên duyên vợ chồng cùng {b.Name}.");
                    b.AddLog($"Nên duyên vợ chồng cùng {a.Name}.");
                    break;
                }
            }
        }

        private static int TryWelcomeNewbornChildren(WorldSimulation sim)
        {
            if (sim.Villagers.Count >= 220 || sim.GetAverageHappiness() < 60f)
                return 0;

            int newborns = 0;
            const int maxNewbornsPerSeason = 3;
            var visited = new HashSet<int>();
            int initialCount = sim.Villagers.Count;

            for (int i = 0; i < initialCount; i++)
            {
                if (newborns >= maxNewbornsPerSeason || sim.Villagers.Count >= 220)
                    break;

                var a = sim.Villagers[i];
                if (a.PartnerVillagerId == -1 || a.HomeBuildingId == -1 || visited.Contains(a.Id))
                    continue;

                var b = sim.GetVillagerById(a.PartnerVillagerId);
                if (b == null || b.PartnerVillagerId != a.Id || b.HomeBuildingId != a.HomeBuildingId)
                    continue;

                visited.Add(a.Id);
                visited.Add(b.Id);

                if (a.Age < 18 || a.Age > 52 || b.Age < 18 || b.Age > 52)
                    continue;

                var home = sim.GetBuildingById(a.HomeBuildingId);
                if (home == null || !home.IsConstructed || home.Definition.HousingCapacity <= 0)
                    continue;
                if (home.ResidentIds.Count >= home.Definition.HousingCapacity)
                    continue;

                var father = !a.IsFemale ? a : b;
                var mother = a.IsFemale ? a : b;
                string surname = !string.IsNullOrEmpty(father.FamilySurname) ? father.FamilySurname : mother.FamilySurname;
                bool isFemale = sim.Rng.Next(2) == 0;
                Vec2f spawn = home.GetEntryPoint();
                if (sim.Grid.IsWaterAtWorld(spawn.X, spawn.Z))
                    spawn = new Vec2f(home.X, home.Z);
                spawn = new Vec2f(
                    Math.Max(4f, Math.Min(WorldGrid.WorldSize - 4f, spawn.X)),
                    Math.Max(4f, Math.Min(WorldGrid.WorldSize - 4f, spawn.Z)));

                var child = new VillagerEntity
                {
                    Id = sim.AllocateId(),
                    IsFemale = isFemale,
                    FamilySurname = surname,
                    Name = ViLocalization.GenerateVillagerName(sim.Rng, isFemale, surname),
                    Age = 0,
                    ParentIdA = father.Id,
                    ParentIdB = mother.Id,
                    HomeBuildingId = home.Id,
                    X = spawn.X,
                    Z = spawn.Z,
                    Hunger = 92f,
                    Warmth = 95f,
                    Rest = 95f,
                    Happiness = 84f
                };
                child.AddLog($"Chào đời bình an trong gia đình họ {surname} tại {sim.VillageName}.");

                sim.Villagers.Add(child);
                home.ResidentIds.Add(child.Id);
                father.AddLog($"Chào đón con nhỏ {child.Name} ra đời!");
                mother.AddLog($"Chào đón con nhỏ {child.Name} ra đời!");
                newborns++;
            }

            return newborns;
        }

        public void EvaluateVillageTier(WorldSimulation sim)
        {
            int pop = sim.Villagers.Count;
            float happy = sim.GetAverageHappiness();
            int constructed = 0;
            bool hasCommunalHouse = false;
            for (int i = 0; i < sim.Buildings.Count; i++)
            {
                if (!sim.Buildings[i].IsConstructed) continue;
                constructed++;
                if (sim.Buildings[i].Type == BuildingType.CommunalHouse)
                    hasCommunalHouse = true;
            }

            VillageTier next = sim.CurrentTier;
            if (sim.CurrentTier == VillageTier.PioneerCamp && pop >= 8 && happy >= 52f && constructed >= 4)
                next = VillageTier.SmallHamlet;
            else if (sim.CurrentTier == VillageTier.SmallHamlet && pop >= 14 && happy >= 60f && constructed >= 8)
                next = VillageTier.AncientVillage;
            else if (sim.CurrentTier == VillageTier.AncientVillage && pop >= 22 && happy >= 66f && hasCommunalHouse)
                next = VillageTier.ProsperousTown;

            if (next != sim.CurrentTier)
            {
                sim.CurrentTier = next;
                sim.NotifyToast($"Làng đã thăng cấp lên {ViLocalization.GetTierName(next)}! Mở khóa công trình mới!");
                sim.NotifySfx("tier_up");
            }
        }

        public string GetNextTierRequirementText(WorldSimulation sim)
        {
            return sim.CurrentTier switch
            {
                VillageTier.PioneerCamp => "Mốc Xóm Nhỏ: 8 dân, 4 công trình, Hạnh phúc ≥ 52%",
                VillageTier.SmallHamlet => "Mốc Làng Cổ: 14 dân, 8 công trình, Hạnh phúc ≥ 60%",
                VillageTier.AncientVillage => "Mốc Trấn Thị: 22 dân, dựng Đình Làng, Hạnh phúc ≥ 66%",
                _ => "Trấn Thị phồn vinh — ngôi làng đã đạt đỉnh thịnh vượng!"
            };
        }

        private void TrySpawnSeasonalEvent(WorldSimulation sim)
        {
            double roll = sim.Rng.NextDouble();
            if (roll < 0.45)
            {
                SpawnMerchantEvent(sim);
            }
            else if (roll < 0.80)
            {
                SpawnMigrantEvent(sim);
            }
            else
            {
                SpawnHarvestFestivalEvent(sim);
            }
        }

        private void SpawnMerchantEvent(WorldSimulation sim)
        {
            // Offer cozy mutually beneficial trade
            ResourceType give = sim.Inventory.Get(ResourceType.Bamboo) >= 12
                ? ResourceType.Bamboo
                : (sim.Inventory.Get(ResourceType.Log) >= 12 ? ResourceType.Log : ResourceType.Paddy);
            int giveAmt = 10;

            ResourceType recv = sim.Time.CurrentSeason == Season.Autumn || sim.Time.CurrentSeason == Season.Winter
                ? ResourceType.Coat
                : (sim.Rng.NextDouble() < 0.5 ? ResourceType.Tools : ResourceType.Stone);
            int recvAmt = recv == ResourceType.Stone ? 12 : 4;

            sim.ActiveEvent = new VillageEvent
            {
                Id = sim.AllocateId(),
                Type = VillageEventType.MerchantVisit,
                Title = "Đoàn Thương Buôn Ghé Chợ Phiên",
                Description = $"Thương nhân đường xa ghé thăm {sim.VillageName}, muốn đổi {giveAmt} {ViLocalization.GetResourceName(give)} lấy {recvAmt} {ViLocalization.GetResourceName(recv)}.",
                RemainingSeconds = 55f,
                OfferGiveType = give,
                OfferGiveAmount = giveAmt,
                OfferReceiveType = recv,
                OfferReceiveAmount = recvAmt
            };
            sim.NotifySfx("event_chime");
        }

        private void SpawnMigrantEvent(WorldSimulation sim)
        {
            int count = 2 + sim.Rng.Next(2);
            sim.ActiveEvent = new VillageEvent
            {
                Id = sim.AllocateId(),
                Type = VillageEventType.MigrantArrival,
                Title = "Đoàn Người Di Cư Xin Tá Túc",
                Description = $"Một nhóm {count} người dân hiền lành nghe tiếng {sim.VillageName} bình yên, muốn xin ở lại cùng dựng xây quê mới.",
                RemainingSeconds = 55f,
                MigrantCount = count
            };
            sim.NotifySfx("event_chime");
        }

        private void SpawnHarvestFestivalEvent(WorldSimulation sim)
        {
            sim.ActiveEvent = new VillageEvent
            {
                Id = sim.AllocateId(),
                Type = VillageEventType.HarvestFestival,
                Title = "Đêm Hội Sân Đình",
                Description = $"Dân làng {sim.VillageName} mong muốn thắp đèn lồng, đánh trống múa hát bên sân đình (hoặc bếp lửa) để mừng mùa bình an (+14% Hạnh phúc cả ngày).",
                RemainingSeconds = 55f
            };
            sim.NotifySfx("event_chime");
        }

        public bool ResolveActiveEvent(WorldSimulation sim, bool accept)
        {
            var ev = sim.ActiveEvent;
            if (ev == null || ev.IsResolved) return false;

            if (accept)
            {
                switch (ev.Type)
                {
                    case VillageEventType.MerchantVisit:
                        if (!sim.Inventory.TryConsume(ev.OfferGiveType, ev.OfferGiveAmount))
                        {
                            sim.NotifyToast($"Chưa đủ {ev.OfferGiveAmount} {ViLocalization.GetResourceName(ev.OfferGiveType)} để trao đổi!");
                            return false;
                        }
                        sim.Inventory.Add(ev.OfferReceiveType, ev.OfferReceiveAmount);
                        sim.NotifyToast($"Trao đổi thành công! Nhận {ev.OfferReceiveAmount} {ViLocalization.GetResourceName(ev.OfferReceiveType)}.");
                        sim.NotifySfx("tier_up");
                        break;

                    case VillageEventType.MigrantArrival:
                        for (int i = 0; i < ev.MigrantCount; i++)
                            sim.SpawnNewVillager(isChild: false);
                        sim.Economy.AssignHomelessVillagers(sim);
                        sim.NotifyToast($"Chào đón {ev.MigrantCount} cư dân mới gia nhập {sim.VillageName}!");
                        sim.NotifySfx("tier_up");
                        break;

                    case VillageEventType.HarvestFestival:
                        sim.Inventory.TryConsume(ResourceType.Meal, 3);
                        sim.FestivalHappinessBoost = TimeAndSeasonSystem.RealSecondsPerGameDay;
                        for (int i = 0; i < sim.Villagers.Count; i++)
                        {
                            sim.Villagers[i].Happiness = Math.Min(100f, sim.Villagers[i].Happiness + 16f);
                            sim.Villagers[i].AddLog("Tham gia Đêm hội Sân đình rộn ràng tiếng trống & đèn lồng!");
                        }
                        sim.NotifyToast("Đêm hội Sân đình rực rỡ đèn lồng! Toàn làng hân hoan!");
                        sim.NotifySfx("tier_up");
                        break;
                }
            }
            else
            {
                sim.NotifyToast("Đã hẹn lại dịp sau.");
            }

            ev.IsResolved = true;
            sim.ActiveEvent = null;
            return true;
        }
    }
}
