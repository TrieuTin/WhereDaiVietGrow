using System;
using System.Collections.Generic;

namespace WhereKingdomsGrow.Core.Model
{
    [Serializable]
    public class MaterialRequirementProgress
    {
        public ResourceType Type;
        public int Required;
        public int Delivered;
        public int Remaining => Math.Max(0, Required - Delivered);
    }

    [Serializable]
    public class BuildingInstance
    {
        public int Id;
        public BuildingType Type;
        public float X;
        public float Z;
        public float RotationY;

        // Stage-by-stage construction & upgrade
        public bool IsConstructed;
        public bool IsUpgrading;
        public float BuildWorkDone;
        public float BuildWorkRequired;
        public List<MaterialRequirementProgress> Materials = new List<MaterialRequirementProgress>();

        // Workers & residents
        public int DesiredWorkers;
        public List<int> AssignedWorkerIds = new List<int>();
        public List<int> ResidentIds = new List<int>();

        // Production & Rice Paddy seasonal farming
        public float ProductionProgress;
        public float CropGrowth;          // 0..1 for RicePaddy
        public float LocalSoilFertility;  // 0.2..1.0
        public bool IsCropPlanted;

        // Warmth, Durability & Defense
        public float Integrity = 100f;    // Light raids may gently damage, cheaply repaired
        public float FirewoodFuel = 12f;  // Home/campfire warmth buffer
        public float TowerAttackCooldown;

        public BuildingDefinition Definition => BuildingCatalog.Get(Type);
        public Vec2f Position => new Vec2f(X, Z);

        public bool AllMaterialsDelivered
        {
            get
            {
                if (Materials == null) return true;
                for (int i = 0; i < Materials.Count; i++)
                {
                    if (Materials[i].Delivered < Materials[i].Required) return false;
                }
                return true;
            }
        }

        public float ConstructionRatio
        {
            get
            {
                if (IsConstructed && !IsUpgrading) return 1f;
                float matReq = 0f, matDel = 0f;
                if (Materials != null)
                {
                    for (int i = 0; i < Materials.Count; i++)
                    {
                        matReq += Materials[i].Required;
                        matDel += Materials[i].Delivered;
                    }
                }
                float matRatio = matReq > 0f ? (matDel / matReq) : 1f;
                float workRatio = BuildWorkRequired > 0f ? Math.Min(1f, BuildWorkDone / BuildWorkRequired) : 1f;
                return matRatio * 0.35f + workRatio * 0.65f;
            }
        }

        /// <summary>
        /// 0 = staked earth site, 1 = bamboo/timber frame, 2 = completed structure.
        /// </summary>
        public int VisualStage
        {
            get
            {
                if (IsConstructed && !IsUpgrading) return 2;
                float r = ConstructionRatio;
                if (r < 0.38f) return 0;
                return 1;
            }
        }

        public Vec2f GetEntryPoint()
        {
            float rad = RotationY * (float)(Math.PI / 180.0);
            float dist = Definition.FootprintRadius + 1.1f;
            float ex = X + (float)Math.Sin(rad) * dist;
            float ez = Z + (float)Math.Cos(rad) * dist;
            ex = ex < 2f ? 2f : (ex > WorldGrid.WorldSize - 2f ? WorldGrid.WorldSize - 2f : ex);
            ez = ez < 2f ? 2f : (ez > WorldGrid.WorldSize - 2f ? WorldGrid.WorldSize - 2f : ez);
            return new Vec2f(ex, ez);
        }
    }
}
