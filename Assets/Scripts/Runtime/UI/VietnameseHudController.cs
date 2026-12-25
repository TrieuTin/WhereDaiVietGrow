using UnityEngine;
using UnityEngine.UI;
using WhereKingdomsGrow.Runtime.Contracts;
using WhereKingdomsGrow.Runtime.UI.Widgets;

namespace WhereKingdomsGrow.Runtime.UI
{
    /// <summary>
    /// Slim Vietnamese HUD coordinator orchestrating modular uGUI widgets under Assets/Scripts/Runtime/UI/Widgets/.
    /// Decoupled from GameBootstrap via IGameReadModel & IGameCommandBus.
    /// </summary>
    public class VietnameseHudController : MonoBehaviour
    {
        private IGameReadModel _read;
        private IGameCommandBus _cmd;

        private TopBarWidget _topBar;
        private ChecklistWidget _checklist;
        private BuildDockWidget _buildDock;
        private TooltipWidget _tooltip;
        private BuildingInspectorWidget _buildingInspector;
        private VillagerInspectorWidget _villagerInspector;
        private EventModalWidget _eventModal;
        private ToastAndBannerWidget _toastAndBanner;
        private WelcomeOverlayWidget _welcomeOverlay;

        // Phase 2 modular widgets
        private MiniMapWidget _miniMap;
        private VillagerDirectoryWidget _villagerDirectory;
        private TradeModalWidget _tradeModal;
        private EconomyStatsWidget _economyStats;
        private SaveLoadModalWidget _saveLoadModal;
        private SettingsModalWidget _settingsModal;

        private HudModalType _activeModal = HudModalType.None;
        private float _uiRefreshTimer;

        public bool IsWelcomeVisible => _welcomeOverlay != null && _welcomeOverlay.IsVisible;

        public void Initialize(IGameReadModel readModel, IGameCommandBus commandBus)
        {
            _read = readModel;
            _cmd = commandBus;
            _activeModal = HudModalType.None;

            _miniMap?.Dispose();
            _miniMap = null;

            Font font = UiStyleFactory.ResolveVietnameseFont();
            Transform canvasRoot = CreateHudCanvas();

            _topBar = new TopBarWidget(canvasRoot, font, _read, _cmd, () => SetWelcomeVisible(true), ToggleModal);
            _checklist = new ChecklistWidget(canvasRoot, font);
            _eventModal = new EventModalWidget(canvasRoot, font, _cmd);
            _miniMap = new MiniMapWidget(canvasRoot, font, _cmd);
            _buildingInspector = new BuildingInspectorWidget(canvasRoot, font, _read, _cmd);
            _villagerInspector = new VillagerInspectorWidget(canvasRoot, font, _cmd);
            _toastAndBanner = new ToastAndBannerWidget(canvasRoot, font);
            _tooltip = new TooltipWidget(canvasRoot, font);
            _buildDock = new BuildDockWidget(canvasRoot, font, _read, _cmd, _tooltip, CloseAllModals);

            // Mutually exclusive Phase 2 center modals
            _villagerDirectory = new VillagerDirectoryWidget(canvasRoot, font, _cmd, CloseAllModals);
            _tradeModal = new TradeModalWidget(canvasRoot, font, _cmd, CloseAllModals);
            _economyStats = new EconomyStatsWidget(canvasRoot, font, CloseAllModals);
            _settingsModal = new SettingsModalWidget(canvasRoot, font, _cmd, CloseAllModals);

            // Keep hover tooltip cleanly above center modals & PlacementBanner, below WelcomeOverlay
            _tooltip.BringToFront();

            // Welcome overlay + Save/Load modal layered cleanly above it so "Tiếp Tục / Chọn Bản Lưu" works from start screen
            _welcomeOverlay = new WelcomeOverlayWidget(canvasRoot, font, _read, _cmd, () => OpenModal(HudModalType.SaveLoad));
            _saveLoadModal = new SaveLoadModalWidget(
                canvasRoot,
                font,
                _cmd,
                () => IsWelcomeVisible,
                CloseAllModals,
                () => SetWelcomeVisible(false));

            _toastAndBanner.BringToastToFront();

            RefreshAllWidgets();
            _miniMap.ForceRefresh(_read);
        }

