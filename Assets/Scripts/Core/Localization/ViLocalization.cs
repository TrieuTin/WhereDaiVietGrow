using System;
using System.Collections.Generic;
using WhereKingdomsGrow.Core.Model;

namespace WhereKingdomsGrow.Core.Localization
{
    /// <summary>
    /// Vietnamese localization table with clean key structure ready for multi-language expansion (EN, etc.).
    /// </summary>
    public static class ViLocalization
    {
        public static string CurrentLanguage { get; set; } = "vi";

        private static readonly string[] FamilySurnames =
        {
            "Nguyễn", "Trần", "Lê", "Phạm", "Hoàng", "Vũ", "Đặng", "Bùi", "Đỗ", "Ngô", "Dương", "Lý"
        };

        private static readonly string[] MaleGivenNames =
        {
            "An", "Bình", "Cường", "Đức", "Hải", "Hòa", "Hùng", "Khang", "Lâm", "Long", "Minh", "Nam", "Phúc", "Quân", "Sơn", "Thành", "Trọng", "Tuấn"
        };

        private static readonly string[] FemaleGivenNames =
        {
            "Chi", "Đào", "Hạnh", "Hoa", "Hương", "Lan", "Liên", "Linh", "Mai", "Ngọc", "Nga", "Nhung", "Sen", "Tâm", "Thảo", "Thu", "Trang", "Xuân"
        };

        private static readonly string[] VillageAdjectives =
        {
            "Trúc Xanh", "Bến Tre", "Đồng Vàng", "Cây Đa", "Hương Lúa", "Suối Mơ", "Bình Yên", "Vân Sơn", "Lạc Hồng", "Mai Vàng"
        };

        public static string GenerateVillageName(Random rng)
        {
            return "Làng " + VillageAdjectives[rng.Next(VillageAdjectives.Length)];
        }

        public static string GenerateVillagerName(Random rng, bool isFemale, string familySurname = null)
        {
            string surname = string.IsNullOrEmpty(familySurname)
                ? FamilySurnames[rng.Next(FamilySurnames.Length)]
                : familySurname;
            string middle = isFemale ? "Thị" : "Văn";
            string given = isFemale
                ? FemaleGivenNames[rng.Next(FemaleGivenNames.Length)]
                : MaleGivenNames[rng.Next(MaleGivenNames.Length)];
            return $"{surname} {middle} {given}";
        }

        public static string GetResourceName(ResourceType type) => type switch
        {
            ResourceType.Log => "Gỗ khúc",
            ResourceType.Plank => "Ván gỗ",
            ResourceType.Firewood => "Củi sưởi",
            ResourceType.Bamboo => "Tre nứa",
            ResourceType.Stone => "Đá tảng",
            ResourceType.Iron => "Quặng sắt",
            ResourceType.RawFood => "Thực phẩm tươi",
            ResourceType.Paddy => "Lúa thóc",
            ResourceType.Rice => "Gạo trắng",
            ResourceType.Meal => "Cơm & Bánh",
            ResourceType.TeaAle => "Trà & Rượu gạo",
            ResourceType.Coat => "Áo ấm",
            ResourceType.Tools => "Nông cụ",
            _ => type.ToString()
        };

        public static string GetBuildingName(BuildingType type) => type switch
        {
            BuildingType.Campfire => "Bếp Lửa Khai Hoang",
            BuildingType.ThatchHut => "Nhà Tranh Vách Đất",
            BuildingType.TileHouse => "Nhà Gỗ Mái Ngói",
            BuildingType.WoodcutterCamp => "Trại Đốn Gỗ & Tre",
            BuildingType.ForagerHut => "Lều Hái Lượm & Săn Bắn",
            BuildingType.FishingDock => "Bến Đánh Cá",
            BuildingType.Storehouse => "Kho Làng",
            BuildingType.FirewoodYard => "Sân Bổ Củi",
            BuildingType.VillageWell => "Giếng Nước Cây Đa",
            BuildingType.RicePaddy => "Ruộng Lúa Nước",
            BuildingType.Sawmill => "Xưởng Mộc",
            BuildingType.StoneQuarry => "Mỏ Đá & Quặng",
            BuildingType.RiceMill => "Nhà Xay Xát Gạo",
            BuildingType.BambooPalisade => "Lũy Tre Làng",
            BuildingType.CommunalHouse => "Đình Làng",
            BuildingType.VillageKitchen => "Bếp Làng & Lò Bánh",
            BuildingType.TeaHouse => "Quán Trà & Tửu Quán",
            BuildingType.Watchtower => "Chòi Canh Làng",
            BuildingType.Blacksmith => "Lò Rèn Làng",
            BuildingType.TailorWorkshop => "Xưởng Dệt May",
            BuildingType.VillageMarket => "Chợ Phiên",
            BuildingType.WoodenBridge => "Cầu Gỗ Qua Sông",
            BuildingType.VillageGate => "Cổng Làng Cổ",
            BuildingType.BuffaloBarn => "Chuồng Trâu Cày",
            BuildingType.RiverTradeDock => "Bến Thương Thuyền",
            _ => type.ToString()
        };

