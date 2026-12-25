using System;
using System.Collections.Generic;

namespace WhereKingdomsGrow.Core.Model
{
    [Serializable]
    public class WorldResourceNode
    {
        public int Id;
        public WorldNodeType Type;
        public float X;
        public float Z;
        public float Scale;
        public float RotationY;
        public int RemainingAmount;
        public int MaxAmount;
        public float RegrowTimer;
        public bool IsDepleted => RemainingAmount <= 0;
    }

    /// <summary>
    /// Procedural valley world grid holding terrain elevation, water mask, soil fertility,
    /// Desire Paths wear map, Stone/Brick roads, natural resource nodes, and weighted A* pathfinding.
    /// Pure C# (no UnityEngine dependency).
    /// </summary>
    public class WorldGrid
    {
        public const int GridSize = 128;
        public const float CellSize = 2.0f; // 256m x 256m valley
        public const float WorldSize = GridSize * CellSize;
        public const float WaterLevel = 2.0f;

        public int Seed { get; private set; }
        public float[,] Heights { get; } = new float[GridSize, GridSize];
        public float[,] Fertility { get; } = new float[GridSize, GridSize];
        public float[,] DesireWear { get; } = new float[GridSize, GridSize];
        public RoadType[,] Roads { get; } = new RoadType[GridSize, GridSize];
        public bool[,] Blocked { get; } = new bool[GridSize, GridSize];
        public bool[,] Bridges { get; } = new bool[GridSize, GridSize];
        public List<WorldResourceNode> ResourceNodes { get; } = new List<WorldResourceNode>();

        public bool TerrainDirty { get; set; } = true;
        public bool WearMapDirty { get; set; } = true;

        private int _nextNodeId = 1;

        // Reusable generation-stamped A* scratch buffers (zero large array GC allocations per FindPath!)
        private readonly float[] _gScore = new float[GridSize * GridSize];
        private readonly int[] _cameFrom = new int[GridSize * GridSize];
        private readonly int[] _visitedStamp = new int[GridSize * GridSize];
        private readonly int[] _closedStamp = new int[GridSize * GridSize];
        private readonly MinHeap _openHeap = new MinHeap();
        private int _searchStamp = 1;

        private static readonly int[] NeighborDx = { 1, -1, 0, 0, 1, 1, -1, -1 };
        private static readonly int[] NeighborDz = { 0, 0, 1, -1, 1, -1, 1, -1 };
        private static readonly float[] NeighborBaseCosts = { 1f, 1f, 1f, 1f, 1.414f, 1.414f, 1.414f, 1.414f };

