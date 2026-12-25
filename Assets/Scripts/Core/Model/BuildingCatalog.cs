using System.Collections.Generic;

namespace WhereKingdomsGrow.Core.Model
{
    public sealed class BuildingDefinition
    {
        public BuildingType Type;
        public BuildingCategory Category;
        public VillageTier RequiredTier;
        public float FootprintRadius;
        public float WorkSecondsRequired;
        public ResourceAmount[] BuildCosts;
        public int MaxWorkers;
        public JobType WorkerJob;
        public int HousingCapacity;
        public int StorageBonus;
        public float HappinessAura;
        public float HappinessRadius;
        public float WarmthRadius;
        public bool RequiresWaterEdge;
        public bool IsSocialHub;
        public bool IsDefenseTower;
        public bool IsPalisade;
        public bool IsFarm;
        public bool IsBridge;
        public bool IsGate;
        public bool IsBuffaloBarn;
        public bool IsTradeDock;
        public bool BuildableInMenu = true;
        public BuildingType? UpgradesTo;
        public ResourceAmount[] UpgradeCosts;
        public float UpgradeWorkSeconds;
        public ResourceAmount[] RecipeInputs;
        public ResourceAmount[] RecipeOutputs;
        public float ProductionCycleSeconds;
    }

    public static class BuildingCatalog
    {
        private static readonly Dictionary<BuildingType, BuildingDefinition> _defs = BuildDefinitions();

        public static BuildingDefinition Get(BuildingType type) => _defs[type];

        public static bool TryGet(BuildingType type, out BuildingDefinition def) => _defs.TryGetValue(type, out def);

        public static IReadOnlyCollection<BuildingDefinition> All => _defs.Values;

        public static List<BuildingDefinition> GetBuildableByCategory(BuildingCategory category)
        {
            var list = new List<BuildingDefinition>();
            foreach (var kv in _defs)
            {
                if (kv.Value.BuildableInMenu && kv.Value.Category == category)
                    list.Add(kv.Value);
            }
            list.Sort((a, b) => a.RequiredTier.CompareTo(b.RequiredTier));
            return list;
        }

