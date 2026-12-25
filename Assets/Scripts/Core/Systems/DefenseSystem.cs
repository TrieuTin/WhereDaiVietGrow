using System;
using WhereKingdomsGrow.Core.Model;

namespace WhereKingdomsGrow.Core.Systems
{
    /// <summary>
    /// Optional Light Defense system:
    /// - When PeacefulMode is true, zero threats ever appear.
    /// - When Light Defense is enabled, provides early warning before occasional forest wolves or
    ///   small bandits appear; Watchtowers auto-fire arrows, Bamboo Palisades slow intruders, and
    ///   Rallied Militia defend gently. Buildings are never destroyed permanently.
    /// </summary>
    public class DefenseSystem
    {
        public bool PeacefulMode { get; set; } = false;
        public bool MilitiaRallied { get; set; } = false;
        public float WarningSecondsRemaining { get; set; } = 0f;
        public ThreatType PendingThreatType { get; set; } = ThreatType.ForestWolf;
        public int PendingThreatCount { get; set; } = 0;

        private float _raidCooldown = 190f; // Generous peaceful grace period on startup

        public void Reset(bool peacefulMode)
        {
            PeacefulMode = peacefulMode;
            MilitiaRallied = false;
            WarningSecondsRemaining = 0f;
            PendingThreatType = ThreatType.ForestWolf;
            PendingThreatCount = 0;
            _raidCooldown = 190f;
        }

        public void SetPeacefulMode(WorldSimulation sim, bool peaceful)
        {
            PeacefulMode = peaceful;
            if (peaceful)
            {
                sim.Threats.Clear();
                WarningSecondsRemaining = 0f;
                PendingThreatCount = 0;
                MilitiaRallied = false;
                sim.NotifyToast("Đã bật Chế độ Hòa bình — làng hoàn toàn yên ả.");
            }
            else
            {
                _raidCooldown = Math.Max(_raidCooldown, 90f);
                sim.NotifyToast("Đã bật Phòng thủ nhẹ — đôi khi có sói rừng hoặc trộm nhỏ (có cảnh báo trước).");
            }
        }

        public void ToggleMilitiaRally(WorldSimulation sim, bool active)
        {
            if (PeacefulMode && active)
            {
                MilitiaRallied = false;
                return;
            }
            MilitiaRallied = active;
            if (active)
            {
                sim.NotifyToast("Trống làng nổi lên! Triệu tập Dân binh giữ xóm!");
                sim.NotifySfx("rally_drum");
            }
            else
            {
                sim.NotifyToast("Thu quân Dân binh — dân làng quay lại công việc thường ngày.");
            }
        }

        public void TriggerLightIncidentNow(WorldSimulation sim, ThreatType type, int count)
        {
            if (PeacefulMode)
            {
                if (sim.Threats.Count > 0) sim.Threats.Clear();
                WarningSecondsRemaining = 0f;
                PendingThreatCount = 0;
                MilitiaRallied = false;
                return;
            }
            PendingThreatType = type;
            PendingThreatCount = Math.Max(1, count);
            WarningSecondsRemaining = 14f;
            string label = type == ThreatType.ForestWolf ? "bầy sói rừng" : "nhóm trộm vặt";
            sim.NotifyToast($"Cảnh báo sớm: Phát hiện {label} ({PendingThreatCount}) gần bìa rừng! Hãy chuẩn bị Chòi canh hoặc Triệu tập Dân binh.");
            sim.NotifySfx("rally_drum");
        }

