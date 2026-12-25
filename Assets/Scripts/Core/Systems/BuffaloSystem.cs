using System;
using System.Collections.Generic;
using WhereKingdomsGrow.Core.Model;

namespace WhereKingdomsGrow.Core.Systems
{
    /// <summary>
    /// Simulates village water buffaloes owned by constructed BuffaloBarns:
    /// - Priority A: Heavy ox-cart hauling (up to 9 units = 3x normal villager carry) to construction/upgrade sites.
    /// - Priority B: Plowing constructed Rice Paddies in Spring/Summer/Autumn (+20% crop growth, +35% harvest yield).
    /// - Fallback: Peaceful grazing near home BuffaloBarn in Winter or when idle.
    /// Pure C# (no UnityEngine dependency).
    /// </summary>
    public class BuffaloSystem
    {
        public const int BuffaloesPerBarn = 2;
        public const int HeavyHaulCapacity = 9; // 3x normal villager 3-unit hand carry
        private const float BaseBuffaloSpeed = 2.65f;

        private float _reconcileTimer = 2f;

        public void EnsureBuffaloesForBarn(WorldSimulation sim, BuildingInstance barn)
        {
            if (sim == null || barn == null || !barn.IsConstructed || !barn.Definition.IsBuffaloBarn)
                return;

            int existing = 0;
            for (int i = 0; i < sim.Buffaloes.Count; i++)
            {
                if (sim.Buffaloes[i].BarnBuildingId == barn.Id)
                    existing++;
            }

            if (existing >= BuffaloesPerBarn) return;

            Vec2f entry = barn.GetEntryPoint();
            for (int idx = existing; idx < BuffaloesPerBarn; idx++)
            {
                float side = idx == 0 ? -1.4f : 1.4f;
                float rad = barn.RotationY * (float)(Math.PI / 180.0);
                float cosR = (float)Math.Cos(rad);
                float sinR = (float)Math.Sin(rad);
                float sx = Clamp(entry.X + cosR * side, 6f, WorldGrid.WorldSize - 6f);
                float sz = Clamp(entry.Z - sinR * side, 6f, WorldGrid.WorldSize - 6f);
                if (sim.Grid.IsWaterAtWorld(sx, sz))
                {
                    sx = Clamp(barn.X + side, 6f, WorldGrid.WorldSize - 6f);
                    sz = Clamp(barn.Z, 6f, WorldGrid.WorldSize - 6f);
                }

                sim.Buffaloes.Add(new BuffaloEntity
                {
                    Id = sim.AllocateId(),
                    BarnBuildingId = barn.Id,
                    X = sx,
                    Z = sz,
                    FacingY = barn.RotationY,
                    AssignedFarmId = -1,
                    TargetBuildingId = -1,
                    StateTimer = 0f
                });
            }
        }

        public void RemoveBuffaloesForBarn(WorldSimulation sim, int barnBuildingId)
        {
            if (sim == null) return;
            for (int i = sim.Buffaloes.Count - 1; i >= 0; i--)
            {
                var buf = sim.Buffaloes[i];
                if (buf.BarnBuildingId != barnBuildingId) continue;

                if (buf.IsCarrying && buf.CarriedAmount > 0)
                {
                    sim.Inventory.AddUnclamped(buf.CarriedResource, buf.CarriedAmount);
                    buf.IsCarrying = false;
                    buf.CarriedAmount = 0;
                }
                sim.Buffaloes.RemoveAt(i);
            }
        }

