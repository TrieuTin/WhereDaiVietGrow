using System;
using UnityEngine;
using UnityEngine.EventSystems;
using WhereKingdomsGrow.Core.Model;
using WhereKingdomsGrow.Core.Systems;
using WhereKingdomsGrow.Runtime.Visuals;

namespace WhereKingdomsGrow.Runtime.Controllers
{
    public enum InteractionMode
    {
        Select = 0,
        PlaceBuilding = 1,
        PaintBrickRoad = 2
    }

    /// <summary>
    /// Handles organic freeform building placement (with smooth rotation + optional Shift grid snap),
    /// Brick/Stone village road painting, and clicking buildings/villagers for inspection.
    /// </summary>
    public class PlacementController : MonoBehaviour
    {
        public InteractionMode Mode { get; private set; } = InteractionMode.Select;
        public BuildingType SelectedBuildType { get; private set; }
        public string PlacementStatusText { get; private set; } = "";
        public bool ShowFertilityOverlay => Mode == InteractionMode.PlaceBuilding && SelectedBuildType == BuildingType.RicePaddy;

        private WorldSimulation _sim;
        private IVillageModelFactory _factory;
        private Camera _cam;

        private GameObject _ghostGo;
        private Renderer[] _ghostRenderers;
        private float _ghostRotationY;

        public event Action<int> OnBuildingSelected;
        public event Action<int> OnVillagerSelected;
        public event Action OnSelectionCleared;

        public void Initialize(WorldSimulation sim, IVillageModelFactory factory, Camera cam)
        {
            _sim = sim;
            _factory = factory;
            _cam = cam;
        }

        public void SetModelFactory(IVillageModelFactory factory)
        {
            _factory = factory;
            if (Mode == InteractionMode.PlaceBuilding)
            {
                BuildingType current = SelectedBuildType;
                BeginPlaceBuilding(current);
            }
        }

        public void BeginPlaceBuilding(BuildingType type)
        {
            CancelTool();
            Mode = InteractionMode.PlaceBuilding;
            SelectedBuildType = type;
            _ghostRotationY = 0f;
            _ghostGo = _factory.CreatePlacementGhost(type);
            _ghostRenderers = _ghostGo.GetComponentsInChildren<Renderer>();
        }

        public void BeginRoadBrush()
        {
            CancelTool();
            Mode = InteractionMode.PaintBrickRoad;
            PlacementStatusText = "Kéo chuột trái trên mặt đất để lát Đường Gạch Làng (1 Đá/ô)";
        }

        public void CancelTool()
        {
            Mode = InteractionMode.Select;
            PlacementStatusText = "";
            if (_ghostGo != null)
            {
                Destroy(_ghostGo);
                _ghostGo = null;
                _ghostRenderers = null;
            }
        }

        private void Update()
        {
            if (_sim == null || _cam == null) return;

            if (Input.GetKeyDown(KeyCode.Escape) || (Mode != InteractionMode.Select && Input.GetMouseButtonDown(1)))
            {
                CancelTool();
                return;
            }

            bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            if (overUi)
            {
                if (_ghostGo != null) _ghostGo.SetActive(false);
                return;
            }

            if (Mode == InteractionMode.PlaceBuilding)
            {
                HandleBuildingPlacement();
            }
            else if (Mode == InteractionMode.PaintBrickRoad)
            {
                HandleRoadPainting();
            }
            else if (Input.GetMouseButtonDown(0))
            {
                HandleWorldSelection();
            }
        }

