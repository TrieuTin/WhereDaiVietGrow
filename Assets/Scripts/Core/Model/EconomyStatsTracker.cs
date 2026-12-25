using System;

namespace WhereKingdomsGrow.Core.Model
{
    /// <summary>
    /// Tracks seasonal resource production & consumption totals across all ResourceTypes
    /// so UI EconomyStatsWidget can display clear current vs last season net balances.
    /// Pure C# (no UnityEngine dependency).
    /// </summary>
    [Serializable]
    public class EconomyStatsTracker
    {
        public int[] CurrentSeasonProduced = new int[ResourceInventory.AllTypes.Length];
        public int[] CurrentSeasonConsumed = new int[ResourceInventory.AllTypes.Length];
        public int[] LastSeasonProduced = new int[ResourceInventory.AllTypes.Length];
        public int[] LastSeasonConsumed = new int[ResourceInventory.AllTypes.Length];

        private void EnsureArraySizes()
        {
            int len = ResourceInventory.AllTypes.Length;
            if (CurrentSeasonProduced == null || CurrentSeasonProduced.Length != len)
                CurrentSeasonProduced = new int[len];
            if (CurrentSeasonConsumed == null || CurrentSeasonConsumed.Length != len)
                CurrentSeasonConsumed = new int[len];
            if (LastSeasonProduced == null || LastSeasonProduced.Length != len)
                LastSeasonProduced = new int[len];
            if (LastSeasonConsumed == null || LastSeasonConsumed.Length != len)
                LastSeasonConsumed = new int[len];
        }

        public void RecordProduced(ResourceType type, int amount)
        {
            if (amount <= 0) return;
            EnsureArraySizes();
            int idx = (int)type;
            if (idx >= 0 && idx < CurrentSeasonProduced.Length)
                CurrentSeasonProduced[idx] += amount;
        }

        public void RecordConsumed(ResourceType type, int amount)
        {
            if (amount <= 0) return;
            EnsureArraySizes();
            int idx = (int)type;
            if (idx >= 0 && idx < CurrentSeasonConsumed.Length)
                CurrentSeasonConsumed[idx] += amount;
        }

        public void RotateSeason()
        {
            EnsureArraySizes();
            int len = ResourceInventory.AllTypes.Length;
            Array.Copy(CurrentSeasonProduced, LastSeasonProduced, len);
            Array.Copy(CurrentSeasonConsumed, LastSeasonConsumed, len);
            Array.Clear(CurrentSeasonProduced, 0, len);
            Array.Clear(CurrentSeasonConsumed, 0, len);
        }

        public int GetCurrentProduced(ResourceType type)
        {
            EnsureArraySizes();
            int idx = (int)type;
            return (idx >= 0 && idx < CurrentSeasonProduced.Length) ? CurrentSeasonProduced[idx] : 0;
        }

        public int GetCurrentConsumed(ResourceType type)
        {
            EnsureArraySizes();
            int idx = (int)type;
            return (idx >= 0 && idx < CurrentSeasonConsumed.Length) ? CurrentSeasonConsumed[idx] : 0;
        }

        public int GetLastProduced(ResourceType type)
        {
            EnsureArraySizes();
            int idx = (int)type;
            return (idx >= 0 && idx < LastSeasonProduced.Length) ? LastSeasonProduced[idx] : 0;
        }

        public int GetLastConsumed(ResourceType type)
        {
            EnsureArraySizes();
            int idx = (int)type;
            return (idx >= 0 && idx < LastSeasonConsumed.Length) ? LastSeasonConsumed[idx] : 0;
        }

        public int GetNetCurrentSeason(ResourceType type)
        {
            return GetCurrentProduced(type) - GetCurrentConsumed(type);
        }

        public int GetNetLastSeason(ResourceType type)
        {
            return GetLastProduced(type) - GetLastConsumed(type);
        }

        public void Reset()
        {
            EnsureArraySizes();
            int len = ResourceInventory.AllTypes.Length;
            Array.Clear(CurrentSeasonProduced, 0, len);
            Array.Clear(CurrentSeasonConsumed, 0, len);
            Array.Clear(LastSeasonProduced, 0, len);
            Array.Clear(LastSeasonConsumed, 0, len);
        }

        public int[] ExportCurrentProduced() => CopyArray(CurrentSeasonProduced);
        public int[] ExportCurrentConsumed() => CopyArray(CurrentSeasonConsumed);
        public int[] ExportLastProduced() => CopyArray(LastSeasonProduced);
        public int[] ExportLastConsumed() => CopyArray(LastSeasonConsumed);

        public void ImportAll(int[] currentProduced, int[] currentConsumed, int[] lastProduced, int[] lastConsumed)
        {
            Reset();
            CopyInto(currentProduced, CurrentSeasonProduced);
            CopyInto(currentConsumed, CurrentSeasonConsumed);
            CopyInto(lastProduced, LastSeasonProduced);
            CopyInto(lastConsumed, LastSeasonConsumed);
        }

        private static int[] CopyArray(int[] src)
        {
            int len = ResourceInventory.AllTypes.Length;
            var dst = new int[len];
            if (src != null)
                Array.Copy(src, dst, Math.Min(src.Length, len));
            return dst;
        }

        private static void CopyInto(int[] src, int[] dst)
        {
            if (src == null || dst == null) return;
            int len = Math.Min(src.Length, dst.Length);
            for (int i = 0; i < len; i++)
                dst[i] = Math.Max(0, src[i]);
        }
    }
}