        public void ReconcileBarns(WorldSimulation sim)
        {
            if (sim == null) return;

            // Remove orphaned buffaloes whose barn no longer exists or is unconstructed,
            // and sanitize dangling farm/construction target references on active buffaloes.
            for (int i = sim.Buffaloes.Count - 1; i >= 0; i--)
            {
                var buf = sim.Buffaloes[i];
                var barn = sim.GetBuildingById(buf.BarnBuildingId);
                if (barn == null || !barn.IsConstructed || !barn.Definition.IsBuffaloBarn)
                {
                    if (buf.IsCarrying && buf.CarriedAmount > 0)
                        sim.Inventory.AddUnclamped(buf.CarriedResource, buf.CarriedAmount);
                    sim.Buffaloes.RemoveAt(i);
                    continue;
                }

                if (buf.AssignedFarmId != -1)
                {
                    var farm = sim.GetBuildingById(buf.AssignedFarmId);
                    if (farm == null || !farm.IsConstructed || !farm.Definition.IsFarm)
                        buf.AssignedFarmId = -1;
                }

                if (buf.TargetBuildingId != -1)
                {
                    var site = sim.GetBuildingById(buf.TargetBuildingId);
                    if (site == null || (site.IsConstructed && !site.IsUpgrading))
                    {
                        if (buf.IsCarrying && buf.CarriedAmount > 0)
                            sim.Inventory.AddUnclamped(buf.CarriedResource, buf.CarriedAmount);
                        buf.IsCarrying = false;
                        buf.CarriedAmount = 0;
                        buf.TargetBuildingId = -1;
                    }
                }
            }

            // Ensure every constructed BuffaloBarn owns its pair of buffaloes
            for (int i = 0; i < sim.Buildings.Count; i++)
            {
                var b = sim.Buildings[i];
                if (b.IsConstructed && b.Definition.IsBuffaloBarn)
                    EnsureBuffaloesForBarn(sim, b);
            }
        }

        public void Tick(WorldSimulation sim, float dt)
        {
            if (sim == null || dt <= 0f) return;

            _reconcileTimer -= dt;
            if (_reconcileTimer <= 0f)
            {
                _reconcileTimer = 3.0f;
                ReconcileBarns(sim);
            }

            for (int i = 0; i < sim.Buffaloes.Count; i++)
            {
                TickBuffalo(sim, sim.Buffaloes[i], dt);
            }
        }

        private void TickBuffalo(WorldSimulation sim, BuffaloEntity buf, float dt)
        {
            if (buf.Path == null)
                buf.Path = new List<Vec2f>();

            // 1. Continue walking along current path
            if (buf.PathIndex < buf.Path.Count)
            {
                if (StepAlongPath(sim, buf, dt))
                    return;
            }

            // 2. Active rest/plowing turn pause
            if (buf.StateTimer > 0f)
            {
                buf.StateTimer -= dt;
                if (buf.StateTimer > 0f)
                    return;
            }

            // 3. Deliver carried heavy construction cargo upon arrival
            if (buf.IsCarrying)
            {
                var site = sim.GetBuildingById(buf.TargetBuildingId);
                if (site != null && (!site.IsConstructed || site.IsUpgrading))
                {
                    float reach = site.Definition.FootprintRadius + (site.Definition.IsBridge ? 4.4f : 3.5f);
                    if (buf.Position.DistanceTo(site.Position) <= reach)
                    {
                        DeliverCargoToSite(sim, site, buf);
                        return;
                    }

                    NavigateBuffalo(sim, buf, GetApproachPoint(sim, site, buf.Position));
                    return;
                }

                // Site completed or removed before arrival -> return materials cleanly
                if (buf.CarriedAmount > 0)
                    sim.Inventory.AddUnclamped(buf.CarriedResource, buf.CarriedAmount);
                buf.IsCarrying = false;
                buf.CarriedAmount = 0;
                buf.TargetBuildingId = -1;
            }

            // 4. Priority A: Heavy Ox-Cart Hauling (up to 9 units = 3x villager carry)
            if (TryStartHeavyHaul(sim, buf))
                return;

            // 5. Priority B: Plowing Rice Paddy (+35% harvest yield & +20% growth) in Spring/Summer/Autumn
            if (sim.Time.CurrentSeason != Season.Winter)
            {
                if (TryPlowRicePaddy(sim, buf))
                    return;
            }
            else
            {
                buf.AssignedFarmId = -1;
            }

            // 6. Peaceful grazing around home BuffaloBarn
            GrazeNearBarn(sim, buf);
        }

