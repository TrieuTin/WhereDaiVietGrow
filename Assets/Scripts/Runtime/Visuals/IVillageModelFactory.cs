using UnityEngine;
using WhereKingdomsGrow.Core.Model;

namespace WhereKingdomsGrow.Runtime.Visuals
{
    /// <summary>
    /// Unified 3D factory contract shared by PrimitiveGreybox (fast test mode),
    /// ProceduralLowPoly, and BlenderCustomAssets.
    /// </summary>
    public interface IVillageModelFactory
    {
        BuildingVisualHandle CreateBuildingVisual(BuildingInstance b, Transform parent);
        void RebuildBuildingStage(BuildingVisualHandle handle, BuildingInstance b);
        GameObject CreatePlacementGhost(BuildingType type);
        VillagerVisualHandle CreateVillagerVisual(VillagerEntity v, Transform parent);
        GameObject CreateBuffaloVisual(BuffaloEntity b, Transform parent);
        GameObject CreateTradeBoatVisual(Transform parent);
        GameObject CreateRiverLanternVisual(Transform parent);
        GameObject CreateResourceNodeVisual(WorldResourceNode node, Transform parent);
        GameObject CreateThreatVisual(ThreatEntity t, Transform parent);
        GameObject CreateArrowVisual(Transform parent);
    }
}
