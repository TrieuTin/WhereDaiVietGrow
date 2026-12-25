using System;
using System.Collections.Generic;
using WhereKingdomsGrow.Core.Localization;
using WhereKingdomsGrow.Core.Model;

namespace WhereKingdomsGrow.Core.Systems
{
    [Serializable]
    public class SimulationSaveData
    {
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
        public int[] ResourceAmounts;
        public List<BuildingInstance> Buildings = new List<BuildingInstance>();
        public List<VillagerEntity> Villagers = new List<VillagerEntity>();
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

        public WorldGrid Grid { get; } = new WorldGrid();
        public ResourceInventory Inventory { get; } = new ResourceInventory();
        public TimeAndSeasonSystem Time { get; } = new TimeAndSeasonSystem();
        public EconomyAndBuildSystem Economy { get; } = new EconomyAndBuildSystem();
        public VillagerAISystem VillagerAI { get; } = new VillagerAISystem();
        public ProgressionAndEventSystem Progression { get; } = new ProgressionAndEventSystem();
        public DefenseSystem Defense { get; } = new DefenseSystem();

        public List<BuildingInstance> Buildings { get; } = new List<BuildingInstance>();
        public List<VillagerEntity> Villagers { get; } = new List<VillagerEntity>();
        public List<ThreatEntity> Threats { get; } = new List<ThreatEntity>();
        public List<ArrowProjectileEvent> ActiveArrows { get; } = new List<ArrowProjectileEvent>();
        public VillageEvent ActiveEvent { get; set; }

        public Random Rng { get; private set; } = new Random(1024);
        private int _nextEntityId = 1;

        public event Action<string> OnToast;
        public event Action<string> OnSfxRequested;
        public event Action<BuildingInstance> OnBuildingChanged;

        public WorldSimulation()
        {
            Time.OnSeasonChanged += (season, year) => Progression.OnNewSeason(this, season, year);
        }

        public int AllocateId() => _nextEntityId++;