        public static string GetBuildingDesc(BuildingType type) => type switch
        {
            BuildingType.Campfire => "Điểm khởi đầu ấm cúng: sưởi ấm, kho sơ khai và nơi dân làng quây quần tối.",
            BuildingType.ThatchHut => "Chỗ ở ấm áp cho 4 dân làng. Có thể nâng cấp lên Nhà Gỗ Mái Ngói ở cấp Làng Cổ.",
            BuildingType.TileHouse => "Ngôi nhà gỗ mái ngói khang trang cho 6 người, tăng hạnh phúc khu dân cư.",
            BuildingType.WoodcutterCamp => "Tiều phu chặt gỗ khúc & tre nứa xung quanh và chăm sóc mầm non.",
            BuildingType.ForagerHut => "Hái quả rừng và săn thú nhỏ quanh bìa rừng để lấy thực phẩm tươi.",
            BuildingType.FishingDock => "Đặt ven bờ sông/hồ để ngư dân đánh bắt cá đồng ổn định.",
            BuildingType.Storehouse => "Mở rộng sức chứa tài nguyên toàn làng và rút ngắn đường vận chuyển.",
            BuildingType.FirewoodYard => "Bổ gỗ khúc thành củi sưởi giữ ấm nhà cửa trong mùa đông gió bấc.",
            BuildingType.VillageWell => "Cây đa – giếng nước mát lành, nâng cao hạnh phúc và nơi dân trò chuyện.",
            BuildingType.RicePaddy => "Ruộng lúa nước 4 mùa: Xuân cấy, Hạ xanh, Thu gặt lúa chín vàng, Đông đất nghỉ.",
            BuildingType.Sawmill => "Xẻ gỗ khúc thành ván gỗ để xây Đình Làng, Nhà Ngói và xưởng lớn.",
            BuildingType.StoneQuarry => "Khai thác đá tảng và quặng sắt phục vụ kiến thiết và rèn nông cụ.",
            BuildingType.RiceMill => "Xay thóc lúa thu hoạch thành gạo trắng thơm dẻo.",
            BuildingType.BambooPalisade => "Hàng rào lũy tre truyền thống giúp chặn thú dữ và làm chậm kẻ trộm.",
            BuildingType.CommunalHouse => "Trái tim văn hóa làng: tăng hạnh phúc toàn làng, mở Đêm hội sân đình & nâng cấp Nhà Ngói.",
            BuildingType.VillageKitchen => "Nấu gạo và củi thành cơm & bánh nóng, giúp dân no lâu và vui vẻ hơn.",
            BuildingType.TeaHouse => "Pha trà & rượu gạo; buổi tối dân làng tụ tập dưới đèn lồng trò chuyện thư giãn.",
            BuildingType.Watchtower => "Lính gác quan sát từ xa và bắn tên bảo vệ làng khi bật chế độ Phòng thủ nhẹ.",
            BuildingType.Blacksmith => "Rèn sắt thành nông cụ tăng năng suất lao động và trang bị cho dân binh.",
            BuildingType.TailorWorkshop => "May áo ấm giúp dân làng làm việc thoải mái trong mùa đông lạnh.",
            BuildingType.VillageMarket => "Nơi trao đổi hàng hóa sầm uất và đón thương buôn ghé chợ phiên theo mùa.",
            BuildingType.WoodenBridge => "Cầu gỗ bắc qua sông/ao giúp dân làng đi lại thuận tiện giữa hai bờ.",
            BuildingType.VillageGate => "Cổng làng cổ mái ngói — dân làng đi qua tự do, tăng hạnh phúc và làm chậm kẻ lạ mặt.",
            BuildingType.BuffaloBarn => "Nuôi 2 trâu kéo: tự động cày ruộng lúa (+35% sản lượng, +20% tốc độ mọc) và chở vật liệu gấp 3 lần.",
            BuildingType.RiverTradeDock => "Đặt ven bờ sông/hồ để đón thương thuyền cập bến theo mùa, giao dịch đa mặt hàng và mở rộng kho.",
            _ => ""
        };

