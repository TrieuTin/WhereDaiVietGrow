using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using WhereKingdomsGrow.Core.Localization;
using WhereKingdomsGrow.Core.Model;
using WhereKingdomsGrow.Runtime.Controllers;

namespace WhereKingdomsGrow.Runtime.UI
{
    /// <summary>
    /// Complete warm wood & dó-paper Vietnamese uGUI HUD built cleanly in code.
    /// Uses OS Vietnamese-capable dynamic font fallback so every Vietnamese diacritic renders sharply.
    /// </summary>
    public class VietnameseHudController : MonoBehaviour
    {
        private GameBootstrap _boot;
        private Font _font;
        private Canvas _canvas;

        // Palette: Lacquer Wood, Dó Parchment, Terracotta, Jade, Warm Gold
        private static readonly Color ColWoodDark = new Color(0.14f, 0.10f, 0.07f, 0.92f);
        private static readonly Color ColWoodPanel = new Color(0.20f, 0.14f, 0.10f, 0.94f);
        private static readonly Color ColButton = new Color(0.30f, 0.21f, 0.14f, 0.96f);
        private static readonly Color ColButtonActive = new Color(0.66f, 0.27f, 0.18f, 0.98f);
        private static readonly Color ColJade = new Color(0.20f, 0.48f, 0.28f, 0.98f);
        private static readonly Color ColAmberAlert = new Color(0.76f, 0.42f, 0.12f, 0.98f);
        private static readonly Color ColTextGold = new Color(0.98f, 0.86f, 0.56f);
        private static readonly Color ColTextIvory = new Color(0.96f, 0.93f, 0.86f);
        private static readonly Color ColTextMuted = new Color(0.78f, 0.72f, 0.62f);

        // Top bar widgets
        private Text _villageTitleText;
        private Text _tierHintText;
        private Text _resourceLineText;
        private Text _clockSeasonText;
        private Text _peacefulBtnText;
        private Text _muteBtnText;
        private Text _placementBannerText;
        private GameObject _placementBannerGo;

        // Bottom dock widgets
        private BuildingCategory _activeCategory = BuildingCategory.Housing;
        private readonly Dictionary<BuildingCategory, Image> _catTabBgs = new Dictionary<BuildingCategory, Image>();
        private RectTransform _buildButtonsRow;
        private Text _autoAssignBtnText;
        private Text _militiaBtnText;
        private Image _militiaBtnBg;

        // Right Inspector
        private GameObject _inspectorGo;
        private Text _inspectorTitle;
        private Text _inspectorBody;
        private GameObject _workerRowGo;
        private Text _workerCountText;
        private GameObject _upgradeBtnGo;
        private Text _upgradeBtnText;
        private GameObject _demolishBtnGo;
        private GameObject _followBtnGo;
        private Text _followBtnText;

        // Event Popup
        private GameObject _eventPopupGo;
        private Text _eventTitle;
        private Text _eventDesc;

        // Toast notification
        private GameObject _toastGo;
        private Text _toastText;
        private float _toastTimer;

        // Welcome / Seed / Load Overlay
        private GameObject _welcomeGo;
        private InputField _seedInput;
        private Toggle _peacefulToggle;
        private Button _continueSaveBtn;

        private float _uiRefreshTimer;
        private BuildingCategory _lastBuiltCat = (BuildingCategory)(-1);
        private VillageTier _lastBuiltTier = (VillageTier)(-1);

        public bool IsWelcomeVisible => _welcomeGo != null && _welcomeGo.activeSelf;

        public void Initialize(GameBootstrap boot)
        {
            _boot = boot;
            _font = ResolveVietnameseFont();
            BuildCanvasHierarchy();
        }

