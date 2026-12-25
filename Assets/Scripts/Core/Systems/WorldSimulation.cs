using System;
using System.Collections.Generic;
using WhereKingdomsGrow.Core.Localization;
using WhereKingdomsGrow.Core.Model;

namespace WhereKingdomsGrow.Core.Systems
{
    [Serializable]
    public class SimulationSaveData
    {
        public int SaveVersion = 2;
        public int Seed;
        public string VillageName;
        public int NextEntityId;
        public VillageTier CurrentTier;
        public bool PeacefulMode;
        public bool AutoAssignWorkers;
        public float TimeOfDay;
        public int DayOfSeason;
        public Season CurrentSeason;
        public int Year;
        public WeatherType CurrentWeather;
        public float FestivalHappinessBoost;
        public float MudFactor;
        public bool IsMerchantBoatDocked;
        public float BoatTimeRemaining;
        public float NextBoatCountdown = TradeSystem.DefaultCooldownSeconds;
        public int[] ResourceAmounts;
        public int[] StatsCurrentProduced;
        public int[] StatsCurrentConsumed;
        public int[] StatsLastProduced;
        public int[] StatsLastConsumed;
        public List<BuildingInstance> Buildings = new List<BuildingInstance>();
        public List<VillagerEntity> Villagers = new List<VillagerEntity>();
        public List<BuffaloEntity> Buffaloes = new List<BuffaloEntity>();
        public List<TradeOffer> CurrentTradeOffers = new List<TradeOffer>();
        public List<ThreatEntity> Threats = new List<ThreatEntity>();
        public float[] FlattenedWear;
        public int[] FlattenedRoads;
    }

    /// <summary>
    /// Root Pure C# Simulation Engine for Where Kingdoms Grow - Làng Cổ Việt Nam.
    /// Completely decoupled from UnityEngine so simulation logic is clean, fast, and unit-testable.
    /// </summary>
    public class WorldSimulation
    {
        public string VillageName { get; set; } = "Làng Trúc Xanh";
        public VillageTier CurrentTier { get; set; } = VillageTier.PioneerCamp;
        public float FestivalHappinessBoost { get; set; }
        public float MudFactor { get; set; }
        public bool AreRiverLanternsActive => FestivalHappinessBoost > 0f && Time.AreLanternsLit;

        public WorldGrid Grid { get; } = new WorldGrid();
        public ResourceInventory Inventory { get; } = new ResourceInventory();
        public EconomyStatsTracker Stats { get; } = new EconomyStatsTracker();
        public TimeAndSeasonSystem Time { get; } = new TimeAndSeasonSystem();
        public EconomyAndBuildSystem Economy { get; } = new EconomyAndBuildSystem();
        public BuffaloSystem BuffaloAI { get; } = new BuffaloSystem();
        public VillagerAISystem VillagerAI { get; } = new VillagerAISystem();
        public TradeSystem Trade { get; } = new TradeSystem();
        public ProgressionAndEventSystem Progression { get; } = new ProgressionAndEventSystem();
        public DefenseSystem Defense { get; } = new DefenseSystem();

        public List<BuildingInstance> Buildings { get; } = new List<BuildingInstance>();
        public List<VillagerEntity> Villagers { get; } = new List<VillagerEntity>();
        public List<BuffaloEntity> Buffaloes { get; } = new List<BuffaloEntity>();
        public List<ThreatEntity> Threats { get; } = new List<ThreatEntity>();
        public List<ArrowProjectileEvent> ActiveArrows { get; } = new List<ArrowProjectileEvent>();
        public VillageEvent ActiveEvent { get; set; }

        public Random Rng { get; private set; } = new Random(1024);
        private int _nextEntityId = 1;

        public event Action<string> OnToast;
        public event Action<string> OnSfxRequested;
        public event Action<BuildingInstance> OnBuildingChanged;
        public event Action OnSeasonAutoSaveRequested;

        public WorldSimulation()
        {
            Inventory.OnAdded += (type, amount) => Stats.RecordProduced(type, amount);
            Inventory.OnConsumed += (type, amount) => Stats.RecordConsumed(type, amount);
            Time.OnSeasonChanged += (season, year) =>
            {
                Stats.RotateSeason();
                Progression.OnNewSeason(this, season, year);
                Trade.OnNewSeason(this, season, year);
                OnSeasonAutoSaveRequested?.Invoke();
            };
        }