        public static string GetCategoryName(BuildingCategory cat) => cat switch
        {
            BuildingCategory.Housing => "Nhà & Đình",
            BuildingCategory.Food => "Nông & Ăn",
            BuildingCategory.Resource => "Khai Thác",
            BuildingCategory.Defense => "Lũy & Canh",
            _ => cat.ToString()
        };

        public static string GetSeasonName(Season s) => s switch
        {
            Season.Spring => "Mùa Xuân",
            Season.Summer => "Mùa Hạ",
            Season.Autumn => "Mùa Thu",
            Season.Winter => "Mùa Đông",
            _ => s.ToString()
        };

        public static string GetWeatherName(WeatherType w) => w switch
        {
            WeatherType.Clear => "Nắng nhẹ",
            WeatherType.Cloudy => "Mây mát",
            WeatherType.Rain => "Mưa rào",
            WeatherType.Snow => "Sương giá",
            _ => w.ToString()
        };

        public static string GetTierName(VillageTier tier) => tier switch
        {
            VillageTier.PioneerCamp => "Trại Khai Hoang",
            VillageTier.SmallHamlet => "Xóm Nhỏ",
            VillageTier.AncientVillage => "Làng Cổ",
            VillageTier.ProsperousTown => "Trấn Thị",
            _ => tier.ToString()
        };

        public static string GetJobName(JobType job) => job switch
        {
            JobType.Laborer => "Lao động & Thợ xây",
            JobType.Woodcutter => "Tiều phu",
            JobType.Forager => "Hái lượm & Săn bắn",
            JobType.Fisher => "Ngư dân",
            JobType.FirewoodSplitter => "Thợ bổ củi",
            JobType.Farmer => "Nông dân",
            JobType.Carpenter => "Thợ mộc",
            JobType.Miner => "Thợ đá & quặng",
            JobType.Miller => "Thợ xay gạo",
            JobType.Cook => "Đầu bếp làng",
            JobType.TeaBrewer => "Chủ quán trà",
            JobType.Guard => "Lính gác",
            JobType.Blacksmith => "Thợ rèn",
            JobType.Tailor => "Thợ may",
            JobType.Merchant => "Thương nhân chợ",
            JobType.Herder => "Người Chăn Trâu",
            _ => job.ToString()
        };

        public static string GetStateName(VillagerState state) => state switch
        {
            VillagerState.Idle => "Đang nghỉ ngơi",
            VillagerState.Moving => "Đang di chuyển",
            VillagerState.Working => "Đang làm việc",
            VillagerState.HaulingToSite => "Đang khuân vật liệu",
            VillagerState.Building => "Đang dựng công trình",
            VillagerState.Eating => "Đang dùng bữa",
            VillagerState.WarmingUp => "Đang sưởi ấm",
            VillagerState.Socializing => "Đang trò chuyện bên lửa/trà",
            VillagerState.Sleeping => "Đang ngủ ngon",
            VillagerState.Defending => "Đang giữ làng (Dân binh)",
            _ => state.ToString()
        };

        public static string GetEmotionSymbol(VillagerEmotion emo) => emo switch
        {
            VillagerEmotion.Happy => "♥",
            VillagerEmotion.Working => "⚒",
            VillagerEmotion.Hungry => "!",
            VillagerEmotion.Cold => "*",
            VillagerEmotion.Tired => "Z",
            VillagerEmotion.Social => "♪",
            VillagerEmotion.Alert => "⚔",
            _ => ""
        };
    }
}
