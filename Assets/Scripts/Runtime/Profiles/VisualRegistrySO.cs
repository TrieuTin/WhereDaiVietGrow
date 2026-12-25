using System;
using System.Collections.Generic;
using UnityEngine;
using WhereKingdomsGrow.Core.Model;

namespace WhereKingdomsGrow.Runtime.Profiles
{
    [Serializable]
    public struct BuildingPrefabOverride
    {
        public BuildingType Type;
        public GameObject FinishedPrefab;
        public GameObject FramePrefab;
    }

    [Serializable]
    public struct NodePrefabOverride
    {
        public WorldNodeType Type;
        public GameObject Prefab;
    }

    /// <summary>
    /// Swappable 3D Visual Registry!
    /// Leave entries empty to use built-in procedural Low-Poly Stylized Vietnamese models,
    /// OR drag-and-drop your own Asset Store / Blender prefabs here to override any structure or unit!
    /// </summary>
    [CreateAssetMenu(menuName = "Where Kingdoms Grow/Visual Registry", fileName = "VisualRegistry")]
    public class VisualRegistrySO : ScriptableObject
    {
        [Header("Custom Building Prefab Overrides (Optional)")]
        public List<BuildingPrefabOverride> BuildingOverrides = new List<BuildingPrefabOverride>();

        [Header("Custom Natural Resource Overrides (Optional)")]
        public List<NodePrefabOverride> ResourceNodeOverrides = new List<NodePrefabOverride>();

        [Header("Custom Character Overrides (Optional)")]
        public GameObject VillagerMalePrefab;
        public GameObject VillagerFemalePrefab;
        public GameObject WolfPrefab;
        public GameObject BanditPrefab;

        public bool TryGetBuildingPrefab(BuildingType type, int stage, out GameObject prefab)
        {
            for (int i = 0; i < BuildingOverrides.Count; i++)
            {
                if (BuildingOverrides[i].Type == type)
                {
                    prefab = stage >= 2 ? BuildingOverrides[i].FinishedPrefab : BuildingOverrides[i].FramePrefab;
                    if (prefab != null) return true;
                }
            }
            prefab = null;
            return false;
        }

        public bool TryGetNodePrefab(WorldNodeType type, out GameObject prefab)
        {
            for (int i = 0; i < ResourceNodeOverrides.Count; i++)
            {
                if (ResourceNodeOverrides[i].Type == type && ResourceNodeOverrides[i].Prefab != null)
                {
                    prefab = ResourceNodeOverrides[i].Prefab;
                    return true;
                }
            }
            prefab = null;
            return false;
        }
    }
}
