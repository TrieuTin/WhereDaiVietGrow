using System;
using System.Collections.Generic;
using UnityEngine;
using WhereKingdomsGrow.Core.Model;

namespace WhereKingdomsGrow.Runtime.Profiles
{
    /// <summary>
    /// Controls which 3D presentation backend renders the village:
    /// - PrimitiveGreybox: Ultra-fast Unity primitive blocks + color coding + debug labels (Phase 1-3 testing).
    /// - ProceduralLowPoly: Built-in stylized Vietnamese procedural meshes.
    /// - BlenderCustomAssets: Prioritizes custom Blender .fbx/.glb prefabs assigned below (Phase 4), falling back to ProceduralLowPoly.
    /// </summary>
    public enum VisualRenderMode
    {
        PrimitiveGreybox = 0,
        ProceduralLowPoly = 1,
        BlenderCustomAssets = 2
    }

    [Serializable]
    public struct BuildingPrefabOverride
    {
        public BuildingType Type;
        public GameObject FinishedPrefab;
        public GameObject FramePrefab;
        public GameObject SitePrefab;
    }

    [Serializable]
    public struct NodePrefabOverride
    {
        public WorldNodeType Type;
        public GameObject Prefab;
    }

    /// <summary>
    /// Swappable 3D Visual Registry!
    /// Defaults to PrimitiveGreybox for rapid gameplay development & QA testing.
    /// Drag-and-drop Blender 3D prefabs here in Phase 4 and switch DefaultRenderMode to BlenderCustomAssets!
    /// </summary>
    [CreateAssetMenu(menuName = "Where Kingdoms Grow/Visual Registry", fileName = "VisualRegistry")]
    public class VisualRegistrySO : ScriptableObject
    {
        [Header("Render Mode (Use PrimitiveGreybox for rapid Phase 1-3 testing, BlenderCustomAssets for Phase 4)")]
        public VisualRenderMode DefaultRenderMode = VisualRenderMode.PrimitiveGreybox;

        [Header("Custom Building Prefab Overrides (Blender Phase 4)")]
        public List<BuildingPrefabOverride> BuildingOverrides = new List<BuildingPrefabOverride>();

        [Header("Custom Natural Resource Overrides (Blender Phase 4)")]
        public List<NodePrefabOverride> ResourceNodeOverrides = new List<NodePrefabOverride>();

        [Header("Custom Character & Prop Overrides (Blender Phase 4)")]
        public GameObject VillagerMalePrefab;
        public GameObject VillagerFemalePrefab;
        public GameObject BuffaloPrefab;
        public GameObject WolfPrefab;
        public GameObject BanditPrefab;
        public GameObject TradeBoatPrefab;
        public GameObject RiverLanternPrefab;

        public bool TryGetBuildingPrefab(BuildingType type, int stage, out GameObject prefab)
        {
            for (int i = 0; i < BuildingOverrides.Count; i++)
            {
                if (BuildingOverrides[i].Type == type)
                {
                    if (stage >= 2)
                        prefab = BuildingOverrides[i].FinishedPrefab;
                    else if (stage == 1)
                        prefab = BuildingOverrides[i].FramePrefab;
                    else
                        prefab = BuildingOverrides[i].SitePrefab != null
                            ? BuildingOverrides[i].SitePrefab
                            : BuildingOverrides[i].FramePrefab;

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
