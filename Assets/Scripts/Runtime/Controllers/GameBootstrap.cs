using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering.Universal;
using WhereKingdomsGrow.Core.Localization;
using WhereKingdomsGrow.Core.Model;
using WhereKingdomsGrow.Core.Systems;
using WhereKingdomsGrow.Runtime.Contracts;
using WhereKingdomsGrow.Runtime.Profiles;
using WhereKingdomsGrow.Runtime.UI;
using WhereKingdomsGrow.Runtime.Visuals;

namespace WhereKingdomsGrow.Runtime.Controllers
{
    /// <summary>
    /// Root Unity scene orchestrator connecting the Pure C# WorldSimulation to Unity 6 URP visuals,
    /// camera, organic placement, audio, 5 Save Slots + Auto-Save, and Vietnamese HUD.
    /// Implements IGameReadModel and IGameCommandBus so UI agents stay cleanly decoupled.
    /// </summary>
    public class GameBootstrap : MonoBehaviour, IGameReadModel, IGameCommandBus
    {
        [Serializable]
        private class SaveSlotEnvelope
        {
            public SaveSlotInfo Meta;
            public SimulationSaveData SimData;
        }

        private const int RiverLanternCount = 14;
        private const string PrefMasterVol = "WKG_MasterVolume";
        private const string PrefMusicVol = "WKG_MusicVolume";
        private const string PrefAmbientVol = "WKG_AmbientVolume";
        private const string PrefSfxVol = "WKG_SfxVolume";
        private const string PrefCamPan = "WKG_CameraPanMultiplier";
        private const string PrefWeatherFx = "WKG_WeatherEffectsEnabled";

        [Header("Optional Swappable Profiles (Drag Blender 3D / Audio assets here!)")]
        public VisualRegistrySO VisualRegistry;
        public AudioLibrarySO AudioLibrary;

        [Header("Startup Settings")]
        public int DefaultSeedValue = 2026;
        public bool DefaultPeacefulValue = false;

        public WorldSimulation Sim { get; private set; }
        public SeamlessRtsCamera RtsCamera { get; private set; }
        public PlacementController Placement { get; private set; }
        public AmbientAudioController Audio { get; private set; }
        public VietnameseHudController Hud { get; private set; }

        public int SelectedBuildingId { get; private set; } = -1;
        public int SelectedVillagerId { get; private set; } = -1;
        public VisualRenderMode ActiveRenderMode { get; private set; } = VisualRenderMode.PrimitiveGreybox;

        // IGameReadModel projection properties
        public bool IsFollowingVillager => RtsCamera != null && RtsCamera.IsFollowing;
        public bool IsMuted => Audio != null && Audio.Muted;
        public int DefaultSeed => DefaultSeedValue;
        public bool DefaultPeacefulMode => DefaultPeacefulValue;
        public string PlacementStatusText => Placement != null ? Placement.PlacementStatusText : "";
        public Vector3 CameraFocusWorldPos => RtsCamera != null
            ? RtsCamera.CurrentFocusPosition
            : new Vector3(WorldGrid.WorldSize * 0.5f, 4f, WorldGrid.WorldSize * 0.5f);
        public UserSettingsData UserSettings => _userSettings;

        private readonly UserSettingsData _userSettings = new UserSettingsData();
        private readonly List<SaveSlotInfo> _cachedSaveSlots = new List<SaveSlotInfo>(6);
        private bool _saveSlotsDirty = true;

        private TerrainViewController _terrainView;
        private DayNightLightingController _lighting;
        private CozyVfxController _cozyVfx;
        private IVillageModelFactory _activeFactory;
        private IVillageModelFactory _greyboxFactory;
        private IVillageModelFactory _proceduralFactory;
        private IVillageModelFactory _blenderFactory;

        public CozyVfxController CozyVfx => _cozyVfx;

        private Transform _buildingsRoot;
        private Transform _villagersRoot;
        private Transform _buffaloesRoot;
        private Transform _nodesRoot;
        private Transform _threatsRoot;
        private Transform _arrowsRoot;
        private Transform _tradeBoatRoot;
        private Transform _lanternsRoot;

        private readonly Dictionary<int, BuildingVisualHandle> _buildingVisuals = new Dictionary<int, BuildingVisualHandle>();
        private readonly Dictionary<int, VillagerVisualHandle> _villagerVisuals = new Dictionary<int, VillagerVisualHandle>();
        private readonly Dictionary<int, GameObject> _buffaloVisuals = new Dictionary<int, GameObject>();
        private readonly Dictionary<int, VillagerAnimatorBridge> _buffaloBridges = new Dictionary<int, VillagerAnimatorBridge>();
        private readonly Dictionary<int, GameObject> _nodeVisuals = new Dictionary<int, GameObject>();
        private readonly Dictionary<int, GameObject> _threatVisuals = new Dictionary<int, GameObject>();
        private readonly Dictionary<BuildingType, Sprite> _buildingIcons = new Dictionary<BuildingType, Sprite>();
        private readonly List<Texture2D> _fallbackIconTextures = new List<Texture2D>();
        private readonly List<Sprite> _fallbackIconSprites = new List<Sprite>();
        private readonly List<GameObject> _arrowPool = new List<GameObject>();
        private GameObject _tradeBoatVisual;
        private readonly List<GameObject> _riverLanterns = new List<GameObject>(RiverLanternCount);
        private readonly List<Vector3> _riverLanternAnchors = new List<Vector3>(RiverLanternCount);
        private readonly float[] _riverLanternDriftOffsets = new float[RiverLanternCount];

        private string LegacySaveFilePath => Path.Combine(Application.persistentDataPath, "where_kingdoms_grow_save.json");

