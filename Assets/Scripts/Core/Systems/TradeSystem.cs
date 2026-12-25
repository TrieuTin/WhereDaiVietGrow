using System;
using System.Collections.Generic;
using WhereKingdomsGrow.Core.Localization;
using WhereKingdomsGrow.Core.Model;

namespace WhereKingdomsGrow.Core.Systems
{
    /// <summary>
    /// Active River Trade Boat & Market exchange system!
    /// Docks a merchant boat automatically on Spring/Autumn start or when NextBoatCountdown reaches 0
    /// whenever the village owns a constructed RiverTradeDock or VillageMarket.
    /// Pure C# (no UnityEngine dependency).
    /// </summary>
    public class TradeSystem
    {
        public const float DefaultDockDurationSeconds = 110f;
        public const float DefaultCooldownSeconds = 90f;

        public bool IsMerchantBoatDocked { get; set; }
        public float BoatTimeRemaining { get; set; }
        public float NextBoatCountdown { get; set; } = DefaultCooldownSeconds;
        public List<TradeOffer> CurrentOffers { get; } = new List<TradeOffer>();

        public void Reset()
        {
            IsMerchantBoatDocked = false;
            BoatTimeRemaining = 0f;
            NextBoatCountdown = DefaultCooldownSeconds;
            CurrentOffers.Clear();
        }

        public bool HasTradeBuilding(WorldSimulation sim)
        {
            if (sim == null) return false;
            for (int i = 0; i < sim.Buildings.Count; i++)
            {
                var b = sim.Buildings[i];
                if (!b.IsConstructed) continue;
                if (b.Definition.IsTradeDock || b.Type == BuildingType.VillageMarket)
                    return true;
            }
            return false;
        }

        public void OnNewSeason(WorldSimulation sim, Season season, int year)
        {
            if (sim == null) return;
            if ((season == Season.Spring || season == Season.Autumn) && HasTradeBuilding(sim) && !IsMerchantBoatDocked)
            {
                ForceDockMerchantBoat(sim);
            }
        }

        public void Tick(WorldSimulation sim, float dt)
        {
            if (sim == null || dt <= 0f) return;

            if (IsMerchantBoatDocked)
            {
                BoatTimeRemaining -= dt;
                if (BoatTimeRemaining <= 0f)
                {
                    UndockMerchantBoat(sim, "Thương thuyền đã nhổ neo rời bến. Hẹn gặp lại chuyến tới!");
                }
            }
            else if (HasTradeBuilding(sim))
            {
                NextBoatCountdown -= dt;
                if (NextBoatCountdown <= 0f)
                {
                    ForceDockMerchantBoat(sim);
                }
            }
        }

        public void UndockMerchantBoat(WorldSimulation sim, string reasonToast = null)
        {
            if (!IsMerchantBoatDocked) return;
            IsMerchantBoatDocked = false;
            BoatTimeRemaining = 0f;
            CurrentOffers.Clear();
            NextBoatCountdown = DefaultCooldownSeconds;
            if (!string.IsNullOrEmpty(reasonToast))
                sim?.NotifyToast(reasonToast);
        }

        public void ForceDockMerchantBoat(WorldSimulation sim)
        {
            if (sim == null) return;

            IsMerchantBoatDocked = true;
            BoatTimeRemaining = DefaultDockDurationSeconds;
            NextBoatCountdown = 0f;
            PopulateFreshOffers(sim);

            sim.NotifyToast("Thương thuyền đã cập bến! Mở Bảng Chợ Phiên để giao dịch.");
            sim.NotifySfx("event_chime");
        }

