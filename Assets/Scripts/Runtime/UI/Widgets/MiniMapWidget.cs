using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using WhereKingdomsGrow.Core.Model;
using WhereKingdomsGrow.Runtime.Contracts;

namespace WhereKingdomsGrow.Runtime.UI.Widgets
{
    /// <summary>
    /// Pointer relay on the interactive Minimap RawImage converting click & drag UVs
    /// directly into valley world coordinates (0..WorldGrid.WorldSize).
    /// </summary>
    public sealed class MiniMapPointerHandler : MonoBehaviour, IPointerDownHandler, IDragHandler
    {
        private RectTransform _rect;
        private Action<float, float> _onFocusWorld;

        public void Configure(RectTransform rect, Action<float, float> onFocusWorld)
        {
            _rect = rect;
            _onFocusWorld = onFocusWorld;
        }

        public void OnPointerDown(PointerEventData eventData) => HandlePointer(eventData);
        public void OnDrag(PointerEventData eventData) => HandlePointer(eventData);

        private void HandlePointer(PointerEventData eventData)
        {
            if (_rect == null || _onFocusWorld == null) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _rect, eventData.position, eventData.pressEventCamera, out Vector2 localPos))
                return;

            Rect r = _rect.rect;
            float u = Mathf.Clamp01(Mathf.InverseLerp(r.xMin, r.xMax, localPos.x));
            float v = Mathf.Clamp01(Mathf.InverseLerp(r.yMin, r.yMax, localPos.y));
            _onFocusWorld.Invoke(u * WorldGrid.WorldSize, v * WorldGrid.WorldSize);
        }
    }

    /// <summary>
    /// P2-6 — Bản Đồ Nhỏ Tương Tác (Interactive Valley Minimap):
    /// Live 128x128 Texture2D updated ~2 Hz (static terrain cached per seed) with Desire Paths,
    /// Brick Roads, Bridges, Buildings, Villagers, Buffaloes, pulsing Threats, Camera Crosshair,
    /// click/drag camera teleportation, and a compact collapse toggle.
    /// </summary>
    public sealed class MiniMapWidget
    {
        private const int MapRes = WorldGrid.GridSize;
        private const float PanelWidth = 212f;
        private const float ExpandedHeight = 236f;
        private const float CollapsedHeight = 34f;
        private const float UpdateIntervalSeconds = 0.45f;

        private static readonly Color32 ColDesireOchre = new Color32(198, 162, 102, 255);
        private static readonly Color32 ColBrickTerracotta = new Color32(196, 98, 68, 255);
        private static readonly Color32 ColBridgeWood = new Color32(146, 98, 52, 255);
        private static readonly Color32 ColBuildingGold = new Color32(250, 212, 92, 255);
        private static readonly Color32 ColBuildingSite = new Color32(210, 170, 96, 255);
        private static readonly Color32 ColBuffaloTan = new Color32(214, 168, 108, 255);
        private static readonly Color32 ColVillagerWhite = new Color32(255, 255, 255, 255);
        private static readonly Color32 ColVillagerSelected = new Color32(108, 232, 146, 255);
        private static readonly Color32 ColCrosshairDark = new Color32(24, 16, 10, 255);
        private static readonly Color32 ColCrosshairBright = new Color32(255, 245, 210, 255);

        private readonly IGameCommandBus _cmd;
        private readonly RectTransform _panelRt;
        private readonly GameObject _mapFrameGo;
        private readonly Text _toggleBtnText;
        private readonly RawImage _rawImg;
        private Texture2D _mapTexture;
        private readonly Color32[] _baseTerrainPixels = new Color32[MapRes * MapRes];
        private readonly Color32[] _framePixels = new Color32[MapRes * MapRes];

        private int _cachedSeed = int.MinValue;
        private float _updateTimer;
        private bool _isCollapsed;
        private IGameReadModel _lastRead;

        public MiniMapWidget(Transform canvasRoot, Font font, IGameCommandBus cmd)
        {
            _cmd = cmd;

            _panelRt = UiStyleFactory.CreatePanel(
                "MiniMapPanel",
                canvasRoot,
                new Vector2(1f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 0f),
                new Vector2(-14f, 158f),
                new Vector2(PanelWidth, ExpandedHeight),
                UiStyleFactory.ColWoodDark,
                withBorder: true);

            // Slim title bar
            UiStyleFactory.CreateText(
                "MiniMapTitle", _panelRt, font,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(8f, -4f), new Vector2(-62f, 24f),
                "Bản Đồ Thung Lũng", 12, FontStyle.Bold, UiStyleFactory.ColTextGold, TextAnchor.MiddleLeft);

            var toggleBtn = UiStyleFactory.CreateButton(
                _panelRt, font, "Ẩn", 46f, 22f, UiStyleFactory.ColButton, ToggleCollapse, 11);
            var toggleRt = toggleBtn.GetComponent<RectTransform>();
            toggleRt.anchorMin = new Vector2(1f, 1f);
            toggleRt.anchorMax = new Vector2(1f, 1f);
            toggleRt.pivot = new Vector2(1f, 1f);
            toggleRt.anchoredPosition = new Vector2(-6f, -5f);
            _toggleBtnText = toggleBtn.GetComponentInChildren<Text>();

            // Framed 196 x 196 Map Viewport
            var frameRt = UiStyleFactory.CreatePanel(
                "MapFrame", _panelRt,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 6f), new Vector2(198f, 198f),
                UiStyleFactory.ColBorderGold, withBorder: false, raycastTarget: false);
            _mapFrameGo = frameRt.gameObject;

            _mapTexture = new Texture2D(MapRes, MapRes, TextureFormat.RGBA32, false)
            {
                name = "WKG_MiniMapTexture",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var imgGo = new GameObject("MapImage");
            imgGo.transform.SetParent(frameRt, false);
            var imgRt = imgGo.AddComponent<RectTransform>();
            imgRt.anchorMin = new Vector2(0.5f, 0.5f);
            imgRt.anchorMax = new Vector2(0.5f, 0.5f);
            imgRt.pivot = new Vector2(0.5f, 0.5f);
            imgRt.anchoredPosition = Vector2.zero;
            imgRt.sizeDelta = new Vector2(196f, 196f);

            _rawImg = imgGo.AddComponent<RawImage>();
            _rawImg.texture = _mapTexture;
            _rawImg.raycastTarget = true;

            var handler = imgGo.AddComponent<MiniMapPointerHandler>();
            handler.Configure(imgRt, OnMapClickedWorld);
        }

        public void Tick(float unscaledDeltaTime, IGameReadModel read)
        {
            _lastRead = read;
            if (_isCollapsed || read == null || read.Sim == null || read.Sim.Grid == null) return;

            if (read.Sim.Grid.Seed != _cachedSeed)
            {
                Redraw(read);
                _updateTimer = UpdateIntervalSeconds;
                return;
            }

            _updateTimer -= unscaledDeltaTime;
            if (_updateTimer <= 0f)
            {
                _updateTimer = UpdateIntervalSeconds;
                Redraw(read);
            }
        }

        public void ForceRefresh(IGameReadModel read)
        {
            _lastRead = read;
            if (_isCollapsed || read == null || read.Sim == null || read.Sim.Grid == null) return;
            Redraw(read);
            _updateTimer = UpdateIntervalSeconds;
        }

        public void Dispose()
        {
            if (_rawImg != null)
                _rawImg.texture = null;

            if (_mapTexture != null)
            {
                if (Application.isPlaying)
                    UnityEngine.Object.Destroy(_mapTexture);
                else
                    UnityEngine.Object.DestroyImmediate(_mapTexture);
                _mapTexture = null;
            }
        }

        private void ToggleCollapse()
        {
            _isCollapsed = !_isCollapsed;
            _mapFrameGo.SetActive(!_isCollapsed);
            _panelRt.sizeDelta = new Vector2(PanelWidth, _isCollapsed ? CollapsedHeight : ExpandedHeight);
            _toggleBtnText.text = _isCollapsed ? "Hiện" : "Ẩn";
            if (!_isCollapsed && _lastRead != null)
                ForceRefresh(_lastRead);
        }

        private void OnMapClickedWorld(float wx, float wz)
        {
            _cmd?.FocusCameraAtWorld(wx, wz);
            if (_lastRead != null)
                Redraw(_lastRead);
        }

        private void Redraw(IGameReadModel read)
        {
            var sim = read.Sim;
            var grid = sim.Grid;
            if (grid == null || _mapTexture == null) return;

            if (grid.Seed != _cachedSeed)
                RebuildStaticTerrainCache(grid);

            Array.Copy(_baseTerrainPixels, _framePixels, _baseTerrainPixels.Length);

            // Layer 1-3: Desire Paths (warm ochre), Brick Roads (terracotta), Bridges (wood brown)
            for (int z = 0; z < MapRes; z++)
            {
                int rowOffset = z * MapRes;
                for (int x = 0; x < MapRes; x++)
                {
                    int idx = rowOffset + x;
                    if (grid.Bridges[x, z])
                    {
                        _framePixels[idx] = ColBridgeWood;
                    }
                    else if (grid.Roads[x, z] == RoadType.BrickStone)
                    {
                        _framePixels[idx] = ColBrickTerracotta;
                    }
                    else
                    {
                        float wear = grid.DesireWear[x, z];
                        if (wear > 0.06f)
                        {
                            float t = Mathf.Clamp01(wear * 1.15f);
                            _framePixels[idx] = Color32.Lerp(_framePixels[idx], ColDesireOchre, t);
                        }
                    }
                }
            }

            // Layer 4: Buildings (bright gold dots)
            var buildings = sim.Buildings;
            if (buildings != null)
            {
                for (int i = 0; i < buildings.Count; i++)
                {
                    var b = buildings[i];
                    if (b == null) continue;
                    int gx = WorldToGrid(b.X);
                    int gz = WorldToGrid(b.Z);
                    Color32 col = b.IsConstructed ? ColBuildingGold : ColBuildingSite;
                    if (b.Type == BuildingType.BambooPalisade)
                        DrawDot2x2(gx, gz, col);
                    else
                        DrawSquare(gx, gz, 1, col);
                }
            }

            // Layer 5: Buffaloes (warm tan dots)
            if (sim.Buffaloes != null)
            {
                for (int i = 0; i < sim.Buffaloes.Count; i++)
                {
                    var bf = sim.Buffaloes[i];
                    if (bf == null) continue;
                    DrawDot2x2(WorldToGrid(bf.X), WorldToGrid(bf.Z), ColBuffaloTan);
                }
            }

            // Layer 6: Villagers (crisp white dots)
            var villagers = sim.Villagers;
            int selectedVilId = read.SelectedVillagerId;
            if (villagers != null)
            {
                for (int i = 0; i < villagers.Count; i++)
                {
                    var v = villagers[i];
                    if (v == null) continue;
                    int gx = WorldToGrid(v.X);
                    int gz = WorldToGrid(v.Z);
                    if (v.Id == selectedVilId)
                        DrawSquare(gx, gz, 1, ColVillagerSelected);
                    else
                        SetPixelSafe(gx, gz, ColVillagerWhite);
                }
            }

            // Layer 7: Threats (pulsing red dots)
            var threats = sim.Threats;
            if (threats != null && threats.Count > 0)
            {
                float pulse = 0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 7.5f);
                byte r = (byte)Mathf.RoundToInt(255f * pulse);
                byte g = (byte)Mathf.RoundToInt(52f * pulse);
                byte bCol = (byte)Mathf.RoundToInt(42f * pulse);
                var threatCol = new Color32(r, g, bCol, 255);

                for (int i = 0; i < threats.Count; i++)
                {
                    var t = threats[i];
                    if (t == null || t.IsDefeated) continue;
                    DrawSquare(WorldToGrid(t.X), WorldToGrid(t.Z), 1, threatCol);
                }
            }

            // Layer 8: Camera Focus Crosshair
            Vector3 camFocus = read.CameraFocusWorldPos;
            if (!float.IsNaN(camFocus.x) && !float.IsInfinity(camFocus.x) &&
                !float.IsNaN(camFocus.z) && !float.IsInfinity(camFocus.z))
            {
                int camX = WorldToGrid(camFocus.x);
                int camZ = WorldToGrid(camFocus.z);
                DrawCrosshair(camX, camZ);
            }

            _mapTexture.SetPixels32(_framePixels);
            _mapTexture.Apply(false);
        }

        private void RebuildStaticTerrainCache(WorldGrid grid)
        {
            _cachedSeed = grid.Seed;

            for (int z = 0; z < MapRes; z++)
            {
                int rowOffset = z * MapRes;
                for (int x = 0; x < MapRes; x++)
                {
                    float h = grid.Heights[x, z];
                    Color c;
                    if (h <= WorldGrid.WaterLevel)
                    {
                        float depth = Mathf.Clamp01((WorldGrid.WaterLevel - h) / 1.5f);
                        c = Color.Lerp(new Color(0.22f, 0.50f, 0.58f), new Color(0.11f, 0.34f, 0.46f), depth);
                    }
                    else
                    {
                        float fert = grid.Fertility[x, z];
                        Color meadow = Color.Lerp(new Color(0.24f, 0.39f, 0.21f), new Color(0.31f, 0.50f, 0.24f), fert);

                        if (h > 6.2f)
                        {
                            float hillT = Mathf.Clamp01((h - 6.2f) / 6.0f);
                            Color highland = Color.Lerp(new Color(0.36f, 0.42f, 0.26f), new Color(0.50f, 0.46f, 0.38f), hillT);
                            c = Color.Lerp(meadow, highland, hillT);
                        }
                        else
                        {
                            c = meadow;
                        }

                        // Gentle NW-to-SE hill shading for crisp valley readability
                        float hLeft = x > 0 ? grid.Heights[x - 1, z] : h;
                        float hUp = z < MapRes - 1 ? grid.Heights[x, z + 1] : h;
                        float shade = Mathf.Clamp((h - (hLeft + hUp) * 0.5f) * 0.14f, -0.10f, 0.10f);
                        c.r = Mathf.Clamp01(c.r + shade);
                        c.g = Mathf.Clamp01(c.g + shade);
                        c.b = Mathf.Clamp01(c.b + shade);
                    }

                    _baseTerrainPixels[rowOffset + x] = (Color32)c;
                }
            }
        }

        private void DrawCrosshair(int cx, int cz)
        {
            for (int d = -5; d <= 5; d++)
            {
                if (Mathf.Abs(d) <= 1) continue;
                // Dark shadow edge for contrast over bright gold buildings
                SetPixelSafe(cx + d, cz - 1, ColCrosshairDark);
                SetPixelSafe(cx + d, cz + 1, ColCrosshairDark);
                SetPixelSafe(cx - 1, cz + d, ColCrosshairDark);
                SetPixelSafe(cx + 1, cz + d, ColCrosshairDark);
            }

            for (int d = -5; d <= 5; d++)
            {
                if (Mathf.Abs(d) <= 1) continue;
                SetPixelSafe(cx + d, cz, ColCrosshairBright);
                SetPixelSafe(cx, cz + d, ColCrosshairBright);
            }

            SetPixelSafe(cx, cz, ColCrosshairBright);
        }

        private void DrawSquare(int cx, int cz, int radius, Color32 col)
        {
            for (int dz = -radius; dz <= radius; dz++)
                for (int dx = -radius; dx <= radius; dx++)
                    SetPixelSafe(cx + dx, cz + dz, col);
        }

        private void DrawDot2x2(int cx, int cz, Color32 col)
        {
            SetPixelSafe(cx, cz, col);
            SetPixelSafe(cx + 1, cz, col);
            SetPixelSafe(cx, cz + 1, col);
            SetPixelSafe(cx + 1, cz + 1, col);
        }

        private void SetPixelSafe(int x, int z, Color32 col)
        {
            if ((uint)x < MapRes && (uint)z < MapRes)
                _framePixels[z * MapRes + x] = col;
        }

        private static int WorldToGrid(float worldCoord)
        {
            return Mathf.Clamp(Mathf.FloorToInt(worldCoord / WorldGrid.CellSize), 0, MapRes - 1);
        }
    }
}