        public void SetWelcomeVisible(bool visible)
        {
            if (visible)
            {
                CloseAllModals();
                _tooltip?.HideAll();
            }

            _welcomeOverlay?.SetVisible(visible, _read);
            if (!visible)
            {
                RefreshAllWidgets();
                _miniMap?.ForceRefresh(_read);
            }
        }

        public void ShowToast(string message)
        {
            _toastAndBanner?.BringToastToFront();
            _toastAndBanner?.ShowToast(message);
        }

        private void ToggleModal(HudModalType modal)
        {
            if (modal == HudModalType.None)
            {
                CloseAllModals();
                return;
            }

            if (_activeModal == modal)
                CloseAllModals();
            else
                OpenModal(modal);
        }

        private void OpenModal(HudModalType modal)
        {
            CloseAllModals();
            _tooltip?.HideAll();
            _activeModal = modal;

            switch (modal)
            {
                case HudModalType.VillagerDirectory:
                    _villagerDirectory?.SetVisible(true, _read);
                    break;
                case HudModalType.Trade:
                    _tradeModal?.SetVisible(true, _read);
                    break;
                case HudModalType.EconomyStats:
                    _economyStats?.SetVisible(true, _read);
                    break;
                case HudModalType.SaveLoad:
                    _saveLoadModal?.SetVisible(true, _read);
                    break;
                case HudModalType.Settings:
                    _settingsModal?.SetVisible(true, _read);
                    break;
            }

            _toastAndBanner?.BringToastToFront();
            _topBar?.Refresh(_read, _activeModal);
        }

        private void CloseAllModals()
        {
            _activeModal = HudModalType.None;
            _villagerDirectory?.SetVisible(false, _read);
            _tradeModal?.SetVisible(false, _read);
            _economyStats?.SetVisible(false, _read);
            _saveLoadModal?.SetVisible(false, _read);
            _settingsModal?.SetVisible(false, _read);
            if (IsWelcomeVisible)
                _welcomeOverlay?.Refresh(_read);
            _topBar?.Refresh(_read, _activeModal);
        }

        private void Update()
        {
            if (_activeModal != HudModalType.None && Input.GetKeyDown(KeyCode.Escape))
                CloseAllModals();

            float dt = Time.unscaledDeltaTime;
            _toastAndBanner?.Tick(dt);

            if (_read == null || _read.Sim == null) return;

            _miniMap?.Tick(dt, _read);

            _uiRefreshTimer -= dt;
            if (_uiRefreshTimer <= 0f)
            {
                _uiRefreshTimer = 0.20f;
                RefreshAllWidgets();
            }
        }

        private void OnDestroy()
        {
            _miniMap?.Dispose();
            _miniMap = null;
        }

        private void RefreshAllWidgets()
        {
            if (_read == null || _read.Sim == null) return;

            _topBar?.Refresh(_read, _activeModal);
            _checklist?.Refresh(_read);
            _buildDock?.Refresh(_read);
            _buildingInspector?.Refresh(_read);
            _villagerInspector?.Refresh(_read);
            _eventModal?.Refresh(_read);
            _toastAndBanner?.Refresh(_read);
            _tooltip?.RefreshIfVisible(_read);

            switch (_activeModal)
            {
                case HudModalType.VillagerDirectory:
                    _villagerDirectory?.Refresh(_read);
                    break;
                case HudModalType.Trade:
                    _tradeModal?.Refresh(_read);
                    break;
                case HudModalType.EconomyStats:
                    _economyStats?.Refresh(_read);
                    break;
                case HudModalType.SaveLoad:
                    _saveLoadModal?.Refresh(_read);
                    break;
                case HudModalType.Settings:
                    _settingsModal?.Refresh(_read);
                    break;
            }
        }

        private Transform CreateHudCanvas()
        {
            Transform existing = transform.Find("WKG_HUD_Canvas");
            if (existing != null)
            {
                if (Application.isPlaying)
                    Destroy(existing.gameObject);
                else
                    DestroyImmediate(existing.gameObject);
            }

            var canvasGo = new GameObject("WKG_HUD_Canvas");
            canvasGo.transform.SetParent(transform, false);

            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();
            return canvasGo.transform;
        }
    }
}
