using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using WhereKingdomsGrow.Core.Localization;
using WhereKingdomsGrow.Core.Model;
using WhereKingdomsGrow.Core.Systems;
using WhereKingdomsGrow.Runtime.Profiles;
using WhereKingdomsGrow.Runtime.UI;
using WhereKingdomsGrow.Runtime.Visuals;

namespace WhereKingdomsGrow.Runtime.Controllers
{
    /// <summary>
    /// Root Unity scene orchestrator connecting the Pure C# WorldSimulation to Unity 6 URP visuals,
    /// camera, organic placement, audio, JSON Save/Load, and Vietnamese HUD.
    /// Drop this on one GameObject in MainScene and press Play — everything initializes automatically!
    /// </summary>
    public class GameBootstrap : MonoBehaviour
    {
        [Header("Optional Swappable Profiles (Drag your own 3D/Audio assets here!)")]
        public VisualRegistrySO VisualRegistry;
        public AudioLibrarySO AudioLibrary;

        [Header("Startup Settings")]
        public int DefaultSeed = 2026;
        public bool DefaultPeacefulMode = false;

        public WorldSimulation Sim { get; private set; }
        public SeamlessRtsCamera RtsCamera { get; private set; }
        public PlacementController Placement { get; private set; }
        public AmbientAudioController Audio { get; private set; }
        public VietnameseHudController Hud { get; private set; }

        public int SelectedBuildingId { get; private set; } = -1;
        public int SelectedVillagerId { get; private set; } = -1;

        private TerrainViewController _terrainView;
        private DayNightLightingController _lighting;
        private VietnameseModelFactory _factory;

        private Transform _buildingsRoot;
        private Transform _villagersRoot;
        private Transform _nodesRoot;
        private Transform _threatsRoot;
        private Transform _arrowsRoot;

        private readonly Dictionary<int, BuildingVisualHandle> _buildingVisuals = new Dictionary<int, BuildingVisualHandle>();
        private readonly Dictionary<int, VillagerVisualHandle> _villagerVisuals = new Dictionary<int, VillagerVisualHandle>();
        private readonly Dictionary<int, GameObject> _nodeVisuals = new Dictionary<int, GameObject>();
        private readonly Dictionary<int, GameObject> _threatVisuals = new Dictionary<int, GameObject>();
        private readonly List<GameObject> _arrowPool = new List<GameObject>();

        private string SaveFilePath => Path.Combine(Application.persistentDataPath, "where_kingdoms_grow_save.json");

        private void Awake()
        {
            EnsureEventSystem();

            // Load optional Resources fallback if not wired in Inspector
            if (VisualRegistry == null) VisualRegistry = Resources.Load<VisualRegistrySO>("VisualRegistry");
            if (AudioLibrary == null) AudioLibrary = Resources.Load<AudioLibrarySO>("AudioLibrary");

            Sim = new WorldSimulation();
            _factory = new VietnameseModelFactory(VisualRegistry);

            _buildingsRoot = new GameObject("Buildings").transform;
            _villagersRoot = new GameObject("Villagers").transform;
            _nodesRoot = new GameObject("NaturalResources").transform;
            _threatsRoot = new GameObject("Threats").transform;
            _arrowsRoot = new GameObject("Arrows").transform;

            _terrainView = GetComponentInChildren<TerrainViewController>() ?? new GameObject("TerrainView").AddComponent<TerrainViewController>();
            _terrainView.Initialize();

            _lighting = GetComponentInChildren<DayNightLightingController>() ?? new GameObject("DayNightLighting").AddComponent<DayNightLightingController>();
            _lighting.Initialize();

            Camera cam = Camera.main;
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
                cam = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
            }
            cam.nearClipPlane = 0.4f;
            cam.farClipPlane = 380f;
            cam.fieldOfView = 46f;

            RtsCamera = cam.GetComponent<SeamlessRtsCamera>() ?? cam.gameObject.AddComponent<SeamlessRtsCamera>();

            Audio = GetComponentInChildren<AmbientAudioController>() ?? new GameObject("AmbientAudio").AddComponent<AmbientAudioController>();
            Audio.Initialize(AudioLibrary);

