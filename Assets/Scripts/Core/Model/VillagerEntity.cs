using System;
using System.Collections.Generic;

namespace WhereKingdomsGrow.Core.Model
{
    [Serializable]
    public class VillagerEntity
    {
        public int Id;
        public string Name;
        public string FamilySurname;
        public bool IsFemale;
        public int Age; // In years (grows gently over seasons)

        // Family & generations
        public int PartnerVillagerId = -1;
        public int ParentIdA = -1;
        public int ParentIdB = -1;

        public bool IsChild => Age < 14;
        public bool IsElder => Age >= 60;

        public int HomeBuildingId = -1;
        public int JobBuildingId = -1;
        public JobType Job = JobType.Laborer;

        public float X;
        public float Z;
        public float FacingY;

        public VillagerState State = VillagerState.Idle;
        public VillagerEmotion Emotion = VillagerEmotion.Content;
        public float StateTimer;

        // Needs (0..100, higher is better)
        public float Hunger = 86f;    // 100 = full, <35 = hungry
        public float Warmth = 90f;    // 100 = cozy, <35 = cold
        public float Rest = 92f;      // 100 = rested, <28 = tired
        public float Happiness = 78f; // 0..100 overall mood
        public float Health = 100f;

        public bool HasWarmCoat;
        public bool HasTools;
        public bool IsMilitiaActive;

        // Physical hauling visual
        public bool IsCarrying;
        public ResourceType CarriedResource;
        public int CarriedAmount;

        // Task & pathing
        public int TargetBuildingId = -1;
        public int TargetNodeId = -1;
        public int TargetThreatId = -1;
        public Vec2f MoveTarget;
        [NonSerialized] public List<Vec2f> Path = new List<Vec2f>();
        [NonSerialized] public int PathIndex;
        [NonSerialized] public float FootstepAccum;
        [NonSerialized] public bool HasPendingPathRequest;

        // Personal daily life journal (shown in Villager Inspector!)
        public List<string> LifeLog = new List<string>();

        public Vec2f Position => new Vec2f(X, Z);

        public void AddLog(string entry)
        {
            if (LifeLog.Count > 0 && LifeLog[LifeLog.Count - 1] == entry) return;
            LifeLog.Add(entry);
            if (LifeLog.Count > 12)
                LifeLog.RemoveAt(0);
        }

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