        private static Dictionary<BuildingType, BuildingDefinition> BuildDefinitions()
        {
            return new Dictionary<BuildingType, BuildingDefinition>
            {
                [BuildingType.Campfire] = new BuildingDefinition
                {
                    Type = BuildingType.Campfire,
                    Category = BuildingCategory.Housing,
                    RequiredTier = VillageTier.PioneerCamp,
                    FootprintRadius = 2.6f,
                    WorkSecondsRequired = 6f,
                    BuildCosts = new[] { new ResourceAmount(ResourceType.Log, 4), new ResourceAmount(ResourceType.Stone, 4) },
                    StorageBonus = 180,
                    HappinessAura = 8f,
                    HappinessRadius = 18f,
                    WarmthRadius = 14f,
                    IsSocialHub = true
                },
                [BuildingType.ThatchHut] = new BuildingDefinition
                {
                    Type = BuildingType.ThatchHut,
                    Category = BuildingCategory.Housing,
                    RequiredTier = VillageTier.PioneerCamp,
                    FootprintRadius = 3.2f,
                    WorkSecondsRequired = 14f,
                    BuildCosts = new[] { new ResourceAmount(ResourceType.Log, 6), new ResourceAmount(ResourceType.Bamboo, 8) },
                    HousingCapacity = 4,
                    WarmthRadius = 4f,
                    UpgradesTo = BuildingType.TileHouse,
                    UpgradeCosts = new[] { new ResourceAmount(ResourceType.Plank, 8), new ResourceAmount(ResourceType.Stone, 6) },
                    UpgradeWorkSeconds = 16f
                },
                [BuildingType.TileHouse] = new BuildingDefinition
                {
                    Type = BuildingType.TileHouse,
                    Category = BuildingCategory.Housing,
                    RequiredTier = VillageTier.AncientVillage,
                    FootprintRadius = 3.5f,
                    WorkSecondsRequired = 22f,
                    BuildCosts = new[] { new ResourceAmount(ResourceType.Plank, 12), new ResourceAmount(ResourceType.Stone, 8) },
                    HousingCapacity = 6,
                    HappinessAura = 6f,
                    HappinessRadius = 10f,
                    WarmthRadius = 5f,
                    BuildableInMenu = true
                },
                [BuildingType.VillageWell] = new BuildingDefinition
                {
                    Type = BuildingType.VillageWell,
                    Category = BuildingCategory.Housing,
                    RequiredTier = VillageTier.PioneerCamp,
                    FootprintRadius = 2.6f,
                    WorkSecondsRequired = 12f,
                    BuildCosts = new[] { new ResourceAmount(ResourceType.Stone, 6), new ResourceAmount(ResourceType.Log, 3) },
                    HappinessAura = 12f,
                    HappinessRadius = 22f,
                    IsSocialHub = true
                },
                [BuildingType.CommunalHouse] = new BuildingDefinition
                {
                    Type = BuildingType.CommunalHouse,
                    Category = BuildingCategory.Housing,
                    RequiredTier = VillageTier.AncientVillage,
                    FootprintRadius = 5.4f,
                    WorkSecondsRequired = 34f,
                    BuildCosts = new[]
                    {
                        new ResourceAmount(ResourceType.Plank, 18),
                        new ResourceAmount(ResourceType.Stone, 14),
                        new ResourceAmount(ResourceType.Log, 10)
                    },
                    StorageBonus = 150,
                    HappinessAura = 20f,
                    HappinessRadius = 42f,
                    WarmthRadius = 14f,
                    IsSocialHub = true
                },
                [BuildingType.TeaHouse] = new BuildingDefinition
                {
                    Type = BuildingType.TeaHouse,
                    Category = BuildingCategory.Housing,
                    RequiredTier = VillageTier.AncientVillage,
                    FootprintRadius = 3.8f,
                    WorkSecondsRequired = 20f,
                    BuildCosts = new[]
                    {
                        new ResourceAmount(ResourceType.Plank, 10),
                        new ResourceAmount(ResourceType.Bamboo, 8),
                        new ResourceAmount(ResourceType.Stone, 4)
                    },
                    MaxWorkers = 2,
                    WorkerJob = JobType.TeaBrewer,
                    HappinessAura = 16f,
                    HappinessRadius = 26f,
                    WarmthRadius = 10f,
                    IsSocialHub = true,
                    RecipeInputs = new[] { new ResourceAmount(ResourceType.Rice, 2) },
                    RecipeOutputs = new[] { new ResourceAmount(ResourceType.TeaAle, 4) },
                    ProductionCycleSeconds = 18f
                },
                [BuildingType.VillageMarket] = new BuildingDefinition
                {
                    Type = BuildingType.VillageMarket,
                    Category = BuildingCategory.Housing,
                    RequiredTier = VillageTier.ProsperousTown,
                    FootprintRadius = 4.6f,
                    WorkSecondsRequired = 26f,
                    BuildCosts = new[]
                    {
                        new ResourceAmount(ResourceType.Plank, 14),
                        new ResourceAmount(ResourceType.Bamboo, 10),
                        new ResourceAmount(ResourceType.Stone, 6)
                    },
                    MaxWorkers = 2,
                    WorkerJob = JobType.Merchant,
                    StorageBonus = 220,
                    HappinessAura = 14f,
                    HappinessRadius = 32f,
                    IsSocialHub = true
                },
                [BuildingType.RiverTradeDock] = new BuildingDefinition
                {
                    Type = BuildingType.RiverTradeDock,
                    Category = BuildingCategory.Housing,
                    RequiredTier = VillageTier.AncientVillage,
                    FootprintRadius = 3.6f,
                    WorkSecondsRequired = 22f,
                    BuildCosts = new[]
                    {
                        new ResourceAmount(ResourceType.Log, 12),
                        new ResourceAmount(ResourceType.Plank, 10),
                        new ResourceAmount(ResourceType.Stone, 6)
                    },
                    MaxWorkers = 1,
                    WorkerJob = JobType.Merchant,
                    RequiresWaterEdge = true,
                    IsTradeDock = true,
                    StorageBonus = 120,
                    HappinessAura = 8f,
                    HappinessRadius = 18f
                },

                // FOOD & AGRICULTURE
                [BuildingType.ForagerHut] = new BuildingDefinition
                {
                    Type = BuildingType.ForagerHut,
                    Category = BuildingCategory.Food,
                    RequiredTier = VillageTier.PioneerCamp,
                    FootprintRadius = 3.0f,
                    WorkSecondsRequired = 12f,
                    BuildCosts = new[] { new ResourceAmount(ResourceType.Log, 5), new ResourceAmount(ResourceType.Bamboo, 4) },
                    MaxWorkers = 3,
                    WorkerJob = JobType.Forager,
                    RecipeOutputs = new[] { new ResourceAmount(ResourceType.RawFood, 5) },
                    ProductionCycleSeconds = 12f
                },
                [BuildingType.FishingDock] = new BuildingDefinition
                {
                    Type = BuildingType.FishingDock,
                    Category = BuildingCategory.Food,
                    RequiredTier = VillageTier.PioneerCamp,
                    FootprintRadius = 3.2f,
                    WorkSecondsRequired = 14f,
                    BuildCosts = new[] { new ResourceAmount(ResourceType.Log, 6), new ResourceAmount(ResourceType.Bamboo, 6) },
                    MaxWorkers = 2,
                    WorkerJob = JobType.Fisher,
                    RequiresWaterEdge = true,
                    RecipeOutputs = new[] { new ResourceAmount(ResourceType.RawFood, 6) },
                    ProductionCycleSeconds = 12f
                },
                [BuildingType.RicePaddy] = new BuildingDefinition
                {
                    Type = BuildingType.RicePaddy,
                    Category = BuildingCategory.Food,
                    RequiredTier = VillageTier.SmallHamlet,
                    FootprintRadius = 5.0f,
                    WorkSecondsRequired = 16f,
                    BuildCosts = new[] { new ResourceAmount(ResourceType.Log, 4), new ResourceAmount(ResourceType.Bamboo, 4) },
                    MaxWorkers = 3,
                    WorkerJob = JobType.Farmer,
                    IsFarm = true,
                    ProductionCycleSeconds = 10f
                },
                [BuildingType.RiceMill] = new BuildingDefinition
                {
                    Type = BuildingType.RiceMill,
                    Category = BuildingCategory.Food,
                    RequiredTier = VillageTier.SmallHamlet,
                    FootprintRadius = 3.4f,
                    WorkSecondsRequired = 16f,
                    BuildCosts = new[] { new ResourceAmount(ResourceType.Log, 8), new ResourceAmount(ResourceType.Stone, 6) },
                    MaxWorkers = 2,
                    WorkerJob = JobType.Miller,
                    RecipeInputs = new[] { new ResourceAmount(ResourceType.Paddy, 2) },
                    RecipeOutputs = new[] { new ResourceAmount(ResourceType.Rice, 4) },
                    ProductionCycleSeconds = 11f
                },
                [BuildingType.VillageKitchen] = new BuildingDefinition
                {
                    Type = BuildingType.VillageKitchen,
                    Category = BuildingCategory.Food,
                    RequiredTier = VillageTier.AncientVillage,
                    FootprintRadius = 3.4f,
                    WorkSecondsRequired = 18f,
                    BuildCosts = new[] { new ResourceAmount(ResourceType.Plank, 8), new ResourceAmount(ResourceType.Stone, 6) },
                    MaxWorkers = 2,
                    WorkerJob = JobType.Cook,
                    WarmthRadius = 8f,
                    RecipeInputs = new[] { new ResourceAmount(ResourceType.Rice, 2), new ResourceAmount(ResourceType.Firewood, 1) },
                    RecipeOutputs = new[] { new ResourceAmount(ResourceType.Meal, 6) },
                    ProductionCycleSeconds = 13f
                },
                [BuildingType.BuffaloBarn] = new BuildingDefinition
                {
                    Type = BuildingType.BuffaloBarn,
                    Category = BuildingCategory.Food,
                    RequiredTier = VillageTier.AncientVillage,
                    FootprintRadius = 4.0f,
                    WorkSecondsRequired = 20f,
                    BuildCosts = new[]
                    {
                        new ResourceAmount(ResourceType.Log, 10),
                        new ResourceAmount(ResourceType.Plank, 8),
                        new ResourceAmount(ResourceType.Bamboo, 8)
                    },
                    MaxWorkers = 2,
                    WorkerJob = JobType.Herder,
                    IsBuffaloBarn = true
                },

                // RESOURCES & CRAFTS
                [BuildingType.WoodcutterCamp] = new BuildingDefinition
                {
                    Type = BuildingType.WoodcutterCamp,
                    Category = BuildingCategory.Resource,
                    RequiredTier = VillageTier.PioneerCamp,
                    FootprintRadius = 3.2f,
                    WorkSecondsRequired = 11f,
                    BuildCosts = new[] { new ResourceAmount(ResourceType.Log, 5) },
                    MaxWorkers = 3,
                    WorkerJob = JobType.Woodcutter,
                    RecipeOutputs = new[] { new ResourceAmount(ResourceType.Log, 3), new ResourceAmount(ResourceType.Bamboo, 2) },
                    ProductionCycleSeconds = 13f
                },
                [BuildingType.FirewoodYard] = new BuildingDefinition
                {
                    Type = BuildingType.FirewoodYard,
                    Category = BuildingCategory.Resource,
                    RequiredTier = VillageTier.PioneerCamp,
                    FootprintRadius = 3.0f,
                    WorkSecondsRequired = 10f,
                    BuildCosts = new[] { new ResourceAmount(ResourceType.Log, 5), new ResourceAmount(ResourceType.Stone, 2) },
                    MaxWorkers = 2,
                    WorkerJob = JobType.FirewoodSplitter,
                    RecipeInputs = new[] { new ResourceAmount(ResourceType.Log, 2) },
                    RecipeOutputs = new[] { new ResourceAmount(ResourceType.Firewood, 6) },
                    ProductionCycleSeconds = 11f
                },
                [BuildingType.Storehouse] = new BuildingDefinition
                {
                    Type = BuildingType.Storehouse,
                    Category = BuildingCategory.Resource,
                    RequiredTier = VillageTier.PioneerCamp,
                    FootprintRadius = 4.0f,
                    WorkSecondsRequired = 16f,
                    BuildCosts = new[] { new ResourceAmount(ResourceType.Log, 10), new ResourceAmount(ResourceType.Bamboo, 6) },
                    StorageBonus = 450
                },
                [BuildingType.Sawmill] = new BuildingDefinition
                {
                    Type = BuildingType.Sawmill,
                    Category = BuildingCategory.Resource,
                    RequiredTier = VillageTier.SmallHamlet,
                    FootprintRadius = 3.6f,
                    WorkSecondsRequired = 16f,
                    BuildCosts = new[] { new ResourceAmount(ResourceType.Log, 10), new ResourceAmount(ResourceType.Stone, 4) },
                    MaxWorkers = 2,
                    WorkerJob = JobType.Carpenter,
                    RecipeInputs = new[] { new ResourceAmount(ResourceType.Log, 2) },
                    RecipeOutputs = new[] { new ResourceAmount(ResourceType.Plank, 4) },
                    ProductionCycleSeconds = 12f
                },
                [BuildingType.StoneQuarry] = new BuildingDefinition
                {
                    Type = BuildingType.StoneQuarry,
                    Category = BuildingCategory.Resource,
                    RequiredTier = VillageTier.SmallHamlet,
                    FootprintRadius = 3.8f,
                    WorkSecondsRequired = 18f,
                    BuildCosts = new[] { new ResourceAmount(ResourceType.Log, 8), new ResourceAmount(ResourceType.Bamboo, 4) },
                    MaxWorkers = 3,
                    WorkerJob = JobType.Miner,
                    RecipeOutputs = new[] { new ResourceAmount(ResourceType.Stone, 3), new ResourceAmount(ResourceType.Iron, 1) },
                    ProductionCycleSeconds = 16f
                },
                [BuildingType.Blacksmith] = new BuildingDefinition
                {
                    Type = BuildingType.Blacksmith,
                    Category = BuildingCategory.Resource,
                    RequiredTier = VillageTier.ProsperousTown,
                    FootprintRadius = 3.6f,
                    WorkSecondsRequired = 22f,
                    BuildCosts = new[] { new ResourceAmount(ResourceType.Plank, 8), new ResourceAmount(ResourceType.Stone, 10) },
                    MaxWorkers = 2,
                    WorkerJob = JobType.Blacksmith,
                    WarmthRadius = 9f,
                    RecipeInputs = new[] { new ResourceAmount(ResourceType.Iron, 2), new ResourceAmount(ResourceType.Firewood, 1) },
                    RecipeOutputs = new[] { new ResourceAmount(ResourceType.Tools, 3) },
                    ProductionCycleSeconds = 18f
                },
                [BuildingType.TailorWorkshop] = new BuildingDefinition
                {
                    Type = BuildingType.TailorWorkshop,
                    Category = BuildingCategory.Resource,
                    RequiredTier = VillageTier.ProsperousTown,
                    FootprintRadius = 3.4f,
                    WorkSecondsRequired = 18f,
                    BuildCosts = new[] { new ResourceAmount(ResourceType.Plank, 8), new ResourceAmount(ResourceType.Bamboo, 6) },
                    MaxWorkers = 2,
                    WorkerJob = JobType.Tailor,
                    RecipeInputs = new[] { new ResourceAmount(ResourceType.Bamboo, 2), new ResourceAmount(ResourceType.RawFood, 1) },
                    RecipeOutputs = new[] { new ResourceAmount(ResourceType.Coat, 2) },
                    ProductionCycleSeconds = 18f
                },
                [BuildingType.WoodenBridge] = new BuildingDefinition
                {
                    Type = BuildingType.WoodenBridge,
                    Category = BuildingCategory.Resource,
                    RequiredTier = VillageTier.SmallHamlet,
                    FootprintRadius = 3.2f,
                    WorkSecondsRequired = 14f,
                    BuildCosts = new[]
                    {
                        new ResourceAmount(ResourceType.Log, 10),
                        new ResourceAmount(ResourceType.Plank, 6),
                        new ResourceAmount(ResourceType.Bamboo, 6)
                    },
                    IsBridge = true
                },

                // LIGHT OPTIONAL DEFENSE
                [BuildingType.BambooPalisade] = new BuildingDefinition
                {
                    Type = BuildingType.BambooPalisade,
                    Category = BuildingCategory.Defense,
                    RequiredTier = VillageTier.SmallHamlet,
                    FootprintRadius = 2.0f,
                    WorkSecondsRequired = 8f,
                    BuildCosts = new[] { new ResourceAmount(ResourceType.Bamboo, 6), new ResourceAmount(ResourceType.Log, 2) },
                    HappinessAura = 3f,
                    HappinessRadius = 10f,
                    IsPalisade = true
                },
                [BuildingType.VillageGate] = new BuildingDefinition
                {
                    Type = BuildingType.VillageGate,
                    Category = BuildingCategory.Defense,
                    RequiredTier = VillageTier.SmallHamlet,
                    FootprintRadius = 2.6f,
                    WorkSecondsRequired = 14f,
                    BuildCosts = new[]
                    {
                        new ResourceAmount(ResourceType.Log, 8),
                        new ResourceAmount(ResourceType.Bamboo, 6),
                        new ResourceAmount(ResourceType.Stone, 4)
                    },
                    HappinessAura = 6f,
                    HappinessRadius = 14f,
                    IsGate = true,
                    IsPalisade = true
                },
                [BuildingType.Watchtower] = new BuildingDefinition
                {
                    Type = BuildingType.Watchtower,
                    Category = BuildingCategory.Defense,
                    RequiredTier = VillageTier.AncientVillage,
                    FootprintRadius = 2.6f,
                    WorkSecondsRequired = 18f,
                    BuildCosts = new[] { new ResourceAmount(ResourceType.Plank, 8), new ResourceAmount(ResourceType.Bamboo, 6), new ResourceAmount(ResourceType.Stone, 4) },
                    MaxWorkers = 2,
                    WorkerJob = JobType.Guard,
                    HappinessAura = 6f,
                    HappinessRadius = 18f,
                    IsDefenseTower = true
                }
            };
        }
    }
}