        public int AllocateId() => _nextEntityId++;

        public void InitializeNewVillage(int seed, bool peacefulMode = false)
        {
            Rng = new Random(seed);
            _nextEntityId = 1;
            Buildings.Clear();
            Villagers.Clear();
            Buffaloes.Clear();
            Threats.Clear();
            ActiveArrows.Clear();
            ActiveEvent = null;
            VillagerAI.ClearPendingPathRequests();
            Stats.Reset();
            Trade.Reset();

            CurrentTier = VillageTier.PioneerCamp;
            FestivalHappinessBoost = 0f;
            MudFactor = 0f;
            VillageName = ViLocalization.GenerateVillageName(Rng);

            Time.TimeOfDay = 7.5f;
            Time.DayOfSeason = 1;
            Time.CurrentSeason = Season.Spring;
            Time.Year = 1;
            Time.SpeedMultiplier = 1f;
            Time.CurrentWeather = WeatherType.Clear;

            Defense.Reset(peacefulMode);

            Grid.Generate(seed);

            // Cozy starter stockpile around the pioneer campfire
            Inventory.ImportArray(new int[ResourceInventory.AllTypes.Length]);
            Inventory.Set(ResourceType.Log, 28);
            Inventory.Set(ResourceType.Bamboo, 26);
            Inventory.Set(ResourceType.Stone, 14);
            Inventory.Set(ResourceType.RawFood, 38);
            Inventory.Set(ResourceType.Firewood, 28);
            Inventory.Set(ResourceType.Plank, 6);
            Inventory.Set(ResourceType.Tools, 4);

            // Place the iconic starting Campfire + 1 starter Thatch Hut right in the central meadow
            float cx = WorldGrid.WorldSize * 0.5f;
            float cz = WorldGrid.WorldSize * 0.5f;
            Economy.PlaceBuilding(this, BuildingType.Campfire, cx, cz, 0f, instant: true);
            Economy.PlaceBuilding(this, BuildingType.ThatchHut, cx - 8.5f, cz + 6.5f, 145f, instant: true);

            // Pre-wear a gentle cozy dirt circle around the pioneer campfire & path to the first hut
            for (int i = 0; i < 16; i++)
            {
                float a = i * (float)(Math.PI * 2.0 / 16.0);
                Grid.AddFootstepWear(cx + (float)Math.Cos(a) * 3.8f, cz + (float)Math.Sin(a) * 3.8f, 0.45f);
            }
            for (int step = 0; step <= 8; step++)
            {
                float t = step / 8f;
                Grid.AddFootstepWear(cx - 8.5f * t, cz + 6.5f * t, 0.35f);
            }

            // Spawn 6 starter named Vietnamese villagers (3 couples / family pairs) around the campfire
            string[] starterSurnames = { "Nguyễn", "Trần", "Lê" };
            for (int i = 0; i < 6; i++)
            {
                string surname = starterSurnames[i / 2];
                bool isFemale = (i % 2) == 1;
                float a = i * (float)(Math.PI * 2.0 / 6.0);
                float vx = cx + (float)Math.Cos(a) * 4.5f;
                float vz = cz + (float)Math.Sin(a) * 4.5f;

                var v = new VillagerEntity
                {
                    Id = AllocateId(),
                    FamilySurname = surname,
                    IsFemale = isFemale,
                    Name = ViLocalization.GenerateVillagerName(Rng, isFemale, surname),
                    Age = 20 + Rng.Next(12),
                    X = vx,
                    Z = vz,
                    FacingY = (float)(Math.Atan2(cx - vx, cz - vz) * 180.0 / Math.PI),
                    Hunger = 88f,
                    Warmth = 94f,
                    Rest = 95f,
                    Happiness = 76f
                };
                v.AddLog($"Cùng đoàn khai hoang dựng {VillageName} bên Bếp Lửa đầu tiên.");
                Villagers.Add(v);
            }

            Economy.RecalculateStorageCapacity(this);
            Economy.AssignHomelessVillagers(this);

            NotifyToast($"Chào mừng đến {VillageName}! Hãy dựng nhà tranh, trại đốn gỗ & bến đánh cá để khởi đầu.");
        }