        public void Tick(WorldSimulation sim, float dt)
        {
            // Advance flying arrow visuals
            for (int i = sim.ActiveArrows.Count - 1; i >= 0; i--)
            {
                sim.ActiveArrows[i].Age += dt;
                if (sim.ActiveArrows[i].Age >= sim.ActiveArrows[i].Duration)
                    sim.ActiveArrows.RemoveAt(i);
            }

            if (PeacefulMode)
            {
                if (sim.Threats.Count > 0) sim.Threats.Clear();
                WarningSecondsRemaining = 0f;
                PendingThreatCount = 0;
                MilitiaRallied = false;
                return;
            }

            // 1. Schedule occasional light threat only once village has grown slightly
            if (sim.Threats.Count == 0 && WarningSecondsRemaining <= 0f && sim.Villagers.Count >= 6)
            {
                _raidCooldown -= dt;
                if (_raidCooldown <= 0f)
                {
                    _raidCooldown = 165f + (float)sim.Rng.NextDouble() * 90f;
                    ThreatType t = (sim.CurrentTier == VillageTier.PioneerCamp || sim.Rng.NextDouble() < 0.55)
                        ? ThreatType.ForestWolf
                        : ThreatType.SmallBandit;
                    int cnt = Math.Min(3, 1 + (int)sim.CurrentTier);
                    TriggerLightIncidentNow(sim, t, cnt);
                }
            }

            // 2. Early warning countdown -> spawn threats at valley perimeter
            if (WarningSecondsRemaining > 0f)
            {
                WarningSecondsRemaining -= dt;
                if (WarningSecondsRemaining <= 0f)
                {
                    SpawnThreats(sim, PendingThreatType, PendingThreatCount);
                    PendingThreatCount = 0;
                }
            }

            // 3. Watchtower automatic arrow defense!
            TickWatchtowers(sim, dt);

            // 4. Move & resolve active threats gently
            TickThreats(sim, dt);

            // Auto stand-down militia once valley is calm again
            if (MilitiaRallied && sim.Threats.Count == 0 && WarningSecondsRemaining <= 0f)
            {
                MilitiaRallied = false;
                sim.NotifyToast("Làng đã bình yên! Dân binh tự trở về ruộng đồng.");
            }
        }

        private void SpawnThreats(WorldSimulation sim, ThreatType type, int count)
        {
            double angle = sim.Rng.NextDouble() * Math.PI * 2.0;
            float center = WorldGrid.WorldSize * 0.5f;
            float edgeR = WorldGrid.WorldSize * 0.42f;
            float baseX = Math.Max(10f, Math.Min(WorldGrid.WorldSize - 10f, center + (float)Math.Cos(angle) * edgeR));
            float baseZ = Math.Max(10f, Math.Min(WorldGrid.WorldSize - 10f, center + (float)Math.Sin(angle) * edgeR));

            for (int i = 0; i < count; i++)
            {
                float sx = Math.Max(8f, Math.Min(WorldGrid.WorldSize - 8f, baseX + (i - 1) * 2.5f));
                float sz = Math.Max(8f, Math.Min(WorldGrid.WorldSize - 8f, baseZ + (i % 2) * 2.5f));
                if (sim.Grid.IsWaterAtWorld(sx, sz))
                {
                    sx = Math.Max(8f, Math.Min(WorldGrid.WorldSize - 8f, center + (float)Math.Cos(angle + 0.5) * (edgeR - 12f)));
                    sz = Math.Max(8f, Math.Min(WorldGrid.WorldSize - 8f, center + (float)Math.Sin(angle + 0.5) * (edgeR - 12f)));
                }
                float maxHp = type == ThreatType.ForestWolf ? 42f : 58f;
                sim.Threats.Add(new ThreatEntity
                {
                    Id = sim.AllocateId(),
                    Type = type,
                    X = sx,
                    Z = sz,
                    Health = maxHp,
                    MaxHealth = maxHp,
                    SpawnEdge = new Vec2f(sx, sz)
                });
            }
        }

        private void TickWatchtowers(WorldSimulation sim, float dt)
        {
            if (sim.Threats.Count == 0) return;

            for (int i = 0; i < sim.Buildings.Count; i++)
            {
                var b = sim.Buildings[i];
                if (!b.IsConstructed || !b.Definition.IsDefenseTower) continue;

                b.TowerAttackCooldown = Math.Max(0f, b.TowerAttackCooldown - dt);
                if (b.TowerAttackCooldown > 0f) continue;

                // Watchtower works fastest with guards, still keeps minimal lookout when unmanned
                float range = b.AssignedWorkerIds.Count > 0 ? 28f : 18f;
                float damage = b.AssignedWorkerIds.Count > 0 ? 18f : 9f;
                var target = sim.FindNearestThreat(b.Position);
                if (target != null && b.Position.DistanceTo(target.Position) <= range)
                {
                    target.Health -= damage;
                    b.TowerAttackCooldown = b.AssignedWorkerIds.Count > 0 ? 1.35f : 2.6f;
                    sim.ActiveArrows.Add(new ArrowProjectileEvent
                    {
                        From = b.Position,
                        To = target.Position,
                        Age = 0f,
                        Duration = 0.42f
                    });
                    sim.NotifySfx("arrow");
                }
            }
        }