        private void Awake()
        {
            EnsureEventSystem();

            // Load optional Resources fallback if not wired in Inspector
            if (VisualRegistry == null) VisualRegistry = Resources.Load<VisualRegistrySO>("VisualRegistry");
            if (AudioLibrary == null) AudioLibrary = Resources.Load<AudioLibrarySO>("AudioLibrary");

            Sim = new WorldSimulation();
            _greyboxFactory = new GreyboxModelFactory();
            _proceduralFactory = new VietnameseModelFactory(VisualRegistry, useCustomOverrides: false);
            _blenderFactory = new VietnameseModelFactory(VisualRegistry, useCustomOverrides: true);
            ActiveRenderMode = VisualRegistry != null ? VisualRegistry.DefaultRenderMode : VisualRenderMode.PrimitiveGreybox;
            _activeFactory = ResolveFactory(ActiveRenderMode);

            _buildingsRoot = new GameObject("Buildings").transform;
            _villagersRoot = new GameObject("Villagers").transform;
            _buffaloesRoot = new GameObject("Buffaloes").transform;
            _nodesRoot = new GameObject("NaturalResources").transform;
            _threatsRoot = new GameObject("Threats").transform;
            _arrowsRoot = new GameObject("Arrows").transform;
            _tradeBoatRoot = new GameObject("TradeBoat").transform;
            _lanternsRoot = new GameObject("RiverLanterns").transform;

            _terrainView = GetComponentInChildren<TerrainViewController>() ?? new GameObject("TerrainView").AddComponent<TerrainViewController>();
            _terrainView.Initialize();

            _lighting = GetComponentInChildren<DayNightLightingController>() ?? new GameObject("DayNightLighting").AddComponent<DayNightLightingController>();
            _lighting.Initialize();

            _cozyVfx = GetComponentInChildren<CozyVfxController>() ?? new GameObject("CozyVfx").AddComponent<CozyVfxController>();
            _cozyVfx.Initialize();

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
            var camData = cam.GetComponent<UniversalAdditionalCameraData>();
            if (camData != null)
                camData.renderPostProcessing = true;

            RtsCamera = cam.GetComponent<SeamlessRtsCamera>() ?? cam.gameObject.AddComponent<SeamlessRtsCamera>();

            Audio = GetComponentInChildren<AmbientAudioController>() ?? new GameObject("AmbientAudio").AddComponent<AmbientAudioController>();
            Audio.Initialize(AudioLibrary);

            LoadAndApplyUserSettings();

            Placement = GetComponentInChildren<PlacementController>() ?? new GameObject("PlacementController").AddComponent<PlacementController>();
            Placement.Initialize(Sim, _activeFactory, cam);
            Placement.OnBuildingSelected += SelectBuilding;
            Placement.OnVillagerSelected += SelectVillager;
            Placement.OnSelectionCleared += ClearSelection;

            Sim.OnSfxRequested += key => Audio.PlaySfx(key);
            Sim.OnToast += msg => Hud?.ShowToast(msg);
            Sim.OnSeasonAutoSaveRequested += HandleSeasonAutoSaveRequested;

            Hud = GetComponentInChildren<VietnameseHudController>() ?? new GameObject("VietnameseHUD").AddComponent<VietnameseHudController>();
            Hud.Initialize(this, this);

            // Start a live preview village right away behind the Start Overlay!
            StartNewVillage(DefaultSeedValue, DefaultPeacefulValue, showWelcome: true);
        }