        private static Font ResolveVietnameseFont()
        {
            string[] candidates = { "Segoe UI", "Tahoma", "Arial", "Roboto" };
            try
            {
                var osFont = Font.CreateDynamicFontFromOSFont(candidates, 16);
                if (osFont != null) return osFont;
            }
            catch { }
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        public void SetWelcomeVisible(bool visible)
        {
            if (_welcomeGo != null)
            {
                _welcomeGo.SetActive(visible);
                if (visible && _continueSaveBtn != null)
                    _continueSaveBtn.interactable = _boot.HasSaveFile();
            }
        }

        public void ShowToast(string message)
        {
            if (_toastGo == null || _toastText == null) return;
            _toastText.text = message;
            _toastGo.SetActive(true);
            _toastTimer = 5.5f;
        }

        private void Update()
        {
            if (_boot == null || _boot.Sim == null) return;

            if (_toastTimer > 0f)
            {
                _toastTimer -= Time.unscaledDeltaTime;
                if (_toastTimer <= 0f && _toastGo != null)
                    _toastGo.SetActive(false);
            }

            _uiRefreshTimer -= Time.unscaledDeltaTime;
            if (_uiRefreshTimer <= 0f)
            {
                _uiRefreshTimer = 0.20f;
                RefreshHud();
            }
        }

        private void RefreshHud()
        {
            var sim = _boot.Sim;
            _villageTitleText.text = $"{sim.VillageName}  •  {ViLocalization.GetTierName(sim.CurrentTier)}  •  Dân: {sim.Villagers.Count}/{sim.GetTotalHousingCapacity()} (Tự do: {sim.GetFreeLaborerCount()})  •  Hạnh phúc: {Mathf.RoundToInt(sim.GetAverageHappiness())}%";
            _tierHintText.text = sim.Progression.GetNextTierRequirementText(sim);

            var inv = sim.Inventory;
            _resourceLineText.text =
                $"Gỗ: {inv.Get(ResourceType.Log)}  |  Ván: {inv.Get(ResourceType.Plank)}  |  Tre: {inv.Get(ResourceType.Bamboo)}  |  Đá: {inv.Get(ResourceType.Stone)}  |  Sắt: {inv.Get(ResourceType.Iron)}  |  Củi: {inv.Get(ResourceType.Firewood)}  ||  " +
                $"Tươi: {inv.Get(ResourceType.RawFood)}  |  Lúa: {inv.Get(ResourceType.Paddy)}  |  Gạo: {inv.Get(ResourceType.Rice)}  |  Cơm: {inv.Get(ResourceType.Meal)}  |  Trà: {inv.Get(ResourceType.TeaAle)}  |  Áo: {inv.Get(ResourceType.Coat)}  |  Cụ: {inv.Get(ResourceType.Tools)}  ({inv.TotalItems}/{inv.StorageCapacity})";

            string speedLabel = sim.Time.SpeedMultiplier <= 0f ? "TẠM DỪNG" : $"{sim.Time.SpeedMultiplier:0}x";
            _clockSeasonText.text = $"Năm {sim.Time.Year} • {ViLocalization.GetSeasonName(sim.Time.CurrentSeason)} (N{sim.Time.DayOfSeason}) • {sim.Time.FormatClock()} • {ViLocalization.GetWeatherName(sim.Time.CurrentWeather)} {Mathf.RoundToInt(sim.Time.AmbientTemperatureC)}°C [{speedLabel}]";

            _peacefulBtnText.text = sim.Defense.PeacefulMode ? "Hòa Bình: BẬT" : "Phòng Thủ: NHẸ";
            _muteBtnText.text = _boot.Audio.Muted ? "Âm: TẮT" : "Âm: BẬT";
            _autoAssignBtnText.text = sim.Economy.AutoAssignWorkers ? "Tự Phân Bổ: BẬT" : "Tự Phân Bổ: TẮT";

            bool threatAlert = sim.Threats.Count > 0 || sim.Defense.WarningSecondsRemaining > 0f;
            _militiaBtnText.text = sim.Defense.MilitiaRallied
                ? "Thu Quân Dân Binh"
                : (threatAlert ? $"Triệu Tập Dân Binh! ({sim.Threats.Count})" : "Dân Binh Làng");
            _militiaBtnBg.color = sim.Defense.MilitiaRallied
                ? ColButtonActive
                : (threatAlert ? ColAmberAlert : ColButton);

            // Placement guidance banner
            bool hasPlaceHint = !string.IsNullOrEmpty(_boot.Placement.PlacementStatusText);
            _placementBannerGo.SetActive(hasPlaceHint);
            if (hasPlaceHint) _placementBannerText.text = _boot.Placement.PlacementStatusText;

            // Rebuild build dock whenever category or unlocked tier changes
            if (_lastBuiltCat != _activeCategory || _lastBuiltTier != sim.CurrentTier)
                RebuildBuildButtons();

            RefreshInspector();
            RefreshEventPopup();
        }

        private void RefreshInspector()
        {
            var sim = _boot.Sim;
            if (_boot.SelectedBuildingId != -1)
            {
                var b = sim.GetBuildingById(_boot.SelectedBuildingId);
                if (b == null) { _inspectorGo.SetActive(false); return; }

                _inspectorGo.SetActive(true);
                _inspectorTitle.text = ViLocalization.GetBuildingName(b.Type);

                var sb = new StringBuilder();
                sb.AppendLine(ViLocalization.GetBuildingDesc(b.Type));
                sb.AppendLine();

                if (!b.IsConstructed || b.IsUpgrading)
                {
                    sb.AppendLine(b.IsUpgrading
                        ? $"Đang nâng cấp: {Mathf.RoundToInt(b.ConstructionRatio * 100)}%"
                        : $"Đang xây dựng: {Mathf.RoundToInt(b.ConstructionRatio * 100)}%");
                    for (int i = 0; i < b.Materials.Count; i++)
                    {
                        var m = b.Materials[i];
                        sb.AppendLine($"  • {ViLocalization.GetResourceName(m.Type)}: {m.Delivered}/{m.Required}");
                    }
                }
                else
                {
                    sb.AppendLine($"Độ bền: {Mathf.RoundToInt(b.Integrity)}%");
                    if (b.Definition.HousingCapacity > 0)
                    {
                        sb.AppendLine($"Cư dân đang ở: {b.ResidentIds.Count}/{b.Definition.HousingCapacity}");
                        sb.AppendLine($"Củi sưởi dự trữ: {Mathf.RoundToInt(b.FirewoodFuel)}");
                    }
                    if (b.Definition.IsFarm)
                    {
                        sb.AppendLine($"Độ phì nhiêu đất: {Mathf.RoundToInt(b.LocalSoilFertility * 100)}%");
                        sb.AppendLine(b.IsCropPlanted
                            ? $"Lúa sinh trưởng: {Mathf.RoundToInt(b.CropGrowth * 100)}%"
                            : "Đất đang nghỉ chờ mùa gieo cấy (Xuân/Hạ)");
                    }
                    if (b.Definition.StorageBonus > 0)
                        sb.AppendLine($"Sức chứa kho cộng thêm: +{b.Definition.StorageBonus}");
                }

                _inspectorBody.text = sb.ToString();

                bool hasWorkers = b.IsConstructed && b.Definition.MaxWorkers > 0;
                _workerRowGo.SetActive(hasWorkers);
                if (hasWorkers)
                    _workerCountText.text = $"Nhân công: {b.AssignedWorkerIds.Count}/{b.DesiredWorkers} (Tối đa {b.Definition.MaxWorkers})";

                bool canShowUpgrade = b.IsConstructed && !b.IsUpgrading && b.Definition.UpgradesTo.HasValue;
                _upgradeBtnGo.SetActive(canShowUpgrade);
                if (canShowUpgrade)
                    _upgradeBtnText.text = $"Nâng Cấp -> {ViLocalization.GetBuildingName(b.Definition.UpgradesTo.Value)} (8 Ván, 6 Đá)";

                _demolishBtnGo.SetActive(true);
                _followBtnGo.SetActive(false);
                return;
            }

            if (_boot.SelectedVillagerId != -1)
            {
                var v = sim.GetVillagerById(_boot.SelectedVillagerId);
                if (v == null) { _inspectorGo.SetActive(false); return; }

                _inspectorGo.SetActive(true);
                _inspectorTitle.text = $"{v.Name} ({v.Age} tuổi)";

                var sb = new StringBuilder();
                sb.AppendLine($"Nghề nghiệp: {ViLocalization.GetJobName(v.Job)}");
                sb.AppendLine($"Trạng thái: {ViLocalization.GetStateName(v.State)}");
                sb.AppendLine($"Chỗ ở: {(v.HomeBuildingId != -1 ? "Đã có nhà ấm áp" : "Tạm trú bên Bếp Lửa")}");
                sb.AppendLine($"Trang bị: {(v.HasTools ? "Có Nông cụ" : "Tay không")} • {(v.HasWarmCoat ? "Có Áo ấm" : "Áo vải thường")}");
                sb.AppendLine();
                sb.AppendLine($"• No bụng:    {MakeBar(v.Hunger)} {Mathf.RoundToInt(v.Hunger)}%");
                sb.AppendLine($"• Ấm áp:      {MakeBar(v.Warmth)} {Mathf.RoundToInt(v.Warmth)}%");
                sb.AppendLine($"• Nghỉ ngơi:  {MakeBar(v.Rest)} {Mathf.RoundToInt(v.Rest)}%");
                sb.AppendLine($"• Hạnh phúc:  {MakeBar(v.Happiness)} {Mathf.RoundToInt(v.Happiness)}%");
                sb.AppendLine();
                sb.AppendLine("Nhật ký sinh hoạt:");
                int start = Mathf.Max(0, v.LifeLog.Count - 5);
                for (int i = v.LifeLog.Count - 1; i >= start; i--)
                    sb.AppendLine($"  - {v.LifeLog[i]}");

                _inspectorBody.text = sb.ToString();
                _workerRowGo.SetActive(false);
                _upgradeBtnGo.SetActive(false);
                _demolishBtnGo.SetActive(false);
                _followBtnGo.SetActive(true);
                _followBtnText.text = _boot.RtsCamera.IsFollowing ? "Dừng Đi Theo" : "Đi Theo Ngắm (Follow)";
                return;
            }

            _inspectorGo.SetActive(false);
        }

        private void RefreshEventPopup()
        {
            var ev = _boot.Sim.ActiveEvent;
            bool show = ev != null && !ev.IsResolved;
            _eventPopupGo.SetActive(show);
            if (show)
            {
                _eventTitle.text = ev.Title;
                _eventDesc.text = $"{ev.Description}\n(Còn {Mathf.CeilToInt(ev.RemainingSeconds)} giây)";
            }
        }

        private static string MakeBar(float pct)
        {
            int filled = Mathf.Clamp(Mathf.RoundToInt(pct / 12.5f), 0, 8);
            return new string('■', filled) + new string('□', 8 - filled);
        }

        // ==================== UGUI BUILDERS ====================

        private void BuildCanvasHierarchy()
        {
            var canvasGo = new GameObject("WKG_HUD_Canvas");
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 10;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            BuildTopBar(canvasGo.transform);
            BuildBottomDock(canvasGo.transform);
            BuildRightInspector(canvasGo.transform);
            BuildEventPopup(canvasGo.transform);
            BuildToastAndHints(canvasGo.transform);
            BuildWelcomeOverlay(canvasGo.transform);
        }

        private void BuildTopBar(Transform parent)
        {
            var top = CreatePanel("TopBar", parent, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, 0), new Vector2(0, 96), ColWoodDark);

            // Row 1: Village name + Tier + Time/Speed + System Buttons
            _villageTitleText = CreateText("VillageTitle", top, new Vector2(0, 1), new Vector2(0.54f, 1), new Vector2(0, 1), new Vector2(18, -6), new Vector2(0, 30), "", 19, FontStyle.Bold, ColTextGold, TextAnchor.MiddleLeft);
            _tierHintText = CreateText("TierHint", top, new Vector2(0, 1), new Vector2(0.54f, 1), new Vector2(0, 1), new Vector2(18, -32), new Vector2(0, 22), "", 13, FontStyle.Italic, ColTextMuted, TextAnchor.MiddleLeft);

            _clockSeasonText = CreateText("ClockText", top, new Vector2(0.52f, 1), new Vector2(0.84f, 1), new Vector2(0.5f, 1), new Vector2(0, -6), new Vector2(0, 28), "", 15, FontStyle.Bold, ColTextIvory, TextAnchor.MiddleRight);

            // Speed & Utility buttons on top right
            var btnRow = CreateHorizontalRow("TopControls", top, new Vector2(0.52f, 1), new Vector2(0.99f, 1), new Vector2(1, 1), new Vector2(-12, -34), new Vector2(0, 28), 6);
            CreateButton(btnRow, "||", 34, 26, ColButton, () => _boot.Sim.Time.SpeedMultiplier = 0f);
            CreateButton(btnRow, "1x", 34, 26, ColButton, () => _boot.Sim.Time.SpeedMultiplier = 1f);
            CreateButton(btnRow, "2x", 34, 26, ColButton, () => _boot.Sim.Time.SpeedMultiplier = 2f);
            CreateButton(btnRow, "4x", 34, 26, ColButton, () => _boot.Sim.Time.SpeedMultiplier = 4f);
            var peaceBtn = CreateButton(btnRow, "Hòa Bình", 122, 26, ColJade, () => _boot.Sim.Defense.SetPeacefulMode(_boot.Sim, !_boot.Sim.Defense.PeacefulMode));
            _peacefulBtnText = peaceBtn.GetComponentInChildren<Text>();
            var muteBtn = CreateButton(btnRow, "Âm: BẬT", 78, 26, ColButton, () => _boot.Audio.SetMuted(!_boot.Audio.Muted));
            _muteBtnText = muteBtn.GetComponentInChildren<Text>();
            CreateButton(btnRow, "Lưu", 56, 26, ColButton, () => _boot.SaveVillage());
            CreateButton(btnRow, "Tải", 56, 26, ColButton, () => _boot.LoadVillage());
            CreateButton(btnRow, "Menu", 64, 26, ColButton, () => { _boot.Sim.Time.SpeedMultiplier = 0f; SetWelcomeVisible(true); });

            // Row 2: Full Vietnamese Resource Ledger
            _resourceLineText = CreateText("Resources", top, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 6), new Vector2(-32, 28), "", 15, FontStyle.Normal, ColTextIvory, TextAnchor.MiddleLeft);
        }

