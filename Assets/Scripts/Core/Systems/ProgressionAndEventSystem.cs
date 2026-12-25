using System;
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
            // Age villagers once per year in Spring
            if (newSeason == Season.Spring && year > 1)
            {
                for (int i = 0; i < sim.Villagers.Count; i++)
                    sim.Villagers[i].Age++;
            }

            // Natural cozy village growth when there is open housing & happy villagers
            int cap = sim.GetTotalHousingCapacity();
            int pop = sim.Villagers.Count;
            float avgHappy = sim.GetAverageHappiness();
            if (pop < cap && pop < 220 && avgHappy >= 55f)
            {
                int newcomers = Math.Min(cap - pop, avgHappy >= 72f ? 2 : 1);
                for (int i = 0; i < newcomers; i++)
                    sim.SpawnNewVillager(isChild: sim.Rng.NextDouble() < 0.35);

                sim.NotifyToast($"{ViLocalization.GetSeasonName(newSeason)} về — đón thêm {newcomers} nhân khẩu mới vào làng!");
            }
            else
            {
                sim.NotifyToast($"Chào đón {ViLocalization.GetSeasonName(newSeason)}, Năm {year}!");
            }

            // Autumn Harvest Festival opportunity!
            if (newSeason == Season.Autumn && sim.ActiveEvent == null)
            {
                SpawnHarvestFestivalEvent(sim);
            }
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
