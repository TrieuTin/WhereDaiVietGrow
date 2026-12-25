using System;
using System.Collections.Generic;

namespace WhereKingdomsGrow.Core.Model
{
    [Serializable]
    public class ResourceInventory
    {
        public static readonly ResourceType[] AllTypes = (ResourceType[])Enum.GetValues(typeof(ResourceType));

        private readonly int[] _amounts = new int[AllTypes.Length];
        public int StorageCapacity { get; set; } = 320;

        [NonSerialized] public Action<ResourceType, int> OnAdded;
        [NonSerialized] public Action<ResourceType, int> OnConsumed;

        public int Get(ResourceType type) => _amounts[(int)type];

        public void Set(ResourceType type, int amount)
        {
            _amounts[(int)type] = Math.Max(0, amount);
        }

        public int TotalItems
        {
            get
            {
                int sum = 0;
                for (int i = 0; i < _amounts.Length; i++) sum += _amounts[i];
                return sum;
            }
        }

        public int TotalFood => Get(ResourceType.Meal) + Get(ResourceType.RawFood) + Get(ResourceType.Rice);

        public int Add(ResourceType type, int amount)
        {
            if (amount <= 0) return 0;
            int free = Math.Max(0, StorageCapacity - TotalItems);
            int actual = Math.Min(amount, free);
            _amounts[(int)type] += actual;
            if (actual > 0) OnAdded?.Invoke(type, actual);
            return actual;
        }

        public void AddUnclamped(ResourceType type, int amount)
        {
            if (amount <= 0) return;
            _amounts[(int)type] += amount;
            OnAdded?.Invoke(type, amount);
        }

        public bool Has(ResourceType type, int amount) => _amounts[(int)type] >= amount;

        public bool HasAll(ResourceAmount[] costs)
        {
            if (costs == null) return true;
            for (int i = 0; i < costs.Length; i++)
            {
                if (_amounts[(int)costs[i].Type] < costs[i].Amount)
                    return false;
            }
            return true;
        }

        public bool TryConsume(ResourceType type, int amount)
        {
            if (amount <= 0) return true;
            if (_amounts[(int)type] < amount) return false;
            _amounts[(int)type] -= amount;
            OnConsumed?.Invoke(type, amount);
            return true;
        }

        public bool TryConsumeAll(ResourceAmount[] costs)
        {
            if (!HasAll(costs)) return false;
            if (costs != null)
            {
                for (int i = 0; i < costs.Length; i++)
                {
                    if (costs[i].Amount <= 0) continue;
                    _amounts[(int)costs[i].Type] -= costs[i].Amount;
                    OnConsumed?.Invoke(costs[i].Type, costs[i].Amount);
                }
            }
            return true;
        }

        public int[] ExportArray()
        {
            var copy = new int[_amounts.Length];
            Array.Copy(_amounts, copy, _amounts.Length);
            return copy;
        }

        public void ImportArray(int[] values)
        {
            Array.Clear(_amounts, 0, _amounts.Length);
            if (values == null) return;
            int len = Math.Min(values.Length, _amounts.Length);
            for (int i = 0; i < len; i++)
                _amounts[i] = Math.Max(0, values[i]);
        }
    }
}
