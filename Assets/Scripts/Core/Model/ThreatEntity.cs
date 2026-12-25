using System;
using System.Collections.Generic;

namespace WhereKingdomsGrow.Core.Model
{
    [Serializable]
    public class ThreatEntity
    {
        public int Id;
        public ThreatType Type;
        public float X;
        public float Z;
        public float FacingY;
        public float Health;
        public float MaxHealth;
        public float AttackCooldown;
        public bool IsRetreating;
        public bool IsDefeated => Health <= 0f;
        public int StolenFood;
        public int TargetBuildingId = -1;
        public Vec2f SpawnEdge;

        public Vec2f Position => new Vec2f(X, Z);
    }

    [Serializable]
    public class ArrowProjectileEvent
    {
        public Vec2f From;
        public Vec2f To;
        public float Age;
        public float Duration = 0.45f;
    }

    [Serializable]
    public class VillageEvent
    {
        public int Id;
        public VillageEventType Type;
        public string Title;
        public string Description;
        public float RemainingSeconds;
        public bool IsResolved;

        // Trade offer payload (when MerchantVisit)
        public ResourceType OfferGiveType;
        public int OfferGiveAmount;
        public ResourceType OfferReceiveType;
        public int OfferReceiveAmount;

        // Migrant count (when MigrantArrival)
        public int MigrantCount;
    }
}