        public void Generate(int seed)
        {
            Seed = seed;
            ResourceNodes.Clear();
            _nextNodeId = 1;
            var rng = new Random(seed);
            float ox1 = (float)(rng.NextDouble() * 500.0);
            float oz1 = (float)(rng.NextDouble() * 500.0);
            float ox2 = (float)(rng.NextDouble() * 500.0);
            float oz2 = (float)(rng.NextDouble() * 500.0);
            float riverPhase = (float)(rng.NextDouble() * Math.PI * 2.0);
            float riverSide = rng.Next(2) == 0 ? 1f : -1f;

            // 1. Elevation, meandering river, pond & fertile alluvial plain
            for (int z = 0; z < GridSize; z++)
            {
                for (int x = 0; x < GridSize; x++)
                {
                    float nx = x / (float)GridSize;
                    float nz = z / (float)GridSize;
                    float dx = (nx - 0.5f) * 2f;
                    float dz = (nz - 0.5f) * 2f;
                    float distCenter = (float)Math.Sqrt(dx * dx + dz * dz);

                    // Rolling outer hills surrounding a gentle central village basin
                    float baseNoise = Fbm(nx * 4.5f + ox1, nz * 4.5f + oz1, 4);
                    float hillRing = Math.Max(0f, distCenter - 0.48f);
                    float height = 3.2f + baseNoise * 2.4f + hillRing * hillRing * 16.0f;

                    // Flatten the immediate starting clearing slightly for an inviting campfire basin
                    if (distCenter < 0.28f)
                    {
                        float t = 1f - distCenter / 0.28f;
                        height = Lerp(height, 4.1f + baseNoise * 0.4f, t * 0.72f);
                    }

                    // Carve a meandering river offset from village center so bridges/fishing docks look great
                    float riverCenterX = 0.5f + riverSide * (0.24f + 0.08f * (float)Math.Sin(nz * 5.2f + riverPhase));
                    float distRiver = Math.Abs(nx - riverCenterX);
                    float riverWidth = 0.042f + 0.01f * (float)Math.Sin(nz * 9f + riverPhase);
                    if (distRiver < riverWidth * 2.3f)
                    {
                        float rt = 1f - SmoothStep(riverWidth * 0.65f, riverWidth * 2.3f, distRiver);
                        height = Lerp(height, 0.55f, rt);
                    }

                    // Add a cozy village lotus/fishing pond on the opposite quadrant
                    float pondX = 0.5f - riverSide * 0.19f;
                    float pondZ = 0.5f + 0.16f;
                    float dPond = (float)Math.Sqrt((nx - pondX) * (nx - pondX) + (nz - pondZ) * (nz - pondZ));
                    if (dPond < 0.095f)
                    {
                        float pt = 1f - SmoothStep(0.038f, 0.095f, dPond);
                        height = Lerp(height, 0.7f, pt);
                    }

                    Heights[x, z] = height;
                    DesireWear[x, z] = 0f;
                    Roads[x, z] = RoadType.None;
                    Blocked[x, z] = false;
                    Bridges[x, z] = false;

                    // Alluvial soil fertility: highest near water & flat central plains, lower on rocky hills
                    float fertNoise = Fbm(nx * 6.0f + ox2, nz * 6.0f + oz2, 3);
                    float nearWaterBonus = (distRiver < 0.15f || dPond < 0.16f) ? 0.32f : 0f;
                    float slopePenalty = Math.Max(0f, (height - 6.0f) * 0.08f);
                    float fert = Clamp01(0.45f + fertNoise * 0.35f + nearWaterBonus - slopePenalty);
                    Fertility[x, z] = height <= WaterLevel ? 0f : fert;
                }
            }

            // 2. Scatter natural resources: Timber trees, Bamboo groves, Berry bushes, Stone & Iron outcrops
            float centerWorld = WorldSize * 0.5f;
            for (int i = 0; i < 620; i++)
            {
                float wx = (float)(10.0 + rng.NextDouble() * (WorldSize - 20.0));
                float wz = (float)(10.0 + rng.NextDouble() * (WorldSize - 20.0));
                float distToSpawn = (float)Math.Sqrt((wx - centerWorld) * (wx - centerWorld) + (wz - centerWorld) * (wz - centerWorld));
                if (distToSpawn < 17f) continue; // Keep central campfire clearing open

                float h = SampleHeight(wx, wz);
                if (h <= WaterLevel + 0.45f) continue;

                WorldNodeType nodeType;
                int amount;
                float scale;

                float forestMask = Fbm(wx * 0.025f + ox1, wz * 0.025f + oz1, 2);
                if (h > 7.6f && rng.NextDouble() < 0.55)
                {
                    bool isIron = rng.NextDouble() < 0.28;
                    nodeType = isIron ? WorldNodeType.IronVein : WorldNodeType.StoneBoulder;
                    amount = isIron ? 35 : 55;
                    scale = 0.85f + (float)rng.NextDouble() * 0.55f;
                }
                else if (forestMask > 0.46f)
                {
                    double roll = rng.NextDouble();
                    if (roll < 0.46)
                    {
                        nodeType = WorldNodeType.TimberTree;
                        amount = 18;
                        scale = 0.85f + (float)rng.NextDouble() * 0.45f;
                    }
                    else if (roll < 0.84)
                    {
                        nodeType = WorldNodeType.BambooGrove;
                        amount = 20;
                        scale = 0.85f + (float)rng.NextDouble() * 0.4f;
                    }
                    else
                    {
                        nodeType = WorldNodeType.BerryBush;
                        amount = 24;
                        scale = 0.9f + (float)rng.NextDouble() * 0.3f;
                    }
                }
                else if (rng.NextDouble() < 0.16)
                {
                    nodeType = rng.NextDouble() < 0.5 ? WorldNodeType.BambooGrove : WorldNodeType.BerryBush;
                    amount = 20;
                    scale = 0.85f + (float)rng.NextDouble() * 0.3f;
                }
                else
                {
                    continue;
                }

                // Avoid stacking nodes directly on top of each other
                bool tooClose = false;
                for (int j = 0; j < ResourceNodes.Count; j++)
                {
                    float dx = ResourceNodes[j].X - wx;
                    float dz = ResourceNodes[j].Z - wz;
                    if (dx * dx + dz * dz < 9.0f)
                    {
                        tooClose = true;
                        break;
                    }
                }
                if (tooClose) continue;

                ResourceNodes.Add(new WorldResourceNode
                {
                    Id = _nextNodeId++,
                    Type = nodeType,
                    X = wx,
                    Z = wz,
                    Scale = scale,
                    RotationY = (float)(rng.NextDouble() * 360.0),
                    RemainingAmount = amount,
                    MaxAmount = amount
                });
            }

            // Guarantee accessible starter stone & bamboo clusters within cozy walking distance of spawn
            EnsureStarterNodes(centerWorld, rng);

            TerrainDirty = true;
            WearMapDirty = true;
        }