            Placement = GetComponentInChildren<PlacementController>() ?? new GameObject("PlacementController").AddComponent<PlacementController>();
            Placement.Initialize(Sim, _factory, cam);
            Placement.OnBuildingSelected += SelectBuilding;
            Placement.OnVillagerSelected += SelectVillager;
            Placement.OnSelectionCleared += ClearSelection;

            Sim.OnSfxRequested += key => Audio.PlaySfx(key);
            Sim.OnToast += msg => Hud?.ShowToast(msg);

            Hud = GetComponentInChildren<VietnameseHudController>() ?? new GameObject("VietnameseHUD").AddComponent<VietnameseHudController>();
            Hud.Initialize(this);

            // Start a gorgeous live preview village right away behind the Start Overlay!
            StartNewVillage(DefaultSeed, DefaultPeacefulMode, showWelcomeModal: true);
        }

        private void EnsureEventSystem()
        {
            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var esGo = new GameObject("EventSystem");
                esGo.AddComponent<EventSystem>();
                esGo.AddComponent<StandaloneInputModule>();
            }
        }

        public bool HasSaveFile() => File.Exists(SaveFilePath);

        public void StartNewVillage(int seed, bool peacefulMode, bool showWelcomeModal = false)
        {
            ClearSelection();
            Placement.CancelTool();
            Sim.InitializeNewVillage(seed, peacefulMode);
            RebuildAllVisuals();
            RtsCamera.Initialize(Sim.Grid);
            Sim.Time.SpeedMultiplier = showWelcomeModal ? 0f : 1f;
            Hud.SetWelcomeVisible(showWelcomeModal);
        }

        public bool SaveVillage()
        {
            try
            {
                var data = Sim.ExportSaveData();
                string json = JsonUtility.ToJson(data, true);
                File.WriteAllText(SaveFilePath, json);
                Sim.NotifyToast($"Đã lưu {Sim.VillageName} thành công!");
                Audio.PlaySfx("event_chime");
                return true;
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"[WKG] Save failed: {ex.Message}");
                Sim.NotifyToast("Không thể lưu file — vui lòng kiểm tra Console.");
                return false;
            }
        }

        public bool LoadVillage()
        {
            if (!HasSaveFile())
            {
                Sim.NotifyToast("Chưa có bản lưu nào trước đó.");
                return false;
            }
            try
            {
                string json = File.ReadAllText(SaveFilePath);
                var data = JsonUtility.FromJson<SimulationSaveData>(json);
                ClearSelection();
                Placement.CancelTool();
                Sim.LoadSaveData(data);
                RebuildAllVisuals();
                RtsCamera.Initialize(Sim.Grid);
                Sim.Time.SpeedMultiplier = 1f;
                Hud.SetWelcomeVisible(false);
                Audio.PlaySfx("tier_up");
                return true;
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"[WKG] Load failed: {ex.Message}");
                Sim.NotifyToast("Tệp lưu bị lỗi hoặc không tương thích.");
                return false;
            }
        }

        public void SelectBuilding(int buildingId)
        {
            SelectedBuildingId = buildingId;
            SelectedVillagerId = -1;
            RtsCamera.StopFollowing();
            UpdateSelectionRings();
        }

        public void SelectVillager(int villagerId)
        {
            SelectedVillagerId = villagerId;
            SelectedBuildingId = -1;
            UpdateSelectionRings();
        }

        public void ClearSelection()
        {
            SelectedBuildingId = -1;
            SelectedVillagerId = -1;
            RtsCamera.StopFollowing();
            UpdateSelectionRings();
        }

        public void FollowSelectedVillager()
        {
            if (SelectedVillagerId != -1 && _villagerVisuals.TryGetValue(SelectedVillagerId, out var handle))
            {
                RtsCamera.FollowTransform(handle.transform);
            }
        }

        private void UpdateSelectionRings()
        {
            foreach (var kv in _buildingVisuals)
            {
                if (kv.Value.SelectionRing != null)
                    kv.Value.SelectionRing.SetActive(kv.Key == SelectedBuildingId);
            }
        }

        private void RebuildAllVisuals()
        {
            ClearChildPool(_buildingsRoot, _buildingVisuals);
            ClearChildPool(_villagersRoot, _villagerVisuals);
            ClearChildPool(_nodesRoot, _nodeVisuals);
            ClearChildPool(_threatsRoot, _threatVisuals);

            for (int i = 0; i < Sim.Grid.ResourceNodes.Count; i++)
            {
                var node = Sim.Grid.ResourceNodes[i];
                var go = _factory.CreateResourceNodeVisual(node, _nodesRoot);
                float y = Sim.Grid.SampleHeight(node.X, node.Z);
                go.transform.position = new Vector3(node.X, y, node.Z);
                go.transform.rotation = Quaternion.Euler(0f, node.RotationY, 0f);
                go.transform.localScale = Vector3.one * node.Scale;
                _nodeVisuals[node.Id] = go;
            }

            SyncVisuals(0f);
        }

        private static void ClearChildPool<T>(Transform parent, Dictionary<int, T> dict)
        {
            dict.Clear();
            for (int i = parent.childCount - 1; i >= 0; i--)
                Destroy(parent.GetChild(i).gameObject);
        }

        private void Update()
        {
            if (Sim == null) return;

            // Keyboard speed shortcuts: Space = Pause/Resume, 1/2/3 = 1x/2x/4x
            if (!Hud.IsWelcomeVisible)
            {
                if (Input.GetKeyDown(KeyCode.Space))
                    Sim.Time.SpeedMultiplier = Sim.Time.SpeedMultiplier > 0f ? 0f : 1f;
                else if (Input.GetKeyDown(KeyCode.Alpha1)) Sim.Time.SpeedMultiplier = 1f;
                else if (Input.GetKeyDown(KeyCode.Alpha2)) Sim.Time.SpeedMultiplier = 2f;
                else if (Input.GetKeyDown(KeyCode.Alpha3)) Sim.Time.SpeedMultiplier = 4f;
            }

            Sim.Tick(Time.deltaTime);
            SyncVisuals(Time.deltaTime);
        }

        private void SyncVisuals(float dt)
        {
            _terrainView.SyncWithGrid(Sim.Grid, Sim.Time.AutumnBlend, Sim.Time.WinterBlend, Placement.ShowFertilityOverlay);
            _lighting.Sync(Sim.Time, Camera.main);
            Audio.SyncWeather(Sim.Time.CurrentWeather);

            SyncBuildings();
            SyncResourceNodes();
            SyncVillagers(dt);
            SyncThreatsAndArrows();
        }

        private void SyncBuildings()
        {
            var aliveIds = new HashSet<int>();
            bool lanternsLit = Sim.Time.AreLanternsLit;

            for (int i = 0; i < Sim.Buildings.Count; i++)
            {
                var b = Sim.Buildings[i];
                aliveIds.Add(b.Id);

                if (!_buildingVisuals.TryGetValue(b.Id, out var handle))
                {
                    handle = _factory.CreateBuildingVisual(b, _buildingsRoot);
                    _buildingVisuals[b.Id] = handle;
                }
                else
                {
                    _factory.RebuildBuildingStage(handle, b);
                }

                float y = Sim.Grid.SampleHeight(b.X, b.Z);
                handle.transform.position = new Vector3(b.X, y, b.Z);
                handle.transform.rotation = Quaternion.Euler(0f, b.RotationY, 0f);

                if (handle.WarmLight != null)
                {
                    bool lit = b.Type == BuildingType.Campfire || lanternsLit;
                    handle.WarmLight.enabled = lit;
                    if (lit && b.Type == BuildingType.Campfire)
                        handle.WarmLight.intensity = 4.2f + Mathf.Sin(Time.time * 7.5f) * 0.45f;
                }

                // Rice paddy seasonal crop height & golden ripening visual!
                if (handle.CropLayer != null && handle.CropRenderer != null)
                {
                    bool visible = b.IsCropPlanted && b.CropGrowth > 0.02f;
                    handle.CropLayer.gameObject.SetActive(visible);
                    if (visible)
                    {
                        float hScale = Mathf.Lerp(0.18f, 1.15f, b.CropGrowth);
                        handle.CropLayer.localScale = new Vector3(1f, hScale, 1f);
                        Color youngGreen = new Color(0.32f, 0.72f, 0.24f);
                        Color ripeGold = new Color(0.92f, 0.74f, 0.20f);
                        Color stalkColor = Color.Lerp(youngGreen, ripeGold, Mathf.SmoothStep(0.55f, 0.96f, b.CropGrowth));
                        if (handle.CropRenderer.material.HasProperty("_BaseColor"))
                            handle.CropRenderer.material.SetColor("_BaseColor", stalkColor);
                    }
                }
            }

            // Clean removed buildings
            var toRemove = new List<int>();
            foreach (var kv in _buildingVisuals)
                if (!aliveIds.Contains(kv.Key)) toRemove.Add(kv.Key);
            for (int i = 0; i < toRemove.Count; i++)
            {
                if (_buildingVisuals[toRemove[i]] != null) Destroy(_buildingVisuals[toRemove[i]].gameObject);
                _buildingVisuals.Remove(toRemove[i]);
            }
        }

        private void SyncResourceNodes()
        {
            var alive = new HashSet<int>();
            for (int i = 0; i < Sim.Grid.ResourceNodes.Count; i++)
            {
                var n = Sim.Grid.ResourceNodes[i];
                alive.Add(n.Id);
                if (_nodeVisuals.TryGetValue(n.Id, out var go) && go != null)
                {
                    go.SetActive(!n.IsDepleted);
                    if (!n.IsDepleted)
                    {
                        float ratio = 0.55f + 0.45f * (n.RemainingAmount / (float)Mathf.Max(1, n.MaxAmount));
                        go.transform.localScale = Vector3.one * (n.Scale * ratio);
                    }
                }
            }

            var toRemove = new List<int>();
            foreach (var kv in _nodeVisuals)
                if (!alive.Contains(kv.Key)) toRemove.Add(kv.Key);
            for (int i = 0; i < toRemove.Count; i++)
            {
                if (_nodeVisuals[toRemove[i]] != null) Destroy(_nodeVisuals[toRemove[i]]);
                _nodeVisuals.Remove(toRemove[i]);
            }
        }

        private void SyncVillagers(float dt)
        {
            Camera cam = Camera.main;
            var alive = new HashSet<int>();

            for (int i = 0; i < Sim.Villagers.Count; i++)
            {
                var v = Sim.Villagers[i];
                alive.Add(v.Id);

                if (!_villagerVisuals.TryGetValue(v.Id, out var handle))
                {
                    handle = _factory.CreateVillagerVisual(v, _villagersRoot);
                    _villagerVisuals[v.Id] = handle;
                }

                float y = Sim.Grid.SampleHeight(v.X, v.Z);
                Vector3 targetPos = new Vector3(v.X, y, v.Z);
                handle.transform.position = dt > 0f
                    ? Vector3.Lerp(handle.transform.position, targetPos, Mathf.Clamp01(dt * 14f))
                    : targetPos;
                handle.transform.rotation = Quaternion.Slerp(
                    handle.transform.rotation,
                    Quaternion.Euler(0f, v.FacingY, 0f),
                    dt > 0f ? Mathf.Clamp01(dt * 12f) : 1f);

                // Subtle child scale vs adult scale + cozy walking bob animation
                float ageScale = v.Age < 14 ? 0.72f : 1.0f;
                bool isMoving = v.Path != null && v.PathIndex < v.Path.Count;
                if (handle.BodyRoot != null)
                {
                    handle.WalkPhase += dt * (isMoving ? 10.5f : (v.State == VillagerState.Working || v.State == VillagerState.Building ? 6.5f : 0f));
                    float bob = isMoving ? Mathf.Abs(Mathf.Sin(handle.WalkPhase)) * 0.11f : 0f;
                    float tilt = (v.State == VillagerState.Working || v.State == VillagerState.Building) ? Mathf.Sin(handle.WalkPhase) * 8f : 0f;
                    handle.BodyRoot.localPosition = new Vector3(0f, bob, 0f);
                    handle.BodyRoot.localRotation = Quaternion.Euler(tilt, 0f, 0f);
                    handle.BodyRoot.localScale = Vector3.one * ageScale;
                }

                // Carried physical bundle tinted by resource type
                if (handle.CarriedBundle != null)
                {
                    handle.CarriedBundle.gameObject.SetActive(v.IsCarrying);
                    if (v.IsCarrying && handle.CarriedRenderer != null && handle.CarriedRenderer.material.HasProperty("_BaseColor"))
                    {
                        Color bundleCol = v.CarriedResource switch
                        {
                            ResourceType.Bamboo => new Color(0.50f, 0.70f, 0.30f),
                            ResourceType.Stone => new Color(0.60f, 0.58f, 0.54f),
                            ResourceType.Paddy or ResourceType.Rice => new Color(0.92f, 0.78f, 0.28f),
                            ResourceType.Iron => new Color(0.38f, 0.42f, 0.48f),
                            _ => new Color(0.55f, 0.36f, 0.20f)
                        };
                        handle.CarriedRenderer.material.SetColor("_BaseColor", bundleCol);
                    }
                }

                if (handle.MilitiaSpear != null)
                    handle.MilitiaSpear.gameObject.SetActive(v.IsMilitiaActive);

                // Floating emotion symbol facing camera
                if (handle.EmotionBadge != null)
                {
                    string sym = ViLocalization.GetEmotionSymbol(v.Emotion);
                    bool show = !string.IsNullOrEmpty(sym) && (v.Id == SelectedVillagerId || v.Emotion == VillagerEmotion.Hungry || v.Emotion == VillagerEmotion.Cold || v.Emotion == VillagerEmotion.Social || v.Emotion == VillagerEmotion.Alert || v.Emotion == VillagerEmotion.Happy);
                    handle.EmotionBadge.gameObject.SetActive(show);
                    if (show)
                    {
                        handle.EmotionBadge.text = sym;
                        handle.EmotionBadge.color = v.Emotion switch
                        {
                            VillagerEmotion.Hungry or VillagerEmotion.Alert => new Color(1f, 0.42f, 0.30f),
                            VillagerEmotion.Cold => new Color(0.55f, 0.85f, 1f),
                            VillagerEmotion.Happy or VillagerEmotion.Social => new Color(1f, 0.86f, 0.35f),
                            _ => Color.white
                        };
                        if (cam != null)
                            handle.EmotionBadge.transform.rotation = cam.transform.rotation;
                    }
                }
            }

            var toRemove = new List<int>();
            foreach (var kv in _villagerVisuals)
                if (!alive.Contains(kv.Key)) toRemove.Add(kv.Key);
            for (int i = 0; i < toRemove.Count; i++)
            {
                if (_villagerVisuals[toRemove[i]] != null) Destroy(_villagerVisuals[toRemove[i]].gameObject);
                _villagerVisuals.Remove(toRemove[i]);
            }
        }

        private void SyncThreatsAndArrows()
        {
            var alive = new HashSet<int>();
            for (int i = 0; i < Sim.Threats.Count; i++)
            {
                var t = Sim.Threats[i];
                alive.Add(t.Id);
                if (!_threatVisuals.TryGetValue(t.Id, out var go))
                {
                    go = _factory.CreateThreatVisual(t, _threatsRoot);
                    _threatVisuals[t.Id] = go;
                }
                float y = Sim.Grid.SampleHeight(t.X, t.Z);
                go.transform.position = new Vector3(t.X, y, t.Z);
                go.transform.rotation = Quaternion.Euler(0f, t.FacingY, 0f);
            }

            var toRemove = new List<int>();
            foreach (var kv in _threatVisuals)
                if (!alive.Contains(kv.Key)) toRemove.Add(kv.Key);
            for (int i = 0; i < toRemove.Count; i++)
            {
                if (_threatVisuals[toRemove[i]] != null) Destroy(_threatVisuals[toRemove[i]]);
                _threatVisuals.Remove(toRemove[i]);
            }

            // Pooled Watchtower arrow arcs
            while (_arrowPool.Count < Sim.ActiveArrows.Count)
                _arrowPool.Add(_factory.CreateArrowVisual(_arrowsRoot));

            for (int i = 0; i < _arrowPool.Count; i++)
            {
                bool active = i < Sim.ActiveArrows.Count;
                _arrowPool[i].SetActive(active);
                if (!active) continue;

                var a = Sim.ActiveArrows[i];
                float p = Mathf.Clamp01(a.Age / a.Duration);
                Vector3 p0 = new Vector3(a.From.X, Sim.Grid.SampleHeight(a.From.X, a.From.Z) + 4.4f, a.From.Z);
                Vector3 p1 = new Vector3(a.To.X, Sim.Grid.SampleHeight(a.To.X, a.To.Z) + 0.9f, a.To.Z);
                Vector3 pos = Vector3.Lerp(p0, p1, p);
                pos.y += Mathf.Sin(p * Mathf.PI) * 3.5f;
                _arrowPool[i].transform.position = pos;
                _arrowPool[i].transform.LookAt(p1);
            }
        }
    }
}