        public VillagerEntity SpawnNewVillager(bool isChild = false)
        {
            var hub = FindNearestBuilding(new Vec2f(WorldGrid.WorldSize * 0.5f, WorldGrid.WorldSize * 0.5f),
                b => b.IsConstructed && (b.Type == BuildingType.CommunalHouse || b.Type == BuildingType.Campfire));
            float cx = hub != null ? hub.X : WorldGrid.WorldSize * 0.5f;
            float cz = hub != null ? hub.Z : WorldGrid.WorldSize * 0.5f;
            float angle = (float)(Rng.NextDouble() * Math.PI * 2.0);
            bool isFemale = Rng.Next(2) == 0;

            float sx = Math.Max(4f, Math.Min(WorldGrid.WorldSize - 4f, cx + (float)Math.Cos(angle) * 5.2f));
            float sz = Math.Max(4f, Math.Min(WorldGrid.WorldSize - 4f, cz + (float)Math.Sin(angle) * 5.2f));
            if (Grid.IsWaterAtWorld(sx, sz))
            {
                sx = Math.Max(4f, Math.Min(WorldGrid.WorldSize - 4f, cx));
                sz = Math.Max(4f, Math.Min(WorldGrid.WorldSize - 4f, cz));
            }

            var v = new VillagerEntity
            {
                Id = AllocateId(),
                IsFemale = isFemale,
                Age = isChild ? 8 : (18 + Rng.Next(15)),
                X = sx,
                Z = sz,
                Hunger = 85f,
                Warmth = 90f,
                Rest = 90f,
                Happiness = 74f
            };
            v.Name = ViLocalization.GenerateVillagerName(Rng, isFemale);
            v.FamilySurname = v.Name.Split(' ')[0];
            v.AddLog(isChild ? $"Lớn lên vui vẻ tại {VillageName}." : $"Tìm đến định cư tại {VillageName}.");
            Villagers.Add(v);
            Economy.AssignHomelessVillagers(this);
            return v;
        }

        public void Tick(float realDeltaSeconds)
        {
            if (realDeltaSeconds <= 0f || Time.SpeedMultiplier <= 0f) return;

            // Clamp sub-step so 4x speed remains rock-solid deterministic and smooth
            float totalSimDt = Math.Min(realDeltaSeconds * Time.SpeedMultiplier, 0.25f);
            float step = Math.Min(totalSimDt, 0.05f);
            float remaining = totalSimDt;
            while (remaining > 0.0001f)
            {
                float dt = Math.Min(step, remaining);
                remaining -= dt;
                Time.Tick(dt, Rng);
                if (Time.CurrentWeather == WeatherType.Rain)
                    MudFactor = Math.Min(1f, MudFactor + dt * 0.04f);
                else
                    MudFactor = Math.Max(0f, MudFactor - dt * 0.025f);
                Economy.Tick(this, dt);
                BuffaloAI.Tick(this, dt);
                VillagerAI.Tick(this, dt);
                Trade.Tick(this, dt);
                Progression.Tick(this, dt);
                Defense.Tick(this, dt);
            }
        }

        public bool IsFarmAssistedByBuffalo(int farmBuildingId)
        {
            var farm = GetBuildingById(farmBuildingId);
            if (farm == null || !farm.IsConstructed || !farm.Definition.IsFarm)
                return false;

            const float assistRadiusSq = 28f * 28f;
            for (int i = 0; i < Buffaloes.Count; i++)
            {
                var buf = Buffaloes[i];
                if (buf.AssignedFarmId == farmBuildingId)
                    return true;

                var barn = GetBuildingById(buf.BarnBuildingId);
                if (barn != null && barn.IsConstructed && barn.Definition.IsBuffaloBarn)
                {
                    if (buf.Position.SqrDistanceTo(farm.Position) <= assistRadiusSq)
                        return true;
                }
            }
            return false;
        }

        public BuildingInstance GetBuildingById(int id)
        {
            if (id < 0) return null;
            for (int i = 0; i < Buildings.Count; i++)
                if (Buildings[i].Id == id) return Buildings[i];
            return null;
        }

        public VillagerEntity GetVillagerById(int id)
        {
            if (id < 0) return null;
            for (int i = 0; i < Villagers.Count; i++)
                if (Villagers[i].Id == id) return Villagers[i];
            return null;
        }

        public BuildingInstance FindNearestBuilding(Vec2f pos, Predicate<BuildingInstance> predicate)
        {
            BuildingInstance best = null;
            float bestSq = float.MaxValue;
            for (int i = 0; i < Buildings.Count; i++)
            {
                var b = Buildings[i];
                if (!predicate(b)) continue;
                float dSq = pos.SqrDistanceTo(b.Position);
                if (dSq < bestSq)
                {
                    bestSq = dSq;
                    best = b;
                }
            }
            return best;
        }