        private void TickThreats(WorldSimulation sim, float dt)
        {
            for (int i = sim.Threats.Count - 1; i >= 0; i--)
            {
                var t = sim.Threats[i];
                if (t.IsDefeated)
                {
                    // Return any stolen food when chased off!
                    if (t.StolenFood > 0)
                        sim.Inventory.Add(ResourceType.RawFood, t.StolenFood);
                    if (t.Type == ThreatType.ForestWolf)
                        sim.Inventory.Add(ResourceType.RawFood, 3);
                    sim.Threats.RemoveAt(i);
                    continue;
                }

                // Retreat if wounded below 30% or already stole a tiny bundle
                if (t.Health < t.MaxHealth * 0.3f || t.StolenFood >= 4)
                    t.IsRetreating = true;

                Vec2f dest;
                BuildingInstance targetB = null;
                if (t.IsRetreating)
                {
                    dest = t.SpawnEdge;
                    if (t.Position.DistanceTo(dest) < 4.5f)
                    {
                        sim.Threats.RemoveAt(i);
                        continue;
                    }
                }
                else
                {
                    targetB = sim.FindNearestBuilding(t.Position, b => b.IsConstructed && (b.Type == BuildingType.Storehouse || b.Type == BuildingType.Campfire || b.Type == BuildingType.ThatchHut));
                    if (targetB == null)
                    {
                        t.IsRetreating = true;
                        continue;
                    }
                    dest = targetB.Position;
                }

                float dx = dest.X - t.X;
                float dz = dest.Z - t.Z;
                float dist = (float)Math.Sqrt(dx * dx + dz * dz);

                // Bamboo Palisades gently slow nearby intruders!
                bool slowedByPalisade = IsNearPalisade(sim, t.Position);
                float speed = (t.Type == ThreatType.ForestWolf ? 3.5f : 2.8f) * (slowedByPalisade ? 0.35f : 1.0f);

                if (!t.IsRetreating && targetB != null && dist <= targetB.Definition.FootprintRadius + 1.8f)
                {
                    t.AttackCooldown -= dt;
                    if (t.AttackCooldown <= 0f)
                    {
                        t.AttackCooldown = 2.0f;
                        // Gentle cozy rule: NEVER destroy buildings! Max minor integrity dip + small food steal
                        targetB.Integrity = Math.Max(70f, targetB.Integrity - 6f);
                        if (sim.Inventory.TryConsume(ResourceType.RawFood, 2) || sim.Inventory.TryConsume(ResourceType.Rice, 2))
                            t.StolenFood += 2;
                        else
                            t.StolenFood += 2; // Leave soon even if nothing to steal
                    }
                }
                else if (dist > 0.1f)
                {
                    t.X = Math.Max(2f, Math.Min(WorldGrid.WorldSize - 2f, t.X + (dx / dist) * speed * dt));
                    t.Z = Math.Max(2f, Math.Min(WorldGrid.WorldSize - 2f, t.Z + (dz / dist) * speed * dt));
                    t.FacingY = (float)(Math.Atan2(dx, dz) * 180.0 / Math.PI);
                }
            }
        }

        private bool IsNearPalisade(WorldSimulation sim, Vec2f pos)
        {
            for (int i = 0; i < sim.Buildings.Count; i++)
            {
                var b = sim.Buildings[i];
                if (!b.IsConstructed || !b.Definition.IsPalisade) continue;
                if (b.Position.SqrDistanceTo(pos) <= 25f) // 5m radius
                    return true;
            }
            return false;
        }
    }
}