        private bool TryStartHeavyHaul(WorldSimulation sim, BuffaloEntity buf)
        {
            BuildingInstance bestSite = null;
            MaterialRequirementProgress bestReq = null;
            float bestSq = float.MaxValue;

            for (int i = 0; i < sim.Buildings.Count; i++)
            {
                var b = sim.Buildings[i];
                if (b.IsConstructed && !b.IsUpgrading) continue;
                if (b.AllMaterialsDelivered || b.Materials == null) continue;

                MaterialRequirementProgress candidateReq = null;
                for (int m = 0; m < b.Materials.Count; m++)
                {
                    var req = b.Materials[m];
                    if (req.Remaining > 0 && sim.Inventory.Has(req.Type, 1))
                    {
                        candidateReq = req;
                        break;
                    }
                }
                if (candidateReq == null) continue;

                float dSq = buf.Position.SqrDistanceTo(b.Position);
                if (dSq < bestSq)
                {
                    bestSq = dSq;
                    bestSite = b;
                    bestReq = candidateReq;
                }
            }

            if (bestSite == null || bestReq == null)
                return false;

            int stock = sim.Inventory.Get(bestReq.Type);
            int carry = Math.Min(Math.Min(bestReq.Remaining, HeavyHaulCapacity), stock);
            if (carry <= 0 || !sim.Inventory.TryConsume(bestReq.Type, carry))
                return false;

            buf.IsCarrying = true;
            buf.CarriedResource = bestReq.Type;
            buf.CarriedAmount = carry;
            buf.TargetBuildingId = bestSite.Id;
            buf.AssignedFarmId = -1;

            NavigateBuffalo(sim, buf, GetApproachPoint(sim, bestSite, buf.Position));
            return true;
        }

        private void DeliverCargoToSite(WorldSimulation sim, BuildingInstance site, BuffaloEntity buf)
        {
            if (site.Materials != null)
            {
                for (int m = 0; m < site.Materials.Count; m++)
                {
                    var req = site.Materials[m];
                    if (req.Type == buf.CarriedResource && req.Remaining > 0)
                    {
                        int apply = Math.Min(req.Remaining, buf.CarriedAmount);
                        req.Delivered += apply;
                        buf.CarriedAmount -= apply;
                        break;
                    }
                }
            }

            if (buf.CarriedAmount > 0)
                sim.Inventory.AddUnclamped(buf.CarriedResource, buf.CarriedAmount);

            buf.IsCarrying = false;
            buf.CarriedAmount = 0;
            buf.TargetBuildingId = -1;
            buf.StateTimer = 1.0f;
            sim.NotifySfx("gather");
        }

        private bool TryPlowRicePaddy(WorldSimulation sim, BuffaloEntity buf)
        {
            BuildingInstance farm = sim.GetBuildingById(buf.AssignedFarmId);
            if (farm == null || !farm.IsConstructed || !farm.Definition.IsFarm)
            {
                buf.AssignedFarmId = -1;
                farm = FindBestRicePaddy(sim, buf);
                if (farm != null)
                    buf.AssignedFarmId = farm.Id;
            }

            if (farm == null)
                return false;

            // Pick a neat furrow waypoint across the rice paddy
            float offsetX = (float)(sim.Rng.NextDouble() * 4.8 - 2.4);
            float offsetZ = (float)(sim.Rng.NextDouble() * 4.8 - 2.4);
            Vec2f furrowTarget = new Vec2f(
                Clamp(farm.X + offsetX, 6f, WorldGrid.WorldSize - 6f),
                Clamp(farm.Z + offsetZ, 6f, WorldGrid.WorldSize - 6f));

            NavigateBuffalo(sim, buf, furrowTarget);
            buf.StateTimer = 1.8f;
            return true;
        }

        private BuildingInstance FindBestRicePaddy(WorldSimulation sim, BuffaloEntity buf)
        {
            BuildingInstance bestUnassigned = null;
            float bestUnassignedSq = float.MaxValue;
            BuildingInstance bestAny = null;
            float bestAnySq = float.MaxValue;

            var barn = sim.GetBuildingById(buf.BarnBuildingId);
            Vec2f anchor = barn != null ? barn.Position : buf.Position;

            for (int i = 0; i < sim.Buildings.Count; i++)
            {
                var b = sim.Buildings[i];
                if (!b.IsConstructed || !b.Definition.IsFarm) continue;

                float dSq = anchor.SqrDistanceTo(b.Position);
                if (dSq < bestAnySq)
                {
                    bestAnySq = dSq;
                    bestAny = b;
                }

                bool alreadyClaimed = false;
                for (int j = 0; j < sim.Buffaloes.Count; j++)
                {
                    if (sim.Buffaloes[j].Id != buf.Id && sim.Buffaloes[j].AssignedFarmId == b.Id)
                    {
                        alreadyClaimed = true;
                        break;
                    }
                }

                if (!alreadyClaimed && dSq < bestUnassignedSq)
                {
                    bestUnassignedSq = dSq;
                    bestUnassigned = b;
                }
            }

            return bestUnassigned ?? bestAny;
        }