        private void HandleBuildingPlacement()
        {
            if (Input.GetKeyDown(KeyCode.R))
                _ghostRotationY = ((_ghostRotationY + 30f) % 360f + 360f) % 360f;
            if (Input.GetKey(KeyCode.LeftShift))
                _ghostRotationY = ((_ghostRotationY + Input.mouseScrollDelta.y * 15f) % 360f + 360f) % 360f;

            Ray ray = _cam.ScreenPointToRay(Input.mousePosition);
            if (!RaycastGround(ray, out Vector3 hitPoint))
            {
                if (_ghostGo != null) _ghostGo.SetActive(false);
                return;
            }

            // Freeform organic by default; hold Left Shift for tidy 2m grid snap!
            float wx = hitPoint.x;
            float wz = hitPoint.z;
            if (Input.GetKey(KeyCode.LeftShift))
            {
                wx = Mathf.Round(wx / WorldGrid.CellSize) * WorldGrid.CellSize;
                wz = Mathf.Round(wz / WorldGrid.CellSize) * WorldGrid.CellSize;
            }

            float wy = _sim.Grid.SampleHeight(wx, wz);
            if (SelectedBuildType == BuildingType.WoodenBridge)
                wy = Mathf.Max(WorldGrid.WaterLevel + 0.45f, wy);
            bool valid = _sim.Economy.CanPlaceBuilding(_sim, SelectedBuildType, wx, wz, out string reason);
            PlacementStatusText = valid ? $"{reason} (Nhấn R xoay góc | Giữ Shift căn lưới)" : reason;

            if (_ghostGo != null)
            {
                _ghostGo.SetActive(true);
                _ghostGo.transform.position = new Vector3(wx, wy, wz);
                _ghostGo.transform.rotation = Quaternion.Euler(0f, _ghostRotationY, 0f);
                Color tint = valid ? new Color(0.55f, 1.0f, 0.62f, 1f) : new Color(1.0f, 0.42f, 0.36f, 1f);
                if (_ghostRenderers != null)
                {
                    for (int i = 0; i < _ghostRenderers.Length; i++)
                    {
                        if (_ghostRenderers[i].material.HasProperty("_BaseColor"))
                            _ghostRenderers[i].material.SetColor("_BaseColor", tint);
                    }
                }
            }

            if (valid && Input.GetMouseButtonDown(0))
            {
                var placed = _sim.Economy.PlaceBuilding(_sim, SelectedBuildType, wx, wz, _ghostRotationY, instant: false);
                if (placed != null)
                {
                    _sim.NotifySfx("place_road");
                    // Keep placing multiple Bamboo Palisades or Houses smoothly if holding Shift!
                    if (!Input.GetKey(KeyCode.LeftShift) && SelectedBuildType != BuildingType.BambooPalisade)
                        CancelTool();
                }
            }
        }

        private void HandleRoadPainting()
        {
            if (Input.GetMouseButton(0))
            {
                Ray ray = _cam.ScreenPointToRay(Input.mousePosition);
                if (RaycastGround(ray, out Vector3 hitPoint))
                {
                    if (!_sim.Economy.TryPaintRoad(_sim, hitPoint.x, hitPoint.z) && !_sim.Inventory.Has(ResourceType.Stone, 1))
                        PlacementStatusText = "Hết Đá tảng để lát đường gạch!";
                }
            }
        }

        private void HandleWorldSelection()
        {
            Ray ray = _cam.ScreenPointToRay(Input.mousePosition);
            if (Physics.Raycast(ray, out RaycastHit hit, 250f))
            {
                var villagerHandle = hit.collider.GetComponentInParent<VillagerVisualHandle>();
                if (villagerHandle != null)
                {
                    OnVillagerSelected?.Invoke(villagerHandle.VillagerId);
                    return;
                }

                var buildingHandle = hit.collider.GetComponentInParent<BuildingVisualHandle>();
                if (buildingHandle != null)
                {
                    OnBuildingSelected?.Invoke(buildingHandle.BuildingId);
                    return;
                }
            }
            OnSelectionCleared?.Invoke();
        }

        private bool RaycastGround(Ray ray, out Vector3 point)
        {
            RaycastHit[] hits = Physics.RaycastAll(ray, 300f);
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i].collider is MeshCollider)
                {
                    point = hits[i].point;
                    return true;
                }
            }
            // Mathematical plane fallback at average valley height
            var plane = new Plane(Vector3.up, new Vector3(0f, 4f, 0f));
            if (plane.Raycast(ray, out float enter))
            {
                point = ray.GetPoint(enter);
                return true;
            }
            point = Vector3.zero;
            return false;
        }
    }
}