        private void EnsureStarterNodes(float center, Random rng)
        {
            SpawnClusterNear(center + 22f, center - 16f, WorldNodeType.TimberTree, 6, 18, rng);
            SpawnClusterNear(center - 20f, center - 18f, WorldNodeType.BambooGrove, 6, 20, rng);
            SpawnClusterNear(center + 18f, center + 20f, WorldNodeType.BerryBush, 4, 26, rng);
            SpawnClusterNear(center - 24f, center + 16f, WorldNodeType.StoneBoulder, 4, 55, rng);
            SpawnClusterNear(center - 28f, center + 22f, WorldNodeType.IronVein, 2, 40, rng);
        }

        private void SpawnClusterNear(float cx, float cz, WorldNodeType type, int count, int amount, Random rng)
        {
            for (int i = 0; i < count; i++)
            {
                float angle = (float)(i * (Math.PI * 2.0 / count) + rng.NextDouble() * 0.5);
                float r = 2.5f + (float)rng.NextDouble() * 5.0f;
                float wx = Clamp(cx + (float)Math.Cos(angle) * r, 8f, WorldSize - 8f);
                float wz = Clamp(cz + (float)Math.Sin(angle) * r, 8f, WorldSize - 8f);
                if (SampleHeight(wx, wz) <= WaterLevel + 0.4f) continue;

                ResourceNodes.Add(new WorldResourceNode
                {
                    Id = _nextNodeId++,
                    Type = type,
                    X = wx,
                    Z = wz,
                    Scale = 0.9f + (float)rng.NextDouble() * 0.35f,
                    RotationY = (float)(rng.NextDouble() * 360.0),
                    RemainingAmount = amount,
                    MaxAmount = amount
                });
            }
        }

        public bool InBounds(int gx, int gz) => gx >= 0 && gz >= 0 && gx < GridSize && gz < GridSize;

        public void WorldToGrid(float wx, float wz, out int gx, out int gz)
        {
            gx = (int)Math.Floor(wx / CellSize);
            gz = (int)Math.Floor(wz / CellSize);
            gx = Math.Max(0, Math.Min(GridSize - 1, gx));
            gz = Math.Max(0, Math.Min(GridSize - 1, gz));
        }

        public Vec2f GridToWorld(int gx, int gz)
        {
            return new Vec2f((gx + 0.5f) * CellSize, (gz + 0.5f) * CellSize);
        }

        public float SampleHeight(float wx, float wz)
        {
            float fx = Clamp(wx / CellSize - 0.5f, 0f, GridSize - 1.001f);
            float fz = Clamp(wz / CellSize - 0.5f, 0f, GridSize - 1.001f);
            int x0 = (int)fx;
            int z0 = (int)fz;
            int x1 = Math.Min(x0 + 1, GridSize - 1);
            int z1 = Math.Min(z0 + 1, GridSize - 1);
            float tx = fx - x0;
            float tz = fz - z0;

            float h00 = Heights[x0, z0];
            float h10 = Heights[x1, z0];
            float h01 = Heights[x0, z1];
            float h11 = Heights[x1, z1];
            return Lerp(Lerp(h00, h10, tx), Lerp(h01, h11, tx), tz);
        }

