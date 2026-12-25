using System;

namespace WhereKingdomsGrow.Core.Model
{
    [Serializable]
    public class TradeOffer
    {
        public int Id;
        public ResourceType GiveType;
        public int GiveAmount;
        public ResourceType ReceiveType;
        public int ReceiveAmount;
        public int RemainingTrades;
        public int MaxTrades;
    }
}