        public bool TryExecuteOffer(WorldSimulation sim, int offerIndex)
        {
            if (sim == null || !IsMerchantBoatDocked)
                return false;
            if (offerIndex < 0 || offerIndex >= CurrentOffers.Count)
                return false;

            var offer = CurrentOffers[offerIndex];
            if (offer == null || offer.RemainingTrades <= 0)
            {
                sim.NotifyToast("Mặt hàng này đã hết lượt trao đổi trong chuyến thuyền hiện tại.");
                return false;
            }

            if (!sim.Inventory.TryConsume(offer.GiveType, offer.GiveAmount))
            {
                sim.NotifyToast($"Chưa đủ {offer.GiveAmount} {ViLocalization.GetResourceName(offer.GiveType)} để giao dịch!");
                return false;
            }

            sim.Inventory.AddUnclamped(offer.ReceiveType, offer.ReceiveAmount);
            offer.RemainingTrades--;

            sim.NotifyToast($"Giao dịch thành công: đổi {offer.GiveAmount} {ViLocalization.GetResourceName(offer.GiveType)} lấy {offer.ReceiveAmount} {ViLocalization.GetResourceName(offer.ReceiveType)}.");
            sim.NotifySfx("tier_up");
            return true;
        }

        private void PopulateFreshOffers(WorldSimulation sim)
        {
            CurrentOffers.Clear();

            // 1. Surplus Bamboo -> Stone (construction & brick roads)
            CurrentOffers.Add(new TradeOffer
            {
                Id = sim.AllocateId(),
                GiveType = ResourceType.Bamboo,
                GiveAmount = 10,
                ReceiveType = ResourceType.Stone,
                ReceiveAmount = 8,
                MaxTrades = 4,
                RemainingTrades = 4
            });

            // 2. Surplus Log -> Iron ore (blacksmithing)
            CurrentOffers.Add(new TradeOffer
            {
                Id = sim.AllocateId(),
                GiveType = ResourceType.Log,
                GiveAmount = 10,
                ReceiveType = ResourceType.Iron,
                ReceiveAmount = 5,
                MaxTrades = 3,
                RemainingTrades = 3
            });

            // 3. Paddy / Rice -> Tools (farmer & builder productivity)
            bool usePaddy = sim.Time.CurrentSeason != Season.Winter;
            CurrentOffers.Add(new TradeOffer
            {
                Id = sim.AllocateId(),
                GiveType = usePaddy ? ResourceType.Paddy : ResourceType.Rice,
                GiveAmount = usePaddy ? 12 : 8,
                ReceiveType = ResourceType.Tools,
                ReceiveAmount = 3,
                MaxTrades = 3,
                RemainingTrades = 3
            });

            // 4. Rice / RawFood -> Warm Coats (especially welcome before Winter!)
            bool useRiceForCoat = sim.Inventory.Get(ResourceType.Rice) >= 8 || sim.Time.CurrentSeason == Season.Autumn;
            CurrentOffers.Add(new TradeOffer
            {
                Id = sim.AllocateId(),
                GiveType = useRiceForCoat ? ResourceType.Rice : ResourceType.RawFood,
                GiveAmount = useRiceForCoat ? 8 : 10,
                ReceiveType = ResourceType.Coat,
                ReceiveAmount = 3,
                MaxTrades = 3,
                RemainingTrades = 3
            });

            // 5. Reverse trade: Stone / Plank -> TeaAle or Meals (cozy variety)
            if (sim.Time.CurrentSeason == Season.Winter)
            {
                CurrentOffers.Add(new TradeOffer
                {
                    Id = sim.AllocateId(),
                    GiveType = ResourceType.Stone,
                    GiveAmount = 6,
                    ReceiveType = ResourceType.Meal,
                    ReceiveAmount = 12,
                    MaxTrades = 3,
                    RemainingTrades = 3
                });
            }
            else
            {
                CurrentOffers.Add(new TradeOffer
                {
                    Id = sim.AllocateId(),
                    GiveType = ResourceType.Stone,
                    GiveAmount = 6,
                    ReceiveType = ResourceType.TeaAle,
                    ReceiveAmount = 8,
                    MaxTrades = 3,
                    RemainingTrades = 3
                });
            }
        }
    }
}