        public ThreatEntity FindNearestThreat(Vec2f pos)
        {
            ThreatEntity best = null;
            float bestSq = float.MaxValue;
            for (int i = 0; i < Threats.Count; i++)
            {
                if (Threats[i].IsDefeated) continue;
                float dSq = pos.SqrDistanceTo(Threats[i].Position);
                if (dSq < bestSq)
                {
                    bestSq = dSq;
                    best = Threats[i];
                }
            }
            return best;
        }

        public float GetAverageHappiness()
        {
            if (Villagers.Count == 0) return 70f;
            float sum = 0f;
            for (int i = 0; i < Villagers.Count; i++) sum += Villagers[i].Happiness;
            return sum / Villagers.Count;
        }

        public int GetTotalHousingCapacity()
        {
            int cap = 0;
            for (int i = 0; i < Buildings.Count; i++)
                if (Buildings[i].IsConstructed) cap += Buildings[i].Definition.HousingCapacity;
            return cap;
        }

        public int GetFreeLaborerCount()
        {
            int count = 0;
            for (int i = 0; i < Villagers.Count; i++)
            {
                var v = Villagers[i];
                if (v.Job == JobType.Laborer && v.Age >= 14 && !v.IsElder) count++;
            }
            return count;
        }

        public SimulationSaveData ExportSaveData()
        {
            int totalCells = WorldGrid.GridSize * WorldGrid.GridSize;
            var wear = new float[totalCells];
            var roads = new int[totalCells];
            for (int z = 0; z < WorldGrid.GridSize; z++)
            {
                for (int x = 0; x < WorldGrid.GridSize; x++)
                {
                    int idx = z * WorldGrid.GridSize + x;
                    wear[idx] = Grid.DesireWear[x, z];
                    roads[idx] = (int)Grid.Roads[x, z];
                }
            }

            return new SimulationSaveData
            {
                SaveVersion = 2,
                Seed = Grid.Seed,
                VillageName = VillageName,
                NextEntityId = _nextEntityId,
                CurrentTier = CurrentTier,
                PeacefulMode = Defense.PeacefulMode,
                AutoAssignWorkers = Economy.AutoAssignWorkers,
                TimeOfDay = Time.TimeOfDay,
                DayOfSeason = Time.DayOfSeason,
                CurrentSeason = Time.CurrentSeason,
                Year = Time.Year,
                CurrentWeather = Time.CurrentWeather,
                FestivalHappinessBoost = FestivalHappinessBoost,
                MudFactor = MudFactor,
                IsMerchantBoatDocked = Trade.IsMerchantBoatDocked,
                BoatTimeRemaining = Trade.BoatTimeRemaining,
                NextBoatCountdown = Trade.NextBoatCountdown,
                ResourceAmounts = Inventory.ExportArray(),
                StatsCurrentProduced = Stats.ExportCurrentProduced(),
                StatsCurrentConsumed = Stats.ExportCurrentConsumed(),
                StatsLastProduced = Stats.ExportLastProduced(),
                StatsLastConsumed = Stats.ExportLastConsumed(),
                Buildings = new List<BuildingInstance>(Buildings),
                Villagers = new List<VillagerEntity>(Villagers),
                Buffaloes = new List<BuffaloEntity>(Buffaloes),
                CurrentTradeOffers = new List<TradeOffer>(Trade.CurrentOffers),
                Threats = new List<ThreatEntity>(Threats),
                FlattenedWear = wear,
                FlattenedRoads = roads
            };
        }