        private void GrazeNearBarn(WorldSimulation sim, BuffaloEntity buf)
        {
            var barn = sim.GetBuildingById(buf.BarnBuildingId);
            float cx = barn != null ? barn.X : WorldGrid.WorldSize * 0.5f;
            float cz = barn != null ? barn.Z : WorldGrid.WorldSize * 0.5f;

            float angle = (float)(sim.Rng.NextDouble() * Math.PI * 2.0);
            float radius = 3.5f + (float)sim.Rng.NextDouble() * 4.5f;
            var target = new Vec2f(
                Clamp(cx + (float)Math.Cos(angle) * radius, 6f, WorldGrid.WorldSize - 6f),
                Clamp(cz + (float)Math.Sin(angle) * radius, 6f, WorldGrid.WorldSize - 6f));

            if (!sim.Grid.IsWaterAtWorld(target.X, target.Z))
                NavigateBuffalo(sim, buf, target);

            buf.StateTimer = 4.0f + (float)sim.Rng.NextDouble() * 3.0f;
        }

        private void NavigateBuffalo(WorldSimulation sim, BuffaloEntity buf, Vec2f goal)
        {
            buf.MoveTarget = goal;
            buf.HasMoveTarget = true;
            var path = sim.Grid.FindPath(buf.Position, goal, 500);
            buf.SetPath(path);
        }

        private bool StepAlongPath(WorldSimulation sim, BuffaloEntity buf, float dt)
        {
            if (buf.Path == null || buf.PathIndex >= buf.Path.Count)
                return false;

            Vec2f target = buf.Path[buf.PathIndex];
            float dx = target.X - buf.X;
            float dz = target.Z - buf.Z;
            float dist = (float)Math.Sqrt(dx * dx + dz * dz);

            var barn = sim.GetBuildingById(buf.BarnBuildingId);
            float herderBonus = (barn != null && barn.AssignedWorkerIds.Count > 0) ? 1.15f : 1.0f;
            float terrainMult = sim.Grid.GetMovementSpeedMultiplier(buf.X, buf.Z, sim.MudFactor);
            float step = BaseBuffaloSpeed * herderBonus * terrainMult * dt;

            if (dist <= step + 0.05f || dist <= 1e-5f)
            {
                buf.X = Clamp(target.X, 4f, WorldGrid.WorldSize - 4f);
                buf.Z = Clamp(target.Z, 4f, WorldGrid.WorldSize - 4f);
                buf.PathIndex++;
            }
            else
            {
                buf.X = Clamp(buf.X + (dx / dist) * step, 4f, WorldGrid.WorldSize - 4f);
                buf.Z = Clamp(buf.Z + (dz / dist) * step, 4f, WorldGrid.WorldSize - 4f);
                buf.FacingY = (float)(Math.Atan2(dx, dz) * 180.0 / Math.PI);
            }

            // Heavy hooves gently wear Desire Paths along ox-cart routes!
            buf.FootstepAccum += step;
            if (buf.FootstepAccum >= 1.6f)
            {
                buf.FootstepAccum = 0f;
                sim.Grid.AddFootstepWear(buf.X, buf.Z, buf.IsCarrying ? 0.045f : 0.022f);
            }

            return buf.PathIndex < buf.Path.Count;
        }

        private static Vec2f GetApproachPoint(WorldSimulation sim, BuildingInstance b, Vec2f fromPos)
        {
            if (!b.Definition.IsBridge)
                return b.GetEntryPoint();

            float rad = b.RotationY * (float)(Math.PI / 180.0);
            float sinR = (float)Math.Sin(rad);
            float cosR = (float)Math.Cos(rad);
            var endA = new Vec2f(b.X + sinR * 4.8f, b.Z + cosR * 4.8f);
            var endB = new Vec2f(b.X - sinR * 4.8f, b.Z - cosR * 4.8f);

            bool dryA = !sim.Grid.IsWaterAtWorld(endA.X, endA.Z);
            bool dryB = !sim.Grid.IsWaterAtWorld(endB.X, endB.Z);
            if (dryA && !dryB) return endA;
            if (dryB && !dryA) return endB;
            return fromPos.SqrDistanceTo(endA) <= fromPos.SqrDistanceTo(endB) ? endA : endB;
        }

        private static float Clamp(float v, float min, float max) => v < min ? min : (v > max ? max : v);
    }
}
