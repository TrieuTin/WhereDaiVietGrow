using System;

namespace WhereKingdomsGrow.Core.Model
{
    public enum ResourceType
    {
        Log = 0,        // Gỗ khúc
        Plank = 1,      // Ván gỗ
        Firewood = 2,   // Củi sưởi
        Bamboo = 3,     // Tre nứa
        Stone = 4,      // Đá tảng
        Iron = 5,       // Quặng sắt
        RawFood = 6,    // Quả rừng / Cá / Thịt tươi
        Paddy = 7,      // Lúa thu hoạch
        Rice = 8,       // Gạo trắng
        Meal = 9,       // Cơm & Bánh
        TeaAle = 10,    // Trà & Rượu gạo
        Coat = 11,      // Áo ấm
        Tools = 12      // Nông cụ
    }

    public enum BuildingCategory
    {
        Housing = 0,    // Nhà ở & Cộng đồng
        Food = 1,       // Lương thực & Nông nghiệp
        Resource = 2,   // Khai thác & Thủ công
        Defense = 3     // Lũy tre & Phòng thủ
    }

    public enum BuildingType
    {
        Campfire = 0,        // Bếp Lửa Khai Hoang
        ThatchHut = 1,       // Nhà Tranh Vách Đất
        TileHouse = 2,       // Nhà Gỗ Mái Ngói (nâng cấp từ Nhà Tranh)
        WoodcutterCamp = 3,  // Trại Đốn Gỗ & Tre
        ForagerHut = 4,      // Lều Hái Lượm & Săn Bắn
        FishingDock = 5,     // Bến Đánh Cá
        Storehouse = 6,      // Kho Làng
        FirewoodYard = 7,    // Sân Bổ Củi
        VillageWell = 8,     // Giếng Nước Cây Đa
        RicePaddy = 9,       // Ruộng Lúa Nước
        Sawmill = 10,        // Xưởng Mộc
        StoneQuarry = 11,    // Mỏ Đá & Quặng
        RiceMill = 12,       // Nhà Xay Xát Gạo
        BambooPalisade = 13, // Lũy Tre & Hàng Rào
        CommunalHouse = 14,  // Đình Làng
        VillageKitchen = 15, // Bếp Làng / Lò Bánh
        TeaHouse = 16,       // Quán Trà & Tửu Quán
        Watchtower = 17,     // Chòi Canh Làng
        Blacksmith = 18,     // Lò Rèn Làng
        TailorWorkshop = 19, // Xưởng Dệt May
        VillageMarket = 20,  // Chợ Phiên
        WoodenBridge = 21,   // Cầu Gỗ Qua Sông
        VillageGate = 22,    // Cổng Làng Cổ
        BuffaloBarn = 23,    // Chuồng Trâu Cày
        RiverTradeDock = 24  // Bến Thương Thuyền
    }

    public enum Season
    {
        Spring = 0, // Xuân (Cấy lúa, mưa xuân ấm áp)
        Summer = 1, // Hạ (Lúa xanh, mưa rào)
        Autumn = 2, // Thu (Lúa chín vàng, lễ hội mùa gặt)
        Winter = 3  // Đông (Gió bấc lạnh, tuyết sương, cần củi & áo ấm)
    }

    public enum WeatherType
    {
        Clear = 0,
        Cloudy = 1,
        Rain = 2,
        Snow = 3
    }

    public enum VillageTier
    {
        PioneerCamp = 0,  // Trại Khai Hoang
        SmallHamlet = 1,  // Xóm Nhỏ
        AncientVillage = 2, // Làng Cổ
        ProsperousTown = 3  // Trấn Thị
    }

    public enum JobType
    {
        Laborer = 0,      // Lao động tự do & Thợ xây
        Woodcutter = 1,   // Tiều phu (Gỗ & Tre)
        Forager = 2,      // Hái lượm & Thợ săn
        Fisher = 3,       // Ngư dân
        FirewoodSplitter = 4, // Thợ bổ củi
        Farmer = 5,       // Nông dân trồng lúa
        Carpenter = 6,    // Thợ mộc xẻ ván
        Miner = 7,        // Thợ đá & quặng
        Miller = 8,       // Thợ xay xát gạo
        Cook = 9,         // Đầu bếp làng
        TeaBrewer = 10,   // Chủ quán trà
        Guard = 11,       // Lính gác Chòi canh
        Blacksmith = 12,  // Thợ rèn
        Tailor = 13,      // Thợ may
        Merchant = 14,    // Quản chợ phiên
        Herder = 15       // Người Chăn Trâu
    }

    public enum VillagerState
    {
        Idle = 0,
        Moving = 1,
        Working = 2,
        HaulingToSite = 3,
        Building = 4,
        Eating = 5,
        WarmingUp = 6,
        Socializing = 7,
        Sleeping = 8,
        Defending = 9
    }

    public enum VillagerEmotion
    {
        Content = 0,
        Happy = 1,
        Working = 2,
        Hungry = 3,
        Cold = 4,
        Tired = 5,
        Social = 6,
        Alert = 7
    }

    public enum RoadType
    {
        None = 0,
        BrickStone = 1 // Đường gạch/đá làng cổ
    }

    public enum WorldNodeType
    {
        TimberTree = 0,
        BambooGrove = 1,
        BerryBush = 2,
        StoneBoulder = 3,
        IronVein = 4
    }

    public enum ThreatType
    {
        ForestWolf = 0,
        SmallBandit = 1
    }

    public enum VillageEventType
    {
        MerchantVisit = 0,   // Thương buôn ghé chợ phiên
        HarvestFestival = 1, // Đêm hội Sân đình
        MigrantArrival = 2,  // Đoàn dân di cư xin nhập làng
        ThreatWarning = 3    // Cảnh báo thú dữ / cướp nhỏ
    }

    [Serializable]
    public struct Vec2f
    {
        public float X;
        public float Z;

        public Vec2f(float x, float z)
        {
            X = x;
            Z = z;
        }

        public float DistanceTo(Vec2f other)
        {
            float dx = X - other.X;
            float dz = Z - other.Z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        public float SqrDistanceTo(Vec2f other)
        {
            float dx = X - other.X;
            float dz = Z - other.Z;
            return dx * dx + dz * dz;
        }
    }

    [Serializable]
    public struct ResourceAmount
    {
        public ResourceType Type;
        public int Amount;

        public ResourceAmount(ResourceType type, int amount)
        {
            Type = type;
            Amount = amount;
        }
    }
}