        public void LoadSaveData(SimulationSaveData data)
        {
            if (data == null) return;

            Rng = new Random(data.Seed);
            Grid.Generate(data.Seed);

            VillageName = string.IsNullOrEmpty(data.VillageName) ? "Làng Trúc Xanh" : data.VillageName;
            _nextEntityId = Math.Max(1, data.NextEntityId);
            CurrentTier = Enum.IsDefined(typeof(VillageTier), data.CurrentTier) ? data.CurrentTier : VillageTier.PioneerCamp;
            Defense.Reset(data.PeacefulMode);
            Economy.AutoAssignWorkers = data.AutoAssignWorkers;

            Time.TimeOfDay = SanitizeFinite(data.TimeOfDay, 7.5f);
            Time.TimeOfDay = ((Time.TimeOfDay % 24f) + 24f) % 24f;
            Time.DayOfSeason = Math.Max(1, Math.Min(TimeAndSeasonSystem.DaysPerSeason, data.DayOfSeason));
            Time.CurrentSeason = Enum.IsDefined(typeof(Season), data.CurrentSeason) ? data.CurrentSeason : Season.Spring;
            Time.Year = Math.Max(1, data.Year);
            Time.CurrentWeather = Enum.IsDefined(typeof(WeatherType), data.CurrentWeather) ? data.CurrentWeather : WeatherType.Clear;
            FestivalHappinessBoost = Math.Max(0f, SanitizeFinite(data.FestivalHappinessBoost, 0f));
            float mud = SanitizeFinite(data.MudFactor, 0f);
            MudFactor = mud < 0f ? 0f : (mud > 1f ? 1f : mud);

            Inventory.ImportArray(data.ResourceAmounts);
            Stats.ImportAll(
                data.StatsCurrentProduced,
                data.StatsCurrentConsumed,
                data.StatsLastProduced,
                data.StatsLastConsumed);

            VillagerAI.ClearPendingPathRequests();
            ActiveArrows.Clear();
            ActiveEvent = null;

            // Pass 1: Restore buildings, terrain flattening, node clearing, and blocked footprints
            Buildings.Clear();
            if (data.Buildings != null)
            {
                for (int i = 0; i < data.Buildings.Count; i++)
                {
                    var b = data.Buildings[i];
                    if (b == null || !BuildingCatalog.TryGet(b.Type, out var def)) continue;

                    b.Materials ??= new List<MaterialRequirementProgress>();
                    b.AssignedWorkerIds ??= new List<int>();
                    b.ResidentIds ??= new List<int>();
                    b.X = ClampCoord(b.X);
                    b.Z = ClampCoord(b.Z);
                    b.RotationY = SanitizeFinite(b.RotationY, 0f);
                    b.Integrity = b.Integrity <= 0f ? 100f : Math.Max(70f, Math.Min(100f, SanitizeFinite(b.Integrity, 100f)));
                    b.FirewoodFuel = Math.Max(0f, SanitizeFinite(b.FirewoodFuel, 12f));
                    b.CropGrowth = Math.Max(0f, Math.Min(1f, SanitizeFinite(b.CropGrowth, 0f)));
                    b.LocalSoilFertility = Math.Max(0.2f, Math.Min(1f, SanitizeFinite(b.LocalSoilFertility, 0.5f)));
                    if (b.BuildWorkRequired <= 0f)
                        b.BuildWorkRequired = b.IsUpgrading && def.UpgradeWorkSeconds > 0f ? def.UpgradeWorkSeconds : def.WorkSecondsRequired;
                    if (b.Id <= 0) b.Id = AllocateId();
                    else if (b.Id >= _nextEntityId) _nextEntityId = b.Id + 1;

                    Buildings.Add(b);
                    if (!def.IsBridge)
                        Grid.FlattenFootprint(b.X, b.Z, def.FootprintRadius);
                    Grid.ClearNodesInRadius(b.X, b.Z, def.FootprintRadius + 1.5f);
                    if (!def.IsFarm && !def.IsBridge && !def.IsGate)
                        Grid.SetFootprintBlocked(b.X, b.Z, def.FootprintRadius, true);
                }
            }

            // Pass 2: Restore Bridges[,] for ALL constructed WoodenBridges after all footprints settle
            for (int i = 0; i < Buildings.Count; i++)
            {
                var b = Buildings[i];
                if (b.IsConstructed && b.Definition.IsBridge)
                    Grid.SetBridgeFootprint(b.X, b.Z, b.RotationY, 9.0f, 3.6f, true);
            }

            Villagers.Clear();
            if (data.Villagers != null)
            {
                for (int i = 0; i < data.Villagers.Count; i++)
                {
                    var v = data.Villagers[i];
                    if (v == null) continue;
                    v.Path = new List<Vec2f>();
                    v.PathIndex = 0;
                    v.HasPendingPathRequest = false;
                    v.LifeLog ??= new List<string>();
                    v.X = ClampCoord(v.X);
                    v.Z = ClampCoord(v.Z);
                    v.FacingY = SanitizeFinite(v.FacingY, 0f);
                    v.Hunger = Math.Max(10f, Math.Min(100f, SanitizeFinite(v.Hunger, 86f)));
                    v.Warmth = Math.Max(15f, Math.Min(100f, SanitizeFinite(v.Warmth, 90f)));
                    v.Rest = Math.Max(10f, Math.Min(100f, SanitizeFinite(v.Rest, 92f)));
                    v.Happiness = Math.Max(12f, Math.Min(100f, SanitizeFinite(v.Happiness, 78f)));
                    v.Health = Math.Max(1f, Math.Min(100f, SanitizeFinite(v.Health, 100f)));
                    if (v.Age < 0) v.Age = 18;
                    if (string.IsNullOrEmpty(v.Name))
                        v.Name = ViLocalization.GenerateVillagerName(Rng, v.IsFemale);
                    if (string.IsNullOrEmpty(v.FamilySurname))
                        v.FamilySurname = v.Name.Split(' ')[0];

                    // Normalize legacy save files where unset int fields default to 0
                    if (v.PartnerVillagerId == 0) v.PartnerVillagerId = -1;
                    if (v.ParentIdA == 0) v.ParentIdA = -1;
                    if (v.ParentIdB == 0) v.ParentIdB = -1;
                    if (v.HomeBuildingId == 0) v.HomeBuildingId = -1;
                    if (v.JobBuildingId == 0) v.JobBuildingId = -1;
                    if (v.TargetBuildingId == 0) v.TargetBuildingId = -1;
                    if (v.TargetNodeId == 0) v.TargetNodeId = -1;
                    if (v.TargetThreatId == 0) v.TargetThreatId = -1;

                    if (v.Id <= 0) v.Id = AllocateId();
                    else if (v.Id >= _nextEntityId) _nextEntityId = v.Id + 1;

                    Villagers.Add(v);
                }
            }

            SanitizeLoadedVillagerAndBuildingLinks();

            Buffaloes.Clear();
            if (data.Buffaloes != null)
            {
                for (int i = 0; i < data.Buffaloes.Count; i++)
                {
                    var buf = data.Buffaloes[i];
                    if (buf == null) continue;
                    buf.Path = new List<Vec2f>();
                    buf.PathIndex = 0;
                    buf.HasMoveTarget = false;
                    buf.X = ClampCoord(buf.X);
                    buf.Z = ClampCoord(buf.Z);
                    buf.FacingY = SanitizeFinite(buf.FacingY, 0f);
                    if (buf.AssignedFarmId == 0) buf.AssignedFarmId = -1;
                    if (buf.TargetBuildingId == 0) buf.TargetBuildingId = -1;
                    if (buf.Id <= 0) buf.Id = AllocateId();
                    else if (buf.Id >= _nextEntityId) _nextEntityId = buf.Id + 1;
                    Buffaloes.Add(buf);
                }
            }
            BuffaloAI.ReconcileBarns(this);

            Trade.Reset();
            if (data.SaveVersion >= 2)
            {
                Trade.IsMerchantBoatDocked = data.IsMerchantBoatDocked;
                Trade.BoatTimeRemaining = Math.Max(0f, SanitizeFinite(data.BoatTimeRemaining, 0f));
                float nextCountdown = SanitizeFinite(data.NextBoatCountdown, TradeSystem.DefaultCooldownSeconds);
                Trade.NextBoatCountdown = nextCountdown > 0f ? nextCountdown : TradeSystem.DefaultCooldownSeconds;
                if (Trade.IsMerchantBoatDocked && data.CurrentTradeOffers != null)
                {
                    for (int i = 0; i < data.CurrentTradeOffers.Count; i++)
                    {
                        var offer = data.CurrentTradeOffers[i];
                        if (offer == null) continue;
                        if (offer.Id >= _nextEntityId) _nextEntityId = offer.Id + 1;
                        Trade.CurrentOffers.Add(offer);
                    }
                }
            }

            Threats.Clear();
            if (data.Threats != null && !Defense.PeacefulMode)
            {
                for (int i = 0; i < data.Threats.Count; i++)
                {
                    var t = data.Threats[i];
                    if (t == null) continue;
                    t.X = ClampCoord(t.X);
                    t.Z = ClampCoord(t.Z);
                    if (t.TargetBuildingId == 0 || (t.TargetBuildingId != -1 && GetBuildingById(t.TargetBuildingId) == null))
                        t.TargetBuildingId = -1;
                    if (t.Id <= 0) t.Id = AllocateId();
                    else if (t.Id >= _nextEntityId) _nextEntityId = t.Id + 1;
                    Threats.Add(t);
                }
            }

            int totalCells = WorldGrid.GridSize * WorldGrid.GridSize;
            if (data.FlattenedWear != null && data.FlattenedWear.Length == totalCells)
            {
                for (int z = 0; z < WorldGrid.GridSize; z++)
                {
                    for (int x = 0; x < WorldGrid.GridSize; x++)
                    {
                        float w = SanitizeFinite(data.FlattenedWear[z * WorldGrid.GridSize + x], 0f);
                        Grid.DesireWear[x, z] = w < 0f ? 0f : (w > 1f ? 1f : w);
                    }
                }
            }
            if (data.FlattenedRoads != null && data.FlattenedRoads.Length == totalCells)
            {
                for (int z = 0; z < WorldGrid.GridSize; z++)
                {
                    for (int x = 0; x < WorldGrid.GridSize; x++)
                    {
                        int r = data.FlattenedRoads[z * WorldGrid.GridSize + x];
                        Grid.Roads[x, z] = r == (int)RoadType.BrickStone ? RoadType.BrickStone : RoadType.None;
                    }
                }
            }

            Grid.TerrainDirty = true;
            Grid.WearMapDirty = true;
            Economy.RecalculateStorageCapacity(this);
            NotifyBuildingChanged(null);
            NotifyToast($"Đã tải lại {VillageName} (Năm {Time.Year} - {ViLocalization.GetSeasonName(Time.CurrentSeason)}).");
        }