        private void HandleSeasonAutoSaveRequested()
        {
            if (Sim == null) return;
            SaveToSlot(-1, "Tự động lưu đầu mùa");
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

        public bool HasSaveFile
        {
            get
            {
                for (int slot = -1; slot <= 4; slot++)
                {
                    string path = GetSlotFilePath(slot);
                    if (!string.IsNullOrEmpty(path) && File.Exists(path))
                        return true;
                }
                return File.Exists(LegacySaveFilePath);
            }
        }

        public IReadOnlyList<SaveSlotInfo> GetSaveSlots()
        {
            if (_saveSlotsDirty || _cachedSaveSlots.Count != 6)
            {
                _cachedSaveSlots.Clear();
                for (int slot = -1; slot <= 4; slot++)
                {
                    _cachedSaveSlots.Add(ReadSaveSlotInfo(slot));
                }
                _saveSlotsDirty = false;
            }
            return _cachedSaveSlots;
        }

        private string GetSlotFilePath(int slotIndex)
        {
            if (slotIndex == -1)
                return Path.Combine(Application.persistentDataPath, "wkg_autosave.json");
            if (slotIndex >= 0 && slotIndex <= 4)
                return Path.Combine(Application.persistentDataPath, $"wkg_slot_{slotIndex}.json");
            return null;
        }

        private static string GetDefaultSlotName(int slotIndex)
        {
            return slotIndex == -1 ? "Tự động lưu đầu mùa" : $"Ô lưu {slotIndex + 1}";
        }

        private SaveSlotInfo ReadSaveSlotInfo(int slotIndex)
        {
            string defaultName = GetDefaultSlotName(slotIndex);
            string path = GetSlotFilePath(slotIndex);
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                return new SaveSlotInfo
                {
                    SlotIndex = slotIndex,
                    Exists = false,
                    SlotName = defaultName,
                    VillageName = "",
                    Year = 0,
                    Season = Season.Spring,
                    Population = 0,
                    SavedAtText = ""
                };
            }

            try
            {
                string json = File.ReadAllText(path);
                if (string.IsNullOrWhiteSpace(json))
                    return CreateEmptySlotInfo(slotIndex, defaultName);

                var envelope = JsonUtility.FromJson<SaveSlotEnvelope>(json);
                if (envelope != null && envelope.Meta != null && envelope.Meta.Exists &&
                    envelope.SimData != null && IsValidSaveData(envelope.SimData))
                {
                    envelope.Meta.SlotIndex = slotIndex;
                    if (string.IsNullOrEmpty(envelope.Meta.SlotName))
                        envelope.Meta.SlotName = defaultName;
                    return envelope.Meta;
                }

                // Fallback for legacy raw SimulationSaveData
                var raw = JsonUtility.FromJson<SimulationSaveData>(json);
                if (IsValidSaveData(raw))
                {
                    return new SaveSlotInfo
                    {
                        SlotIndex = slotIndex,
                        Exists = true,
                        SlotName = defaultName,
                        VillageName = raw.VillageName,
                        Year = Math.Max(1, raw.Year),
                        Season = raw.CurrentSeason,
                        Population = raw.Villagers != null ? raw.Villagers.Count : 0,
                        SavedAtText = File.GetLastWriteTime(path).ToString("dd/MM/yyyy HH:mm")
                    };
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[WKG] Could not read metadata for save slot {slotIndex}: {ex.Message}");
            }

            return CreateEmptySlotInfo(slotIndex, defaultName);
        }

        private static SaveSlotInfo CreateEmptySlotInfo(int slotIndex, string slotName)
        {
            return new SaveSlotInfo
            {
                SlotIndex = slotIndex,
                Exists = false,
                SlotName = slotName,
                VillageName = "",
                Year = 0,
                Season = Season.Spring,
                Population = 0,
                SavedAtText = ""
            };
        }

        private static bool IsValidSaveData(SimulationSaveData data)
        {
            if (data == null) return false;
            return !string.IsNullOrEmpty(data.VillageName) || (data.Buildings != null && data.Buildings.Count > 0);
        }

        private void LoadAndApplyUserSettings()
        {
            _userSettings.MasterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefMasterVol, 1.0f));
            _userSettings.MusicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefMusicVol, 0.7f));
            _userSettings.AmbientVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefAmbientVol, 0.8f));
            _userSettings.SfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefSfxVol, 0.9f));
            _userSettings.CameraPanMultiplier = Mathf.Clamp(PlayerPrefs.GetFloat(PrefCamPan, 1.0f), 0.4f, 2.5f);
            _userSettings.WeatherEffectsEnabled = PlayerPrefs.GetInt(PrefWeatherFx, 1) != 0;
            ApplyUserSettingsToSubsystems();
        }

        private void ApplyUserSettingsToSubsystems()
        {
            if (Audio != null)
            {
                Audio.ApplyVolumeSettings(
                    _userSettings.MasterVolume,
                    _userSettings.MusicVolume,
                    _userSettings.AmbientVolume,
                    _userSettings.SfxVolume);
            }
            if (RtsCamera != null)
                RtsCamera.PanSpeedMultiplier = _userSettings.CameraPanMultiplier;
            if (_lighting != null)
                _lighting.WeatherEffectsEnabled = _userSettings.WeatherEffectsEnabled;
            if (_cozyVfx != null)
                _cozyVfx.EffectsEnabled = _userSettings.WeatherEffectsEnabled;
        }

        public Sprite GetBuildingIcon(BuildingType type)
        {
            if (_buildingIcons.TryGetValue(type, out Sprite cached) && cached != null)
                return cached;

            Sprite loaded = Resources.Load<Sprite>($"Thumbnails/Icon_{type}");
            if (loaded != null)
            {
                _buildingIcons[type] = loaded;
                return loaded;
            }

            Sprite fallback = CreateFallbackBuildingIcon(type);
            _buildingIcons[type] = fallback;
            return fallback;
        }

        private Sprite CreateFallbackBuildingIcon(BuildingType type)
        {
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
            {
                name = $"WKG_FallbackIconTex_{type}",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            BuildingCategory category = BuildingCatalog.TryGet(type, out var def)
                ? def.Category
                : BuildingCategory.Housing;

            Color bgTop;
            Color bgBot;
            Color accent;
            switch (category)
            {
                case BuildingCategory.Housing:
                    bgTop = new Color(0.28f, 0.17f, 0.12f, 1f);
                    bgBot = new Color(0.15f, 0.09f, 0.07f, 1f);
                    accent = new Color(0.84f, 0.34f, 0.22f, 1f);
                    break;
                case BuildingCategory.Food:
                    bgTop = new Color(0.16f, 0.28f, 0.17f, 1f);
                    bgBot = new Color(0.09f, 0.16f, 0.10f, 1f);
                    accent = new Color(0.86f, 0.72f, 0.24f, 1f);
                    break;
                case BuildingCategory.Resource:
                    bgTop = new Color(0.24f, 0.20f, 0.14f, 1f);
                    bgBot = new Color(0.13f, 0.11f, 0.08f, 1f);
                    accent = new Color(0.68f, 0.48f, 0.26f, 1f);
                    break;
                default: // Defense
                    bgTop = new Color(0.27f, 0.15f, 0.14f, 1f);
                    bgBot = new Color(0.14f, 0.08f, 0.08f, 1f);
                    accent = new Color(0.88f, 0.56f, 0.22f, 1f);
                    break;
            }

            Color borderCol = new Color(0.76f, 0.58f, 0.28f, 1f);
            Color wallCol = new Color(0.90f, 0.84f, 0.72f, 1f);
            Color woodCol = new Color(0.36f, 0.22f, 0.13f, 1f);
            var pixels = new Color32[size * size];

            float half = (size - 1) * 0.5f;
            float radius = 9f;
            float innerHalf = half - 2f - radius;

            for (int y = 0; y < size; y++)
            {
                float ny = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    float nx = x / (float)(size - 1);
                    float dx = Mathf.Max(0f, Mathf.Abs(x - half) - innerHalf);
                    float dy = Mathf.Max(0f, Mathf.Abs(y - half) - innerHalf);
                    float dist = Mathf.Sqrt(dx * dx + dy * dy) - radius;

                    if (dist > 1f)
                    {
                        pixels[y * size + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    Color c = Color.Lerp(bgBot, bgTop, ny);
                    if (dist > -1.8f)
                        c = borderCol;

                    // Crisp Vietnamese curved-roof building silhouette emblem
                    bool inBase = nx >= 0.26f && nx <= 0.74f && ny >= 0.20f && ny <= 0.48f;
                    bool inDoor = nx >= 0.44f && nx <= 0.56f && ny >= 0.20f && ny <= 0.38f;
                    float roofT = Mathf.Clamp01((ny - 0.46f) / 0.26f);
                    float roofHalfW = Mathf.Lerp(0.34f, 0.08f, roofT);
                    bool inRoof = ny >= 0.46f && ny <= 0.72f && Mathf.Abs(nx - 0.5f) <= roofHalfW;

                    if (inBase) c = inDoor ? woodCol : wallCol;
                    if (inRoof) c = accent;

                    float alpha = Mathf.Clamp01(1f - dist);
                    c.a = alpha;
                    pixels[y * size + x] = c;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: true);

            var sprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
            sprite.name = $"FallbackIcon_{type}";
            _fallbackIconTextures.Add(tex);
            _fallbackIconSprites.Add(sprite);
            return sprite;
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _fallbackIconSprites.Count; i++)
            {
                if (_fallbackIconSprites[i] != null)
                    Destroy(_fallbackIconSprites[i]);
            }
            _fallbackIconSprites.Clear();

            for (int i = 0; i < _fallbackIconTextures.Count; i++)
            {
                if (_fallbackIconTextures[i] != null)
                    Destroy(_fallbackIconTextures[i]);
            }
            _fallbackIconTextures.Clear();
            _buildingIcons.Clear();
        }

        private IVillageModelFactory ResolveFactory(VisualRenderMode mode) => mode switch
        {
            VisualRenderMode.PrimitiveGreybox => _greyboxFactory,
            VisualRenderMode.ProceduralLowPoly => _proceduralFactory,
            VisualRenderMode.BlenderCustomAssets => _blenderFactory,
            _ => _greyboxFactory
        };

        // ==================== IGameCommandBus ====================

        public void SetTimeSpeed(float speed)
        {
            if (Sim != null) Sim.Time.SpeedMultiplier = speed;
        }

        public void SetPeacefulMode(bool peaceful)
        {
            if (Sim != null) Sim.Defense.SetPeacefulMode(Sim, peaceful);
        }

        public void SetMuted(bool muted)
        {
            if (Audio != null) Audio.SetMuted(muted);
        }

        public void SetAutoAssignWorkers(bool enabled)
        {
            if (Sim == null) return;
            Sim.Economy.AutoAssignWorkers = enabled;
            Sim.NotifyToast(enabled
                ? "Đã bật Tự động phân bổ nhân công."
                : "Đã tắt Tự động phân bổ — bạn tự điều phối (+/-).");
        }

        public void ToggleMilitiaRally()
        {
            if (Sim == null) return;
            if (Sim.Defense.PeacefulMode)
            {
                Sim.NotifyToast("Làng đang ở Chế độ Hòa bình — không cần triệu tập Dân binh.");
                return;
            }
            Sim.Defense.ToggleMilitiaRally(Sim, !Sim.Defense.MilitiaRallied);
        }

        public void BeginPlaceBuilding(BuildingType type) => Placement?.BeginPlaceBuilding(type);
        public void BeginRoadBrush() => Placement?.BeginRoadBrush();
        public void CancelTool() => Placement?.CancelTool();

        public void AdjustBuildingWorkers(int buildingId, int delta)
        {
            if (Sim == null) return;
            var b = Sim.GetBuildingById(buildingId);
            Sim.Economy.AdjustDesiredWorkers(Sim, b, delta);
        }

        public bool UpgradeBuilding(int buildingId, out string message)
        {
            message = "";
            if (Sim == null) return false;
            var b = Sim.GetBuildingById(buildingId);
            if (b == null) return false;
            return Sim.Economy.StartUpgradeBuilding(Sim, b, out message);
        }

        public bool DemolishBuilding(int buildingId)
        {
            if (Sim == null) return false;
            bool ok = Sim.Economy.DemolishBuilding(Sim, buildingId);
            if (ok && SelectedBuildingId == buildingId)
                ClearSelection();
            return ok;
        }

        public void ToggleFollowSelectedVillager()
        {
            if (RtsCamera == null) return;
            if (RtsCamera.IsFollowing) RtsCamera.StopFollowing();
            else FollowSelectedVillager();
        }

        public void SelectAndFocusVillager(int villagerId, bool follow = false)
        {
            if (Sim == null) return;
            var v = Sim.GetVillagerById(villagerId);
            if (v == null) return;

            SelectVillager(villagerId);
            if (follow)
            {
                FollowSelectedVillager();
            }
            else if (RtsCamera != null)
            {
                RtsCamera.StopFollowing();
                float y = Sim.Grid.SampleWalkableHeight(v.X, v.Z);
                RtsCamera.FocusOn(new Vector3(v.X, y, v.Z), 14f);
            }
        }

        public void SelectAndFocusBuilding(int buildingId)
        {
            if (Sim == null) return;
            var b = Sim.GetBuildingById(buildingId);
            if (b == null) return;

            SelectBuilding(buildingId);
            if (RtsCamera != null)
            {
                float y = Sim.Grid.SampleHeight(b.X, b.Z);
                RtsCamera.FocusOn(new Vector3(b.X, y, b.Z), 20f);
            }
        }

        public void FocusCameraAtWorld(float wx, float wz)
        {
            if (RtsCamera == null) return;
            float clampedX = Mathf.Clamp(wx, 12f, WorldGrid.WorldSize - 12f);
            float clampedZ = Mathf.Clamp(wz, 12f, WorldGrid.WorldSize - 12f);
            float y = Sim != null ? Mathf.Max(WorldGrid.WaterLevel, Sim.Grid.SampleHeight(clampedX, clampedZ)) : 4f;
            RtsCamera.FocusOn(new Vector3(clampedX, y, clampedZ));
        }

        public void ResolveActiveEvent(bool accept)
        {
            if (Sim != null) Sim.Progression.ResolveActiveEvent(Sim, accept);
        }

        public bool ExecuteTradeOffer(int offerIndex)
        {
            return Sim != null && Sim.Trade.TryExecuteOffer(Sim, offerIndex);
        }

        public void ApplyUserSettings(UserSettingsData settings)
        {
            if (settings == null) return;

            _userSettings.MasterVolume = Mathf.Clamp01(settings.MasterVolume);
            _userSettings.MusicVolume = Mathf.Clamp01(settings.MusicVolume);
            _userSettings.AmbientVolume = Mathf.Clamp01(settings.AmbientVolume);
            _userSettings.SfxVolume = Mathf.Clamp01(settings.SfxVolume);
            _userSettings.CameraPanMultiplier = Mathf.Clamp(settings.CameraPanMultiplier, 0.4f, 2.5f);
            _userSettings.WeatherEffectsEnabled = settings.WeatherEffectsEnabled;

            PlayerPrefs.SetFloat(PrefMasterVol, _userSettings.MasterVolume);
            PlayerPrefs.SetFloat(PrefMusicVol, _userSettings.MusicVolume);
            PlayerPrefs.SetFloat(PrefAmbientVol, _userSettings.AmbientVolume);
            PlayerPrefs.SetFloat(PrefSfxVol, _userSettings.SfxVolume);
            PlayerPrefs.SetFloat(PrefCamPan, _userSettings.CameraPanMultiplier);
            PlayerPrefs.SetInt(PrefWeatherFx, _userSettings.WeatherEffectsEnabled ? 1 : 0);
            PlayerPrefs.Save();

            ApplyUserSettingsToSubsystems();
        }

        public void NotifyToast(string message) => Sim?.NotifyToast(message);

        public void QuitGame()
        {
            ApplyUserSettings(_userSettings);
            if (!Application.isEditor)
                Application.Quit();
        }

        public void SetRenderMode(VisualRenderMode mode)
        {
            if (ActiveRenderMode == mode && _activeFactory != null) return;
            ActiveRenderMode = mode;
            _activeFactory = ResolveFactory(mode);
            Placement?.SetModelFactory(_activeFactory);
            RebuildAllVisuals();
            UpdateSelectionRings();

            string label = mode switch
            {
                VisualRenderMode.PrimitiveGreybox => "Greybox (Hình thể cơ bản — tối ưu tốc độ test)",
                VisualRenderMode.ProceduralLowPoly => "Low-Poly Stylized (Dựng sẵn bằng code)",
                VisualRenderMode.BlenderCustomAssets => "Blender 3D Custom (Ưu tiên Prefab từ VisualRegistry)",
                _ => mode.ToString()
            };
            Sim?.NotifyToast($"Đã chuyển chế độ hiển thị: {label}");
        }

        public void StartNewVillage(int seed, bool peacefulMode, bool showWelcome = false)
        {
            ClearSelection();
            Placement?.CancelTool();
            Sim.InitializeNewVillage(seed, peacefulMode);
            RebuildAllVisuals();
            RtsCamera?.Initialize(Sim.Grid);
            Sim.Time.SpeedMultiplier = showWelcome ? 0f : 1f;
            Hud?.SetWelcomeVisible(showWelcome);
        }

        public bool SaveVillage()
        {
            return SaveToSlot(0);
        }

        public bool LoadVillage()
        {
            // Load the most recently written existing slot (-1..4), falling back to legacy save file
            int latestSlot = -99;
            DateTime latestUtc = DateTime.MinValue;
            for (int slot = -1; slot <= 4; slot++)
            {
                string path = GetSlotFilePath(slot);
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                {
                    DateTime wt = File.GetLastWriteTimeUtc(path);
                    if (wt >= latestUtc)
                    {
                        latestUtc = wt;
                        latestSlot = slot;
                    }
                }
            }

            if (latestSlot != -99)
                return LoadFromSlot(latestSlot);

            if (File.Exists(LegacySaveFilePath))
                return LoadFromFilePath(LegacySaveFilePath);

            Sim?.NotifyToast("Chưa có bản lưu nào trước đó.");
            return false;
        }

        public bool SaveToSlot(int slotIndex, string customName = null)
        {
            if (Sim == null) return false;
            string path = GetSlotFilePath(slotIndex);
            if (string.IsNullOrEmpty(path)) return false;

            try
            {
                string slotName = string.IsNullOrWhiteSpace(customName) ? GetDefaultSlotName(slotIndex) : customName.Trim();
                var meta = new SaveSlotInfo
                {
                    SlotIndex = slotIndex,
                    Exists = true,
                    SlotName = slotName,
                    VillageName = Sim.VillageName,
                    Year = Sim.Time.Year,
                    Season = Sim.Time.CurrentSeason,
                    Population = Sim.Villagers.Count,
                    SavedAtText = DateTime.Now.ToString("dd/MM/yyyy HH:mm")
                };

                var envelope = new SaveSlotEnvelope
                {
                    Meta = meta,
                    SimData = Sim.ExportSaveData()
                };

                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                string json = JsonUtility.ToJson(envelope, true);
                File.WriteAllText(path, json);
                _saveSlotsDirty = true;

                if (slotIndex == -1)
                {
                    Sim.NotifyToast($"Tự động lưu đầu mùa ({ViLocalization.GetSeasonName(Sim.Time.CurrentSeason)} Năm {Sim.Time.Year}).");
                }
                else
                {
                    Sim.NotifyToast($"Đã lưu {Sim.VillageName} vào {slotName}!");
                    Audio?.PlaySfx("event_chime");
                }
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[WKG] Save slot {slotIndex} failed: {ex.Message}");
                Sim.NotifyToast("Không thể lưu file — vui lòng kiểm tra Console.");
                return false;
            }
        }

        public bool LoadFromSlot(int slotIndex)
        {
            string path = GetSlotFilePath(slotIndex);
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                Sim?.NotifyToast("Ô lưu này hiện đang trống.");
                return false;
            }
            return LoadFromFilePath(path);
        }

        public bool DeleteSaveSlot(int slotIndex)
        {
            string path = GetSlotFilePath(slotIndex);
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
                return false;

            try
            {
                File.Delete(path);
                _saveSlotsDirty = true;
                Sim?.NotifyToast($"Đã xóa bản lưu ({GetDefaultSlotName(slotIndex)}).");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[WKG] Delete save slot {slotIndex} failed: {ex.Message}");
                return false;
            }
        }

        private bool LoadFromFilePath(string path)
        {
            if (Sim == null || string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                Sim?.NotifyToast("Tệp lưu không tồn tại.");
                return false;
            }

            try
            {
                string json = File.ReadAllText(path);
                if (string.IsNullOrWhiteSpace(json))
                {
                    Sim.NotifyToast("Tệp lưu bị trống hoặc hỏng.");
                    return false;
                }

                SimulationSaveData simData = null;

                var envelope = JsonUtility.FromJson<SaveSlotEnvelope>(json);
                if (envelope != null && envelope.SimData != null && IsValidSaveData(envelope.SimData))
                {
                    simData = envelope.SimData;
                }
                else
                {
                    var raw = JsonUtility.FromJson<SimulationSaveData>(json);
                    if (IsValidSaveData(raw))
                        simData = raw;
                }

                if (simData == null)
                {
                    Sim.NotifyToast("Tệp lưu bị lỗi hoặc không tương thích.");
                    return false;
                }

                ClearSelection();
                Placement?.CancelTool();
                Sim.LoadSaveData(simData);
                RebuildAllVisuals();
                RtsCamera?.Initialize(Sim.Grid);
                Sim.Time.SpeedMultiplier = 1f;
                Hud?.SetWelcomeVisible(false);
                Audio?.PlaySfx("tier_up");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[WKG] Load failed ({path}): {ex.Message}");
                Sim.NotifyToast("Tệp lưu bị lỗi hoặc không tương thích.");
                return false;
            }
        }

        public void SelectBuilding(int buildingId)
        {
            SelectedBuildingId = buildingId;
            SelectedVillagerId = -1;
            RtsCamera?.StopFollowing();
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
            RtsCamera?.StopFollowing();
            UpdateSelectionRings();
        }

        public void FollowSelectedVillager()
        {
            if (RtsCamera != null && SelectedVillagerId != -1 && _villagerVisuals.TryGetValue(SelectedVillagerId, out var handle))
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
            ClearChildPool(_buffaloesRoot, _buffaloVisuals);
            _buffaloBridges.Clear();
            ClearChildPool(_nodesRoot, _nodeVisuals);
            ClearChildPool(_threatsRoot, _threatVisuals);
            ClearTransformChildren(_tradeBoatRoot);
            ClearTransformChildren(_lanternsRoot);
            _tradeBoatVisual = null;
            _riverLanterns.Clear();

            for (int i = 0; i < Sim.Grid.ResourceNodes.Count; i++)
            {
                var node = Sim.Grid.ResourceNodes[i];
                var go = _activeFactory.CreateResourceNodeVisual(node, _nodesRoot);
                float y = Sim.Grid.SampleHeight(node.X, node.Z);
                go.transform.position = new Vector3(node.X, y, node.Z);
                go.transform.rotation = Quaternion.Euler(0f, node.RotationY, 0f);
                go.transform.localScale = Vector3.one * node.Scale;
                _nodeVisuals[node.Id] = go;
            }

            // Build merchant trade boat & 14 festival floating river lanterns from active factory
            _tradeBoatVisual = _activeFactory.CreateTradeBoatVisual(_tradeBoatRoot);
            if (_tradeBoatVisual != null) _tradeBoatVisual.SetActive(false);

            CacheWaterLanternAnchors();
            for (int i = 0; i < RiverLanternCount; i++)
            {
                var lantern = _activeFactory.CreateRiverLanternVisual(_lanternsRoot);
                if (lantern != null)
                {
                    lantern.SetActive(false);
                    _riverLanterns.Add(lantern);
                }
                _riverLanternDriftOffsets[i] = i * 1.37f;
            }

            SyncVisuals(0f);
        }

        private void CacheWaterLanternAnchors()
        {
            _riverLanternAnchors.Clear();
            var waterCells = new List<Vector3>();
            for (int gz = 14; gz < WorldGrid.GridSize - 14; gz += 2)
            {
                for (int gx = 14; gx < WorldGrid.GridSize - 14; gx += 2)
                {
                    if (Sim.Grid.IsWater(gx, gz) &&
                        Sim.Grid.IsWater(gx + 1, gz) &&
                        Sim.Grid.IsWater(gx - 1, gz))
                    {
                        Vec2f wp = Sim.Grid.GridToWorld(gx, gz);
                        waterCells.Add(new Vector3(wp.X, WorldGrid.WaterLevel + 0.08f, wp.Z));
                    }
                }
            }

            if (waterCells.Count == 0)
            {
                float c = WorldGrid.WorldSize * 0.5f;
                for (int i = 0; i < RiverLanternCount; i++)
                    _riverLanternAnchors.Add(new Vector3(c + i * 1.5f, WorldGrid.WaterLevel + 0.08f, c));
                return;
            }

            for (int i = 0; i < RiverLanternCount; i++)
            {
                int idx = Mathf.Min(waterCells.Count - 1, (int)((i + 0.5f) / RiverLanternCount * waterCells.Count));
                _riverLanternAnchors.Add(waterCells[idx]);
            }
        }

        private static void ClearTransformChildren(Transform parent)
        {
            if (parent == null) return;
            for (int i = parent.childCount - 1; i >= 0; i--)
                Destroy(parent.GetChild(i).gameObject);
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
            if (_cozyVfx != null)
                _cozyVfx.SyncAtmosphere(Sim.Time);
            if (Audio != null)
            {
                Audio.SyncWeather(Sim.Time.CurrentWeather);
                Audio.SyncSeasonMusic(Sim.Time.CurrentSeason, Sim.FestivalHappinessBoost > 0f);
            }

            SyncBuildings();
            SyncResourceNodes();
            SyncVillagers(dt);
            SyncBuffaloes(dt);
            SyncTradeBoat();
            SyncRiverLanterns(dt);
            SyncThreatsAndArrows();
        }

        private void SyncBuildings()
        {
            var aliveIds = new HashSet<int>();
            bool lanternsLit = Sim.Time.AreLanternsLit;
            Camera cam = Camera.main;

            for (int i = 0; i < Sim.Buildings.Count; i++)
            {
                var b = Sim.Buildings[i];
                aliveIds.Add(b.Id);

                if (!_buildingVisuals.TryGetValue(b.Id, out var handle))
                {
                    handle = _activeFactory.CreateBuildingVisual(b, _buildingsRoot);
                    _buildingVisuals[b.Id] = handle;
                }
                else
                {
                    _activeFactory.RebuildBuildingStage(handle, b);
                }

                float y = Sim.Grid.SampleHeight(b.X, b.Z);
                if (b.Type == BuildingType.WoodenBridge)
                    y = Mathf.Max(WorldGrid.WaterLevel + 0.45f, y);
                handle.transform.position = new Vector3(b.X, y, b.Z);
                handle.transform.rotation = Quaternion.Euler(0f, b.RotationY, 0f);

                if (handle.WarmLight != null)
                {
                    bool lit = b.Type == BuildingType.Campfire || lanternsLit;
                    handle.WarmLight.enabled = lit;
                    if (lit && b.Type == BuildingType.Campfire)
                        handle.WarmLight.intensity = 4.2f + Mathf.Sin(Time.time * 7.5f) * 0.45f;
                }

                if (handle.SmokeVfx != null)
                {
                    bool fxEnabled = _cozyVfx == null || _cozyVfx.EffectsEnabled;
                    bool coldOrEvening = lanternsLit || Sim.Time.AmbientTemperatureC < 16f;
                    bool shouldSmoke = fxEnabled && b.IsConstructed && (
                        b.Type == BuildingType.Campfire ||
                        ((b.Type == BuildingType.VillageKitchen || b.Type == BuildingType.Blacksmith) &&
                         (b.AssignedWorkerIds.Count > 0 || coldOrEvening)) ||
                        ((b.Type == BuildingType.TileHouse || b.Type == BuildingType.CommunalHouse) &&
                         (coldOrEvening || Sim.Time.TimeOfDay >= 16.5f || Sim.Time.TimeOfDay < 8.5f)));

                    if (shouldSmoke && !handle.SmokeVfx.isPlaying)
                    {
                        handle.SmokeVfx.Play();
                    }
                    else if (!shouldSmoke && (handle.SmokeVfx.isPlaying || (!fxEnabled && handle.SmokeVfx.particleCount > 0)))
                    {
                        handle.SmokeVfx.Stop(true, fxEnabled
                            ? ParticleSystemStopBehavior.StopEmitting
                            : ParticleSystemStopBehavior.StopEmittingAndClear);
                    }
                }

                // Billboard optional Greybox 3D debug label toward camera
                if (ActiveRenderMode == VisualRenderMode.PrimitiveGreybox && cam != null && handle.ModelRoot != null)
                {
                    Transform lbl = handle.ModelRoot.transform.Find("GreyboxLabel");
                    if (lbl != null)
                        lbl.rotation = cam.transform.rotation;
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

            // Clean removed buildings & stale selection
            if (SelectedBuildingId != -1 && !aliveIds.Contains(SelectedBuildingId))
                SelectedBuildingId = -1;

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
                    handle = _activeFactory.CreateVillagerVisual(v, _villagersRoot);
                    _villagerVisuals[v.Id] = handle;
                }

                float y = Sim.Grid.SampleWalkableHeight(v.X, v.Z);
                Vector3 targetPos = new Vector3(v.X, y, v.Z);
                handle.transform.position = dt > 0f
                    ? Vector3.Lerp(handle.transform.position, targetPos, Mathf.Clamp01(dt * 14f))
                    : targetPos;
                handle.transform.rotation = Quaternion.Slerp(
                    handle.transform.rotation,
                    Quaternion.Euler(0f, v.FacingY, 0f),
                    dt > 0f ? Mathf.Clamp01(dt * 12f) : 1f);

                // Subtle toddler/child scale vs adult scale + cozy walking bob (or custom AnimatorBridge)
                float ageScale = v.Age < 5 ? 0.56f : (v.Age < 14 ? 0.74f : 1.0f);
                bool isMoving = v.Path != null && v.PathIndex < v.Path.Count;
                float moveSpeed01 = isMoving
                    ? Mathf.Clamp01(Sim.Grid.GetMovementSpeedMultiplier(v.X, v.Z, Sim.MudFactor) / 1.45f)
                    : 0f;

                bool hasValidAnimator = handle.AnimatorBridge != null && handle.AnimatorBridge.HasValidAnimator;
                if (handle.AnimatorBridge != null)
                    handle.AnimatorBridge.SyncVillagerState(v.State, isMoving, v.IsCarrying, v.IsMilitiaActive, moveSpeed01);

                if (handle.BodyRoot != null)
                {
                    if (hasValidAnimator)
                    {
                        handle.BodyRoot.localPosition = Vector3.zero;
                        handle.BodyRoot.localRotation = Quaternion.identity;
                        handle.BodyRoot.localScale = Vector3.one * ageScale;
                    }
                    else
                    {
                        handle.WalkPhase += dt * (isMoving ? 10.5f : (v.State == VillagerState.Working || v.State == VillagerState.Building ? 6.5f : 0f));
                        float bob = isMoving ? Mathf.Abs(Mathf.Sin(handle.WalkPhase)) * 0.11f : 0f;
                        float tilt = (v.State == VillagerState.Working || v.State == VillagerState.Building) ? Mathf.Sin(handle.WalkPhase) * 8f : 0f;
                        handle.BodyRoot.localPosition = new Vector3(0f, bob, 0f);
                        handle.BodyRoot.localRotation = Quaternion.Euler(tilt, 0f, 0f);
                        handle.BodyRoot.localScale = Vector3.one * ageScale;
                    }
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

            if (SelectedVillagerId != -1 && !alive.Contains(SelectedVillagerId))
            {
                SelectedVillagerId = -1;
                RtsCamera?.StopFollowing();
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

        private void SyncBuffaloes(float dt)
        {
            var alive = new HashSet<int>();
            for (int i = 0; i < Sim.Buffaloes.Count; i++)
            {
                var buf = Sim.Buffaloes[i];
                alive.Add(buf.Id);

                if (!_buffaloVisuals.TryGetValue(buf.Id, out var go) || go == null)
                {
                    go = _activeFactory.CreateBuffaloVisual(buf, _buffaloesRoot);
                    _buffaloVisuals[buf.Id] = go;
                    _buffaloBridges[buf.Id] = go != null ? go.GetComponentInChildren<VillagerAnimatorBridge>(true) : null;
                }

                float y = Sim.Grid.SampleWalkableHeight(buf.X, buf.Z);
                bool isMoving = buf.Path != null && buf.PathIndex < buf.Path.Count;
                bool isPlowing = buf.AssignedFarmId != -1 && !buf.IsCarrying;

                _buffaloBridges.TryGetValue(buf.Id, out var bufBridge);
                bool hasValidAnimator = bufBridge != null && bufBridge.HasValidAnimator;
                if (bufBridge != null)
                    bufBridge.SyncBuffaloState(isMoving, buf.IsCarrying, isPlowing);

                float bob = (!hasValidAnimator && isMoving) ? Mathf.Abs(Mathf.Sin(Time.time * 6.5f + buf.Id)) * 0.06f : 0f;
                Vector3 targetPos = new Vector3(buf.X, y + bob, buf.Z);
                go.transform.position = dt > 0f
                    ? Vector3.Lerp(go.transform.position, targetPos, Mathf.Clamp01(dt * 12f))
                    : targetPos;
                go.transform.rotation = Quaternion.Slerp(
                    go.transform.rotation,
                    Quaternion.Euler(0f, buf.FacingY, 0f),
                    dt > 0f ? Mathf.Clamp01(dt * 10f) : 1f);

                Transform cargo = go.transform.Find("CarriedCargo");
                if (cargo != null)
                    cargo.gameObject.SetActive(buf.IsCarrying);
            }

            var toRemove = new List<int>();
            foreach (var kv in _buffaloVisuals)
                if (!alive.Contains(kv.Key)) toRemove.Add(kv.Key);
            for (int i = 0; i < toRemove.Count; i++)
            {
                if (_buffaloVisuals[toRemove[i]] != null) Destroy(_buffaloVisuals[toRemove[i]]);
                _buffaloVisuals.Remove(toRemove[i]);
                _buffaloBridges.Remove(toRemove[i]);
            }
        }

        private void SyncTradeBoat()
        {
            if (_tradeBoatVisual == null) return;
            bool docked = Sim.Trade.IsMerchantBoatDocked;
            _tradeBoatVisual.SetActive(docked);
            if (!docked) return;

            // Find constructed RiverTradeDock (or fallback nearest water near VillageMarket/center)
            BuildingInstance dock = null;
            for (int i = 0; i < Sim.Buildings.Count; i++)
            {
                var b = Sim.Buildings[i];
                if (b.IsConstructed && b.Definition.IsTradeDock)
                {
                    dock = b;
                    break;
                }
            }

            Vector3 mooringPos;
            float yaw = 0f;
            if (dock != null)
            {
                yaw = dock.RotationY + 90f;
                mooringPos = FindWaterNearPoint(dock.X, dock.Z, dock.RotationY, 6.0f);
            }
            else if (_riverLanternAnchors.Count > 0)
            {
                mooringPos = _riverLanternAnchors[_riverLanternAnchors.Count / 2];
            }
            else
            {
                float c = WorldGrid.WorldSize * 0.5f;
                mooringPos = new Vector3(c + 30f, WorldGrid.WaterLevel + 0.08f, c);
            }

            float bobY = WorldGrid.WaterLevel + 0.08f + Mathf.Sin(Time.time * 1.75f) * 0.06f;
            float roll = Mathf.Sin(Time.time * 1.35f) * 2.2f;
            float pitch = Mathf.Cos(Time.time * 1.1f) * 1.4f;
            _tradeBoatVisual.transform.position = new Vector3(mooringPos.x, bobY, mooringPos.z);
            _tradeBoatVisual.transform.rotation = Quaternion.Euler(pitch, yaw, roll);
        }

        private Vector3 FindWaterNearPoint(float wx, float wz, float preferredYawDeg, float dist)
        {
            float rad = preferredYawDeg * Mathf.Deg2Rad;
            float fx = Mathf.Sin(rad);
            float fz = Mathf.Cos(rad);

            // Check in front of dock first, then radial ring for guaranteed open water mooring
            float[] radii = { dist, dist + 2.5f, dist + 5.0f, dist - 1.5f };
            for (int r = 0; r < radii.Length; r++)
            {
                float cx = wx + fx * radii[r];
                float cz = wz + fz * radii[r];
                if (Sim.Grid.IsWaterAtWorld(cx, cz))
                    return new Vector3(cx, WorldGrid.WaterLevel + 0.08f, cz);
            }

            for (int step = 0; step < 16; step++)
            {
                float a = step * Mathf.PI * 2f / 16f;
                float cx = wx + Mathf.Cos(a) * (dist + 1.5f);
                float cz = wz + Mathf.Sin(a) * (dist + 1.5f);
                if (Sim.Grid.IsWaterAtWorld(cx, cz))
                    return new Vector3(cx, WorldGrid.WaterLevel + 0.08f, cz);
            }

            return new Vector3(wx + fx * dist, WorldGrid.WaterLevel + 0.08f, wz + fz * dist);
        }

        private void SyncRiverLanterns(float dt)
        {
            bool active = Sim.AreRiverLanternsActive;
            int count = Mathf.Min(_riverLanterns.Count, _riverLanternAnchors.Count);
            float t = Time.time;

            for (int i = 0; i < count; i++)
            {
                var lantern = _riverLanterns[i];
                if (lantern == null) continue;

                lantern.SetActive(active);
                if (!active) continue;

                _riverLanternDriftOffsets[i] += dt * 0.45f;
                if (_riverLanternDriftOffsets[i] > 10f)
                    _riverLanternDriftOffsets[i] -= 10f;

                Vector3 anchor = _riverLanternAnchors[i];
                float driftZ = _riverLanternDriftOffsets[i] - 5f;
                float swayX = Mathf.Sin(t * 0.65f + i * 1.13f) * 1.35f;
                float lx = anchor.x + swayX;
                float lz = anchor.z + driftZ;

                // Keep every glowing lantern gently over water
                if (!Sim.Grid.IsWaterAtWorld(lx, lz))
                {
                    lx = anchor.x + Mathf.Sin(t * 0.55f + i) * 0.6f;
                    lz = anchor.z + Mathf.Cos(t * 0.55f + i) * 0.6f;
                }

                float ly = WorldGrid.WaterLevel + 0.09f + Mathf.Sin(t * 2.1f + i * 0.85f) * 0.035f;
                lantern.transform.position = new Vector3(lx, ly, lz);
                lantern.transform.rotation = Quaternion.Euler(0f, t * 14f + i * 32f, 0f);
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
                    go = _activeFactory.CreateThreatVisual(t, _threatsRoot);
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
                _arrowPool.Add(_activeFactory.CreateArrowVisual(_arrowsRoot));

            for (int i = 0; i < _arrowPool.Count; i++)
            {
                bool active = i < Sim.ActiveArrows.Count;
                _arrowPool[i].SetActive(active);
                if (!active) continue;

                var a = Sim.ActiveArrows[i];
                float p = Mathf.Clamp01(a.Age / Mathf.Max(0.01f, a.Duration));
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