        public void InitializeNewVillage(int seed, bool peacefulMode = false)
        {
            Rng = new Random(seed);
            _nextEntityId = 1;
            Buildings.Clear();
            Villagers.Clear();
            Threats.Clear();
            ActiveArrows.Clear();
            ActiveEvent = null;

            CurrentTier = VillageTier.PioneerCamp;
            FestivalHappinessBoost = 0f;
            VillageName = ViLocalization.GenerateVillageName(Rng);

            Time.TimeOfDay = 7.5f;
            Time.DayOfSeason = 1;
            Time.CurrentSeason = Season.Spring;
            Time.Year = 1;
            Time.SpeedMultiplier = 1f;
            Time.CurrentWeather = WeatherType.Clear;

            Defense.PeacefulMode = peacefulMode;
            Defense.MilitiaRallied = false;
            Defense.WarningSecondsRemaining = 0f;

            Grid.Generate(seed);

            // Cozy starter stockpile around the pioneer campfire
            Inventory.ImportArray(new int[ResourceInventory.AllTypes.Length]);
            Inventory.Set(ResourceType.Log, 26);
            Inventory.Set(ResourceType.Bamboo, 24);
            Inventory.Set(ResourceType.Stone, 14);
            Inventory.Set(ResourceType.RawFood, 32);
            Inventory.Set(ResourceType.Firewood, 20);
            Inventory.Set(ResourceType.Plank, 6);
            Inventory.Set(ResourceType.Tools, 4);

            // Place the iconic starting Campfire + 1 starter Thatch Hut right in the central meadow
            float cx = WorldGrid.WorldSize * 0.5f;
            float cz = WorldGrid.WorldSize * 0.5f;
            var campfire = Economy.PlaceBuilding(this, BuildingType.Campfire, cx, cz, 0f, instant: true);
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

            var v = new VillagerEntity
            {
                Id = AllocateId(),
                IsFemale = isFemale,
                Age = isChild ? 8 : (18 + Rng.Next(15)),
                X = cx + (float)Math.Cos(angle) * 5.2f,
                Z = cz + (float)Math.Sin(angle) * 5.2f,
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
                Economy.Tick(this, dt);
                VillagerAI.Tick(this, dt);
                Progression.Tick(this, dt);
                Defense.Tick(this, dt);
            }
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
                if (Villagers[i].Job == JobType.Laborer && Villagers[i].Age >= 14) count++;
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
                ResourceAmounts = Inventory.ExportArray(),
                Buildings = new List<BuildingInstance>(Buildings),
                Villagers = new List<VillagerEntity>(Villagers),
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
            CurrentTier = data.CurrentTier;
            Defense.PeacefulMode = data.PeacefulMode;
            Defense.MilitiaRallied = false;
            Defense.WarningSecondsRemaining = 0f;
            Economy.AutoAssignWorkers = data.AutoAssignWorkers;

            Time.TimeOfDay = data.TimeOfDay;
            Time.DayOfSeason = Math.Max(1, data.DayOfSeason);
            Time.CurrentSeason = data.CurrentSeason;
            Time.Year = Math.Max(1, data.Year);
            Time.CurrentWeather = data.CurrentWeather;
            FestivalHappinessBoost = data.FestivalHappinessBoost;

            Inventory.ImportArray(data.ResourceAmounts);

            Buildings.Clear();
            if (data.Buildings != null)
            {
                for (int i = 0; i < data.Buildings.Count; i++)
                {
                    var b = data.Buildings[i];
                    Buildings.Add(b);
                    Grid.FlattenFootprint(b.X, b.Z, b.Definition.FootprintRadius);
                    Grid.ClearNodesInRadius(b.X, b.Z, b.Definition.FootprintRadius + 1.5f);
                    if (!b.Definition.IsFarm)
                        Grid.SetFootprintBlocked(b.X, b.Z, b.Definition.FootprintRadius, true);
                }
            }

            Villagers.Clear();
            if (data.Villagers != null)
            {
                for (int i = 0; i < data.Villagers.Count; i++)
                {
                    var v = data.Villagers[i];
                    v.Path = new List<Vec2f>();
                    v.PathIndex = 0;
                    Villagers.Add(v);
                }
            }

            Threats.Clear();
            if (data.Threats != null && !Defense.PeacefulMode)
                Threats.AddRange(data.Threats);
            ActiveArrows.Clear();
            ActiveEvent = null;

            int totalCells = WorldGrid.GridSize * WorldGrid.GridSize;
            if (data.FlattenedWear != null && data.FlattenedWear.Length == totalCells)
            {
                for (int z = 0; z < WorldGrid.GridSize; z++)
                    for (int x = 0; x < WorldGrid.GridSize; x++)
                        Grid.DesireWear[x, z] = data.FlattenedWear[z * WorldGrid.GridSize + x];
            }
            if (data.FlattenedRoads != null && data.FlattenedRoads.Length == totalCells)
            {
                for (int z = 0; z < WorldGrid.GridSize; z++)
                    for (int x = 0; x < WorldGrid.GridSize; x++)
                        Grid.Roads[x, z] = (RoadType)data.FlattenedRoads[z * WorldGrid.GridSize + x];
            }

            Grid.TerrainDirty = true;
            Grid.WearMapDirty = true;
            Economy.RecalculateStorageCapacity(this);
            NotifyBuildingChanged(null);
            NotifyToast($"Đã tải lại {VillageName} (Năm {Time.Year} - {ViLocalization.GetSeasonName(Time.CurrentSeason)}).");
        }

        public void NotifyToast(string msg) => OnToast?.Invoke(msg);
        public void NotifySfx(string key) => OnSfxRequested?.Invoke(key);
        public void NotifyBuildingChanged(BuildingInstance b) => OnBuildingChanged?.Invoke(b);
    }
}
