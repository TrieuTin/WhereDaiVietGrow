using System;
using System.Collections.Generic;

namespace WhereKingdomsGrow.Core.Model
{
    [Serializable]
    public class BuffaloEntity
    {
        public int Id;
        public int BarnBuildingId;
        public float X;
        public float Z;
        public float FacingY;
        public int AssignedFarmId = -1;
        public int TargetBuildingId = -1;
        public bool IsCarrying;
        public ResourceType CarriedResource;
        public int CarriedAmount;
        public float StateTimer;

        [NonSerialized] public Vec2f MoveTarget;
        [NonSerialized] public bool HasMoveTarget;
        [NonSerialized] public List<Vec2f> Path = new List<Vec2f>();
        [NonSerialized] public int PathIndex;
        [NonSerialized] public float FootstepAccum;

        public Vec2f Position => new Vec2f(X, Z);

        public void SetPath(List<Vec2f> newPath)
        {
            Path = newPath ?? new List<Vec2f>();
            PathIndex = 0;
        }

        public void ClearPath()
        {
            if (Path != null) Path.Clear();
            PathIndex = 0;
        }
    }
}