        public float SampleSlope(float wx, float wz)
        {
            float hL = SampleHeight(wx - CellSize, wz);
            float hR = SampleHeight(wx + CellSize, wz);
            float hD = SampleHeight(wx, wz - CellSize);
            float hU = SampleHeight(wx, wz + CellSize);
            float dx = (hR - hL) / (2f * CellSize);
            float dz = (hU - hD) / (2f * CellSize);
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        public bool IsWater(int gx, int gz) => !InBounds(gx, gz) || Heights[gx, gz] <= WaterLevel + 0.15f;

        public bool IsWaterAtWorld(float wx, float wz) => SampleHeight(wx, wz) <= WaterLevel + 0.15f;

        public bool IsBridge(int gx, int gz) => InBounds(gx, gz) && Bridges[gx, gz];

        public bool IsBridgeAtWorld(float wx, float wz)
        {
            WorldToGrid(wx, wz, out int gx, out int gz);
            return Bridges[gx, gz];
        }

        public float SampleWalkableHeight(float wx, float wz)
        {
            float h = SampleHeight(wx, wz);
            if (IsBridgeAtWorld(wx, wz))
                return Math.Max(WaterLevel + 0.65f, h);
            return h;
        }

        public bool IsNearWater(float wx, float wz, float radius)
        {
            WorldToGrid(wx, wz, out int cx, out int cz);
            int rCells = Math.Max(1, (int)Math.Ceiling(radius / CellSize));
            for (int dz = -rCells; dz <= rCells; dz++)
            {
                for (int dx = -rCells; dx <= rCells; dx++)
                {
                    int gx = cx + dx;
                    int gz = cz + dz;
                    if (InBounds(gx, gz) && IsWater(gx, gz))
                        return true;
                }
            }
            return false;
        }

        public bool IsNearDryLand(float wx, float wz, float radius, bool allowExistingBridge = true)
        {
            WorldToGrid(wx, wz, out int cx, out int cz);
            int rCells = Math.Max(1, (int)Math.Ceiling(radius / CellSize));
            float rSq = radius * radius;
            for (int dz = -rCells; dz <= rCells; dz++)
            {
                for (int dx = -rCells; dx <= rCells; dx++)
                {
                    int gx = cx + dx;
                    int gz = cz + dz;
                    if (!InBounds(gx, gz)) continue;
                    Vec2f p = GridToWorld(gx, gz);
                    float ddx = p.X - wx;
                    float ddz = p.Z - wz;
                    if (ddx * ddx + ddz * ddz > rSq) continue;
                    if (!IsWater(gx, gz) || (allowExistingBridge && Bridges[gx, gz]))
                        return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Marks river/terrain cells covered by a constructed WoodenBridge as walkable bridge cells,
        /// allowing A* pathfinding to cross water smoothly along the bridge deck.
        /// </summary>
        public void SetBridgeFootprint(float wx, float wz, float rotationY, float length, float width, bool active)
        {
            float rad = rotationY * (float)(Math.PI / 180.0);
            float sinR = (float)Math.Sin(rad);
            float cosR = (float)Math.Cos(rad);
            float halfLen = length * 0.5f + CellSize * 0.45f;
            float halfWid = width * 0.5f + CellSize * 0.35f;
            float boundR = (float)Math.Sqrt(halfLen * halfLen + halfWid * halfWid) + CellSize;

            WorldToGrid(wx, wz, out int cx, out int cz);
            int rCells = Math.Max(1, (int)Math.Ceiling(boundR / CellSize));

            for (int dz = -rCells; dz <= rCells; dz++)
            {
                for (int dx = -rCells; dx <= rCells; dx++)
                {
                    int gx = cx + dx;
                    int gz = cz + dz;
                    if (!InBounds(gx, gz)) continue;

                    Vec2f p = GridToWorld(gx, gz);
                    float rx = p.X - wx;
                    float rz = p.Z - wz;
                    float localZ = rx * sinR + rz * cosR;
                    float localX = rx * cosR - rz * sinR;

                    if (Math.Abs(localZ) <= halfLen && Math.Abs(localX) <= halfWid)
                    {
                        Bridges[gx, gz] = active;
                        if (active)
                            Blocked[gx, gz] = false;
                    }
                }
            }
        }

        public float SampleFertility(float wx, float wz)
        {
            WorldToGrid(wx, wz, out int gx, out int gz);
            return Fertility[gx, gz];
        }

        public float GetMovementSpeedMultiplier(float wx, float wz, float mudFactor = 0f)
        {
            WorldToGrid(wx, wz, out int gx, out int gz);
            if (Roads[gx, gz] == RoadType.BrickStone) return 1.35f;
            if (Bridges[gx, gz]) return 1.25f;
            float wear = DesireWear[gx, gz];
            float mudPenalty = 1.0f - 0.15f * Clamp01(mudFactor);
            return (1.0f + wear * 0.22f) * mudPenalty;
        }

        /// <summary>
        /// Organic Desire Path: villagers stepping across grass gently wear down trails over time,
        /// with soft radial bleed so footpaths look curved and natural.
        /// </summary>
        public void AddFootstepWear(float wx, float wz, float amount = 0.032f)
        {
            WorldToGrid(wx, wz, out int gx, out int gz);
            if (IsWater(gx, gz)) return;

            DesireWear[gx, gz] = Clamp01(DesireWear[gx, gz] + amount);
            float side = amount * 0.35f;
            if (InBounds(gx + 1, gz) && !IsWater(gx + 1, gz)) DesireWear[gx + 1, gz] = Clamp01(DesireWear[gx + 1, gz] + side);
            if (InBounds(gx - 1, gz) && !IsWater(gx - 1, gz)) DesireWear[gx - 1, gz] = Clamp01(DesireWear[gx - 1, gz] + side);
            if (InBounds(gx, gz + 1) && !IsWater(gx, gz + 1)) DesireWear[gx, gz + 1] = Clamp01(DesireWear[gx, gz + 1] + side);
            if (InBounds(gx, gz - 1) && !IsWater(gx, gz - 1)) DesireWear[gx, gz - 1] = Clamp01(DesireWear[gx, gz - 1] + side);
            WearMapDirty = true;
        }

        public void DecayUnusedPaths(float deltaAmount)
        {
            if (deltaAmount <= 0f) return;
            bool changed = false;
            for (int z = 0; z < GridSize; z++)
            {
                for (int x = 0; x < GridSize; x++)
                {
                    if (DesireWear[x, z] > 0.001f && Roads[x, z] == RoadType.None)
                    {
                        DesireWear[x, z] = Math.Max(0f, DesireWear[x, z] - deltaAmount);
                        changed = true;
                    }
                }
            }
            if (changed) WearMapDirty = true;
        }

        public bool PaintStoneRoad(float wx, float wz, int brushRadiusCells = 0)
        {
            WorldToGrid(wx, wz, out int cx, out int cz);
            bool paintedAny = false;
            for (int dz = -brushRadiusCells; dz <= brushRadiusCells; dz++)
            {
                for (int dx = -brushRadiusCells; dx <= brushRadiusCells; dx++)
                {
                    int gx = cx + dx;
                    int gz = cz + dz;
                    if (!InBounds(gx, gz) || IsWater(gx, gz)) continue;
                    if (Roads[gx, gz] != RoadType.BrickStone)
                    {
                        Roads[gx, gz] = RoadType.BrickStone;
                        DesireWear[gx, gz] = Math.Max(DesireWear[gx, gz], 0.65f);
                        paintedAny = true;
                    }
                }
            }
            if (paintedAny) WearMapDirty = true;
            return paintedAny;
        }

        public void FlattenFootprint(float wx, float wz, float radius)
        {
            float targetH = Math.Max(WaterLevel + 0.55f, SampleHeight(wx, wz));
            WorldToGrid(wx, wz, out int cx, out int cz);
            int r = (int)Math.Ceiling((radius + 2.5f) / CellSize);
            for (int dz = -r; dz <= r; dz++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    int gx = cx + dx;
                    int gz = cz + dz;
                    if (!InBounds(gx, gz) || IsWater(gx, gz)) continue;
                    Vec2f p = GridToWorld(gx, gz);
                    float dist = p.DistanceTo(new Vec2f(wx, wz));
                    if (dist <= radius + 2.2f)
                    {
                        float blend = 1f - SmoothStep(radius * 0.7f, radius + 2.2f, dist);
                        Heights[gx, gz] = Lerp(Heights[gx, gz], targetH, blend * 0.85f);
                    }
                }
            }
            TerrainDirty = true;
        }

        public void SetFootprintBlocked(float wx, float wz, float radius, bool blocked)
        {
            WorldToGrid(wx, wz, out int cx, out int cz);
            int r = Math.Max(1, (int)Math.Floor((radius - 0.6f) / CellSize));
            for (int dz = -r; dz <= r; dz++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    int gx = cx + dx;
                    int gz = cz + dz;
                    if (!InBounds(gx, gz)) continue;
                    Vec2f p = GridToWorld(gx, gz);
                    if (p.DistanceTo(new Vec2f(wx, wz)) <= Math.Max(0.8f, radius - 0.8f))
                        Blocked[gx, gz] = blocked;
                }
            }
        }

        public void ClearNodesInRadius(float wx, float wz, float radius)
        {
            float rSq = radius * radius;
            for (int i = ResourceNodes.Count - 1; i >= 0; i--)
            {
                float dx = ResourceNodes[i].X - wx;
                float dz = ResourceNodes[i].Z - wz;
                if (dx * dx + dz * dz <= rSq)
                    ResourceNodes.RemoveAt(i);
            }
        }

        public WorldResourceNode FindNearestNode(float wx, float wz, WorldNodeType type, float maxRadius = 60f)
        {
            WorldResourceNode best = null;
            float bestSq = maxRadius * maxRadius;
            for (int i = 0; i < ResourceNodes.Count; i++)
            {
                var n = ResourceNodes[i];
                if (n.Type != type || n.IsDepleted) continue;
                float dx = n.X - wx;
                float dz = n.Z - wz;
                float dSq = dx * dx + dz * dz;
                if (dSq < bestSq)
                {
                    bestSq = dSq;
                    best = n;
                }
            }
            return best;
        }

        /// <summary>
        /// Weighted A* pathfinder that naturally prefers Desire Paths, Wooden Bridges, and Stone/Brick village roads!
        /// Uses reusable generation-stamped scratch buffers for fast, low-GC performance with 200+ villagers.
        /// </summary>
        public List<Vec2f> FindPath(Vec2f start, Vec2f goal, int maxIterations = 900)
        {
            WorldToGrid(start.X, start.Z, out int sx, out int sz);
            WorldToGrid(goal.X, goal.Z, out int gx, out int gz);

            if (sx == gx && sz == gz)
                return new List<Vec2f> { goal };

            if (++_searchStamp >= int.MaxValue - 2)
            {
                Array.Clear(_visitedStamp, 0, _visitedStamp.Length);
                Array.Clear(_closedStamp, 0, _closedStamp.Length);
                _searchStamp = 1;
            }
            int stamp = _searchStamp;

            int startIdx = sz * GridSize + sx;
            int goalIdx = gz * GridSize + gx;
            _visitedStamp[startIdx] = stamp;
            _gScore[startIdx] = 0f;
            _cameFrom[startIdx] = -1;

            _openHeap.Clear();
            _openHeap.Push(startIdx, Heuristic(sx, sz, gx, gz));

            int bestIdx = startIdx;
            float bestH = Heuristic(sx, sz, gx, gz);
            int iterations = 0;

            while (_openHeap.Count > 0 && iterations++ < maxIterations)
            {
                int cur = _openHeap.Pop();
                if (cur == goalIdx)
                {
                    bestIdx = cur;
                    break;
                }
                if (_closedStamp[cur] == stamp) continue;
                _closedStamp[cur] = stamp;

                int cx = cur % GridSize;
                int cz = cur / GridSize;
                float hCur = Heuristic(cx, cz, gx, gz);
                if (hCur < bestH)
                {
                    bestH = hCur;
                    bestIdx = cur;
                }

                float hCurCell = Bridges[cx, cz] ? Math.Max(WaterLevel + 0.65f, Heights[cx, cz]) : Heights[cx, cz];
                float curG = _gScore[cur];

                for (int d = 0; d < 8; d++)
                {
                    int nx = cx + NeighborDx[d];
                    int nz = cz + NeighborDz[d];
                    if (!InBounds(nx, nz)) continue;

                    int nIdx = nz * GridSize + nx;
                    if (_closedStamp[nIdx] == stamp) continue;

                    bool isBridgeCell = Bridges[nx, nz];
                    if (IsWater(nx, nz) && !isBridgeCell && nIdx != goalIdx) continue;
                    if (Blocked[nx, nz] && nIdx != goalIdx && nIdx != startIdx) continue;

                    // Path preference: Stone/Brick roads, Bridges & Desire Paths lower traversal cost
                    float terrainMult = Roads[nx, nz] == RoadType.BrickStone
                        ? 0.58f
                        : (isBridgeCell ? 0.65f : (1.0f - DesireWear[nx, nz] * 0.34f));

                    float hNextCell = isBridgeCell ? Math.Max(WaterLevel + 0.65f, Heights[nx, nz]) : Heights[nx, nz];
                    float slopeCost = Math.Abs(hNextCell - hCurCell) * 0.35f;
                    float tentativeG = curG + NeighborBaseCosts[d] * terrainMult + slopeCost;

                    float existingG = _visitedStamp[nIdx] == stamp ? _gScore[nIdx] : float.MaxValue;
                    if (tentativeG < existingG)
                    {
                        _visitedStamp[nIdx] = stamp;
                        _cameFrom[nIdx] = cur;
                        _gScore[nIdx] = tentativeG;
                        float f = tentativeG + Heuristic(nx, nz, gx, gz) * 0.92f;
                        _openHeap.Push(nIdx, f);
                    }
                }
            }

            var path = new List<Vec2f>();
            int trace = bestIdx;
            int safety = 0;
            while (trace != -1 && trace != startIdx && safety++ < 512)
            {
                int px = trace % GridSize;
                int pz = trace / GridSize;
                path.Add(GridToWorld(px, pz));
                trace = _visitedStamp[trace] == stamp ? _cameFrom[trace] : -1;
            }
            path.Reverse();
            if (bestIdx == goalIdx)
            {
                if (path.Count == 0 || path[path.Count - 1].DistanceTo(goal) > 0.6f)
                    path.Add(goal);
            }
            else if (path.Count == 0 && (!IsWaterAtWorld(goal.X, goal.Z) || IsBridgeAtWorld(goal.X, goal.Z)))
            {
                path.Add(goal);
            }
            return path;
        }

        private static float Heuristic(int x0, int z0, int x1, int z1)
        {
            float dx = x1 - x0;
            float dz = z1 - z0;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        private static float Fbm(float x, float z, int octaves)
        {
            float total = 0f;
            float amp = 0.5f;
            float freq = 1f;
            float norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                total += ValueNoise(x * freq, z * freq) * amp;
                norm += amp;
                amp *= 0.5f;
                freq *= 2.02f;
            }
            return norm > 0f ? total / norm : 0f;
        }

        private static float ValueNoise(float x, float z)
        {
            int ix = (int)Math.Floor(x);
            int iz = (int)Math.Floor(z);
            float fx = x - ix;
            float fz = z - iz;
            float u = fx * fx * (3f - 2f * fx);
            float v = fz * fz * (3f - 2f * fz);

            float a = Hash(ix, iz);
            float b = Hash(ix + 1, iz);
            float c = Hash(ix, iz + 1);
            float d = Hash(ix + 1, iz + 1);
            return Lerp(Lerp(a, b, u), Lerp(c, d, u), v);
        }

        private static float Hash(int x, int z)
        {
            unchecked
            {
                int h = x * 374761393 + z * 668265263;
                h = (h ^ (h >> 13)) * 1274126177;
                h ^= (h >> 16);
                return (h & 0x7fffffff) / (float)0x7fffffff;
            }
        }

        private static float SmoothStep(float e0, float e1, float x)
        {
            float span = e1 - e0;
            if (Math.Abs(span) < 1e-6f) return x >= e1 ? 1f : 0f;
            float t = Clamp01((x - e0) / span);
            return t * t * (3f - 2f * t);
        }

        private static float Lerp(float a, float b, float t) => a + (b - a) * t;
        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
        private static float Clamp(float v, float min, float max) => v < min ? min : (v > max ? max : v);

        private sealed class MinHeap
        {
            private readonly List<(int node, float prio)> _items = new List<(int, float)>(256);
            public int Count => _items.Count;

            public void Clear() => _items.Clear();

            public void Push(int node, float prio)
            {
                _items.Add((node, prio));
                int i = _items.Count - 1;
                while (i > 0)
                {
                    int p = (i - 1) >> 1;
                    if (_items[p].prio <= _items[i].prio) break;
                    (_items[p], _items[i]) = (_items[i], _items[p]);
                    i = p;
                }
            }

            public int Pop()
            {
                int root = _items[0].node;
                int last = _items.Count - 1;
                _items[0] = _items[last];
                _items.RemoveAt(last);
                int i = 0;
                while (true)
                {
                    int l = (i << 1) + 1;
                    int r = l + 1;
                    int s = i;
                    if (l < _items.Count && _items[l].prio < _items[s].prio) s = l;
                    if (r < _items.Count && _items[r].prio < _items[s].prio) s = r;
                    if (s == i) break;
                    (_items[i], _items[s]) = (_items[s], _items[i]);
                    i = s;
                }
                return root;
            }
        }
    }
}