        private void BuildBottomDock(Transform parent)
        {
            var dock = CreatePanel("BottomDock", parent, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 12), new Vector2(1460, 134), ColWoodDark);

            // Category Tabs + Quick Action Tools Row
            var tabRow = CreateHorizontalRow("CategoryRow", dock, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -8), new Vector2(-24, 34), 8);

            BuildingCategory[] cats = { BuildingCategory.Housing, BuildingCategory.Food, BuildingCategory.Resource, BuildingCategory.Defense };
            for (int i = 0; i < cats.Length; i++)
            {
                BuildingCategory c = cats[i];
                var btn = CreateButton(tabRow, ViLocalization.GetCategoryName(c), 132, 32, ColButton, () =>
                {
                    _activeCategory = c;
                    RebuildBuildButtons();
                });
                _catTabBgs[c] = btn.GetComponent<Image>();
            }

            CreateButton(tabRow, "Lát Đường Gạch (1 Đá)", 186, 32, ColButton, () => _boot.Placement.BeginRoadBrush());

            var autoBtn = CreateButton(tabRow, "Tự Phân Bổ: BẬT", 162, 32, ColJade, () =>
            {
                _boot.Sim.Economy.AutoAssignWorkers = !_boot.Sim.Economy.AutoAssignWorkers;
                _boot.Sim.NotifyToast(_boot.Sim.Economy.AutoAssignWorkers ? "Đã bật Tự động phân bổ nhân công." : "Đã tắt Tự động phân bổ — bạn tự điều phối (+/-).");
            });
            _autoAssignBtnText = autoBtn.GetComponentInChildren<Text>();

            var milBtn = CreateButton(tabRow, "Dân Binh Làng", 182, 32, ColButton, () =>
            {
                if (_boot.Sim.Defense.PeacefulMode)
                {
                    _boot.Sim.NotifyToast("Làng đang ở Chế độ Hòa bình — không cần triệu tập Dân binh.");
                    return;
                }
                _boot.Sim.Defense.ToggleMilitiaRally(_boot.Sim, !_boot.Sim.Defense.MilitiaRallied);
            });
            _militiaBtnText = milBtn.GetComponentInChildren<Text>();
            _militiaBtnBg = milBtn.GetComponent<Image>();

            CreateButton(tabRow, "Hủy Công Cụ (ESC)", 152, 32, ColButton, () => _boot.Placement.CancelTool());

            // Building Cards Row
            _buildButtonsRow = CreateHorizontalRow("BuildRow", dock, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 10), new Vector2(-24, 78), 8);
            RebuildBuildButtons();
        }

        private void RebuildBuildButtons()
        {
            if (_buildButtonsRow == null || _boot == null || _boot.Sim == null) return;
            _lastBuiltCat = _activeCategory;
            _lastBuiltTier = _boot.Sim.CurrentTier;

            foreach (var kv in _catTabBgs)
                kv.Value.color = kv.Key == _activeCategory ? ColButtonActive : ColButton;

            for (int i = _buildButtonsRow.childCount - 1; i >= 0; i--)
                Destroy(_buildButtonsRow.GetChild(i).gameObject);

            var defs = BuildingCatalog.GetBuildableByCategory(_activeCategory);
            for (int i = 0; i < defs.Count; i++)
            {
                var d = defs[i];
                bool unlocked = (int)_boot.Sim.CurrentTier >= (int)d.RequiredTier;
                string costStr = FormatCostShort(d.BuildCosts);
                string label = unlocked
                    ? $"<b>{ViLocalization.GetBuildingName(d.Type)}</b>\n<size=12>{costStr}</size>"
                    : $"<b>{ViLocalization.GetBuildingName(d.Type)}</b>\n<size=11>[Mở ở {ViLocalization.GetTierName(d.RequiredTier)}]</size>";

                BuildingType bt = d.Type;
                var btn = CreateButton(_buildButtonsRow, label, 186, 74, unlocked ? ColWoodPanel : new Color(0.15f, 0.12f, 0.10f, 0.72f), () =>
                {
                    if ((int)_boot.Sim.CurrentTier < (int)d.RequiredTier)
                    {
                        _boot.Sim.NotifyToast($"Cần đạt cấp {ViLocalization.GetTierName(d.RequiredTier)} để xây {ViLocalization.GetBuildingName(bt)}!");
                        return;
                    }
                    _boot.Placement.BeginPlaceBuilding(bt);
                });
                btn.GetComponentInChildren<Text>().fontSize = 13;
                btn.GetComponentInChildren<Text>().color = unlocked ? ColTextIvory : ColTextMuted;
            }
        }

        private static string FormatCostShort(ResourceAmount[] costs)
        {
            if (costs == null || costs.Length == 0) return "Miễn phí";
            var sb = new StringBuilder();
            for (int i = 0; i < costs.Length; i++)
            {
                if (i > 0) sb.Append(" • ");
                sb.Append(costs[i].Amount).Append(" ").Append(ViLocalization.GetResourceName(costs[i].Type));
            }
            return sb.ToString();
        }

        private void BuildRightInspector(Transform parent)
        {
            var panel = CreatePanel("RightInspector", parent, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-16, 20), new Vector2(360, 470), ColWoodPanel);
            _inspectorGo = panel.gameObject;

            _inspectorTitle = CreateText("InsTitle", panel, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -10), new Vector2(-28, 32), "", 18, FontStyle.Bold, ColTextGold, TextAnchor.MiddleLeft);
            _inspectorBody = CreateText("InsBody", panel, new Vector2(0, 0), new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(0, 10), new Vector2(-28, -170), "", 14, FontStyle.Normal, ColTextIvory, TextAnchor.UpperLeft);

            // Worker +/- row
            var wRow = CreateHorizontalRow("WorkerRow", panel, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 104), new Vector2(-24, 36), 8);
            _workerRowGo = wRow.gameObject;
            CreateButton(wRow, "-", 38, 32, ColButton, () =>
            {
                var b = _boot.Sim.GetBuildingById(_boot.SelectedBuildingId);
                _boot.Sim.Economy.AdjustDesiredWorkers(_boot.Sim, b, -1);
            });
            _workerCountText = CreateText("WorkerLbl", wRow, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(210, 32), "", 14, FontStyle.Bold, ColTextIvory, TextAnchor.MiddleCenter);
            var wLe = _workerCountText.gameObject.AddComponent<LayoutElement>();
            wLe.preferredWidth = 218;
            CreateButton(wRow, "+", 38, 32, ColJade, () =>
            {
                var b = _boot.Sim.GetBuildingById(_boot.SelectedBuildingId);
                _boot.Sim.Economy.AdjustDesiredWorkers(_boot.Sim, b, +1);
            });

            // Upgrade Button (ThatchHut -> TileHouse)
            var upBtn = CreateButton(panel, "Nâng Cấp Nhà Ngói", 328, 36, ColJade, () =>
            {
                var b = _boot.Sim.GetBuildingById(_boot.SelectedBuildingId);
                if (b != null && !_boot.Sim.Economy.StartUpgradeBuilding(_boot.Sim, b, out string msg))
                    _boot.Sim.NotifyToast(msg);
            });
            AnchorBottomCenter(upBtn.GetComponent<RectTransform>(), 58);
            _upgradeBtnGo = upBtn.gameObject;
            _upgradeBtnText = upBtn.GetComponentInChildren<Text>();

            // Demolish Button
            var demBtn = CreateButton(panel, "Tháo Dỡ Công Trình (Hoàn 40%)", 328, 34, ColButtonActive, () =>
            {
                if (_boot.Sim.Economy.DemolishBuilding(_boot.Sim, _boot.SelectedBuildingId))
                    _boot.ClearSelection();
            });
            AnchorBottomCenter(demBtn.GetComponent<RectTransform>(), 14);
            _demolishBtnGo = demBtn.gameObject;

            // Follow Villager Camera Button
            var folBtn = CreateButton(panel, "Đi Theo Ngắm (Follow)", 328, 38, ColJade, () =>
            {
                if (_boot.RtsCamera.IsFollowing) _boot.RtsCamera.StopFollowing();
                else _boot.FollowSelectedVillager();
            });
            AnchorBottomCenter(folBtn.GetComponent<RectTransform>(), 18);
            _followBtnGo = folBtn.gameObject;
            _followBtnText = folBtn.GetComponentInChildren<Text>();

            _inspectorGo.SetActive(false);
        }

        private void BuildEventPopup(Transform parent)
        {
            var panel = CreatePanel("EventPopup", parent, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(18, 40), new Vector2(390, 210), ColWoodPanel);
            _eventPopupGo = panel.gameObject;
            _eventTitle = CreateText("EvTitle", panel, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -12), new Vector2(-28, 30), "", 18, FontStyle.Bold, ColTextGold, TextAnchor.MiddleLeft);
            _eventDesc = CreateText("EvDesc", panel, new Vector2(0, 0), new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(0, 4), new Vector2(-28, -110), "", 14, FontStyle.Normal, ColTextIvory, TextAnchor.UpperLeft);

            var row = CreateHorizontalRow("EvBtns", panel, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 14), new Vector2(-28, 38), 12);
            CreateButton(row, "Đồng Ý", 164, 36, ColJade, () => _boot.Sim.Progression.ResolveActiveEvent(_boot.Sim, true));
            CreateButton(row, "Hẹn Dịp Sau", 164, 36, ColButton, () => _boot.Sim.Progression.ResolveActiveEvent(_boot.Sim, false));
            _eventPopupGo.SetActive(false);
        }

        private void BuildToastAndHints(Transform parent)
        {
            // Toast notification below TopBar
            var toastPanel = CreatePanel("ToastBanner", parent, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -108), new Vector2(780, 42), new Color(0.18f, 0.13f, 0.08f, 0.92f));
            _toastGo = toastPanel.gameObject;
            _toastText = CreateText("ToastTxt", toastPanel, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-24, -6), "", 15, FontStyle.Bold, ColTextGold, TextAnchor.MiddleCenter);
            _toastGo.SetActive(false);

            // Placement status pill above BottomDock
            var placePanel = CreatePanel("PlacementBanner", parent, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 156), new Vector2(680, 34), ColWoodDark);
            _placementBannerGo = placePanel.gameObject;
            _placementBannerText = CreateText("PlaceTxt", placePanel, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-20, -4), "", 14, FontStyle.Bold, ColTextIvory, TextAnchor.MiddleCenter);
            _placementBannerGo.SetActive(false);

            // Subtle bottom-left camera shortcut legend
            CreateText("ControlsHint", parent, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(14, 152), new Vector2(460, 24),
                "WASD: Di chuyển | Cuộn: Zoom gần dân | Chuột phải: Xoay | Space: Dừng | Click dân/nhà để xem",
                12, FontStyle.Italic, new Color(0.95f, 0.92f, 0.84f, 0.82f), TextAnchor.MiddleLeft);
        }

        private void BuildWelcomeOverlay(Transform parent)
        {
            var bg = CreatePanel("WelcomeOverlay", parent, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.05f, 0.04f, 0.03f, 0.62f));
            _welcomeGo = bg.gameObject;

            var card = CreatePanel("WelcomeCard", bg, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(620, 440), ColWoodPanel);

            CreateText("Title", card, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -24), new Vector2(-40, 46),
                "WHERE KINGDOMS GROW — LÀNG CỔ VIỆT NAM", 24, FontStyle.Bold, ColTextGold, TextAnchor.MiddleCenter);

            CreateText("Sub", card, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -76), new Vector2(-56, 74),
                "Xây dựng ngôi làng cổ bình yên từ đống lửa khai hoang đầu tiên.\nDân làng tự tạo lối mòn trên cỏ, trồng lúa nước theo 4 mùa, quây quần bên sân đình & quán trà mỗi tối.",
                15, FontStyle.Normal, ColTextIvory, TextAnchor.MiddleCenter);

            // Seed input row
            CreateText("SeedLbl", card, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(54, -172), new Vector2(180, 32),
                "Mã Thung Lũng (Seed):", 15, FontStyle.Bold, ColTextGold, TextAnchor.MiddleLeft);

            var seedBg = CreatePanel("SeedInputBg", card, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(240, -170), new Vector2(180, 36), ColWoodDark);
            _seedInput = seedBg.gameObject.AddComponent<InputField>();
            var seedTxt = CreateText("SeedText", seedBg, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-16, -6), _boot.DefaultSeed.ToString(), 16, FontStyle.Bold, ColTextIvory, TextAnchor.MiddleCenter);
            _seedInput.textComponent = seedTxt;
            _seedInput.text = _boot.DefaultSeed.ToString();

            var randBtn = CreateButton(card, "Ngẫu Nhiên", 120, 36, ColButton, () =>
            {
                _seedInput.text = Random.Range(1000, 99999).ToString();
            });
            var randRt = randBtn.GetComponent<RectTransform>();
            randRt.anchorMin = randRt.anchorMax = randRt.pivot = new Vector2(0, 1);
            randRt.anchoredPosition = new Vector2(436, -170);

            // Peaceful Toggle
            var togGo = new GameObject("PeacefulToggle");
            togGo.transform.SetParent(card, false);
            var togRt = togGo.AddComponent<RectTransform>();
            togRt.anchorMin = togRt.anchorMax = togRt.pivot = new Vector2(0.5f, 1);
            togRt.anchoredPosition = new Vector2(0, -228);
            togRt.sizeDelta = new Vector2(490, 34);
            _peacefulToggle = togGo.AddComponent<Toggle>();
            _peacefulToggle.isOn = _boot.DefaultPeacefulMode;

            var box = CreatePanel("Box", togRt, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(8, 0), new Vector2(24, 24), ColWoodDark);
            var check = CreatePanel("Check", box, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-8, -8), ColJade);
            _peacefulToggle.targetGraphic = box.GetComponent<Image>();
            _peacefulToggle.graphic = check.GetComponent<Image>();
            CreateText("TogLbl", togRt, new Vector2(0, 0), new Vector2(1, 1), new Vector2(0, 0.5f), new Vector2(44, 0), new Vector2(-48, 0),
                "Chế độ Hòa Bình 100% (tắt sói rừng & cướp nhỏ; có thể đổi bất cứ lúc nào)", 14, FontStyle.Normal, ColTextIvory, TextAnchor.MiddleLeft);

            // Main Action Buttons
            var startBtn = CreateButton(card, "Bắt Đầu Lập Làng Mới", 490, 48, ColJade, () =>
            {
                int seed = int.TryParse(_seedInput.text, out int parsed) ? parsed : Random.Range(1000, 99999);
                _boot.StartNewVillage(seed, _peacefulToggle.isOn, showWelcomeModal: false);
            });
            AnchorBottomCenter(startBtn.GetComponent<RectTransform>(), 86);

            _continueSaveBtn = CreateButton(card, "Tiếp Tục Ngôi Làng Đã Lưu", 490, 42, ColButton, () =>
            {
                _boot.LoadVillage();
            });
            AnchorBottomCenter(_continueSaveBtn.GetComponent<RectTransform>(), 30);
            _continueSaveBtn.interactable = _boot.HasSaveFile();
        }

        private RectTransform CreatePanel(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.AddComponent<Image>();
            img.color = color;
            return rt;
        }

        private RectTransform CreateHorizontalRow(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size, float spacing)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var layout = go.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = spacing;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            return rt;
        }

        private Text CreateText(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size, string content, int fontSize, FontStyle style, Color color, TextAnchor align)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var txt = go.AddComponent<Text>();
            txt.font = _font;
            txt.text = content;
            txt.fontSize = fontSize;
            txt.fontStyle = style;
            txt.color = color;
            txt.alignment = align;
            txt.supportRichText = true;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            return txt;
        }

        private Button CreateButton(Transform parent, string label, float width, float height, Color bgColor, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject("Btn_" + label);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.sizeDelta = new Vector2(width, height);
            var le = go.AddComponent<LayoutElement>();
            le.preferredWidth = width;
            le.preferredHeight = height;

            var img = go.AddComponent<Image>();
            img.color = bgColor;

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);

            var colors = btn.colors;
            colors.highlightedColor = new Color(1.15f, 1.12f, 1.05f, 1f);
            colors.pressedColor = new Color(0.85f, 0.80f, 0.72f, 1f);
            btn.colors = colors;

            CreateText("Label", rt, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-10, -4), label, 14, FontStyle.Bold, ColTextIvory, TextAnchor.MiddleCenter);
            return btn;
        }

        private static void AnchorBottomCenter(RectTransform rt, float yOffset)
        {
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, yOffset);
        }
    }
}