        private void SanitizeLoadedVillagerAndBuildingLinks()
        {
            for (int i = 0; i < Buildings.Count; i++)
            {
                Buildings[i].ResidentIds.Clear();
                Buildings[i].AssignedWorkerIds.Clear();
            }

            for (int i = 0; i < Villagers.Count; i++)
            {
                var v = Villagers[i];

                if (v.PartnerVillagerId != -1 && (v.PartnerVillagerId == v.Id || GetVillagerById(v.PartnerVillagerId) == null))
                    v.PartnerVillagerId = -1;

                if (v.HomeBuildingId != -1)
                {
                    var home = GetBuildingById(v.HomeBuildingId);
                    if (home != null && home.IsConstructed && home.Definition.HousingCapacity > 0 &&
                        home.ResidentIds.Count < home.Definition.HousingCapacity)
                    {
                        home.ResidentIds.Add(v.Id);
                    }
                    else
                    {
                        v.HomeBuildingId = -1;
                    }
                }

                if (v.JobBuildingId != -1)
                {
                    var work = GetBuildingById(v.JobBuildingId);
                    if (work != null && work.IsConstructed && work.Definition.MaxWorkers > 0 && !v.IsChild && !v.IsElder &&
                        work.AssignedWorkerIds.Count < work.Definition.MaxWorkers)
                    {
                        work.AssignedWorkerIds.Add(v.Id);
                        v.Job = work.Definition.WorkerJob;
                    }
                    else
                    {
                        v.JobBuildingId = -1;
                        v.Job = JobType.Laborer;
                    }
                }

                if (v.TargetBuildingId != -1 && GetBuildingById(v.TargetBuildingId) == null)
                {
                    v.TargetBuildingId = -1;
                    if (v.State == VillagerState.HaulingToSite || v.State == VillagerState.Building)
                    {
                        if (v.IsCarrying && v.CarriedAmount > 0)
                            Inventory.AddUnclamped(v.CarriedResource, v.CarriedAmount);
                        v.IsCarrying = false;
                        v.CarriedAmount = 0;
                        v.State = VillagerState.Idle;
                    }
                }
            }
        }

        private static float SanitizeFinite(float value, float fallback)
        {
            return (float.IsNaN(value) || float.IsInfinity(value)) ? fallback : value;
        }

        private static float ClampCoord(float value)
        {
            float v = SanitizeFinite(value, WorldGrid.WorldSize * 0.5f);
            return v < 2f ? 2f : (v > WorldGrid.WorldSize - 2f ? WorldGrid.WorldSize - 2f : v);
        }

        public void NotifyToast(string msg) => OnToast?.Invoke(msg);
        public void NotifySfx(string key) => OnSfxRequested?.Invoke(key);
        public void NotifyBuildingChanged(BuildingInstance b) => OnBuildingChanged?.Invoke(b);
    }
}
