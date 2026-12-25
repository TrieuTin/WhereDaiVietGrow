using System;
using UnityEngine;
using UnityEngine.UI;
using WhereKingdomsGrow.Core.Localization;
using WhereKingdomsGrow.Core.Model;
using WhereKingdomsGrow.Runtime.Contracts;
using WhereKingdomsGrow.Runtime.Profiles;

namespace WhereKingdomsGrow.Runtime.UI.Widgets
{
    public enum HudModalType
    {
        None = 0,
        VillagerDirectory = 1,
        Trade = 2,
        EconomyStats = 3,
        SaveLoad = 4,
        Settings = 5
    }

    /// <summary>
    /// Top HUD bar: village title, tier progression hint, population, happiness,
    /// full 13-resource ledger, calendar/weather/mud clock, speed controls,
    /// Phase 2 modal toggles (Sổ Dân, Chợ Phiên, Kinh Tế, Lưu/Tải, Cài Đặt),
    /// RenderMode, Peaceful, Audio, and Menu.
    /// </summary>
    public sealed class TopBarWidget
    {
        private readonly IGameCommandBus _cmd;
        private readonly Text _villageTitleText;
        private readonly Text _tierHintText;
        private readonly Text _resourceLineText;
        private readonly Text _clockSeasonText;
        private readonly Text _peacefulBtnText;
        private readonly Image _peacefulBtnBg;
        private readonly Text _renderModeBtnText;
        private readonly Text _muteBtnText;
        private readonly Image[] _speedBtnBgs;
        private readonly float[] _speedValues = { 0f, 1f, 2f, 4f };

        private readonly Image _directoryBtnBg;
        private readonly Image _tradeBtnBg;
        private readonly Text _tradeBtnText;
        private readonly Image _economyBtnBg;
        private readonly Image _saveLoadBtnBg;
        private readonly Image _settingsBtnBg;

        public TopBarWidget(
            Transform canvasRoot,
            Font font,
            IGameReadModel read,
            IGameCommandBus cmd,
            Action onOpenMenu,
            Action<HudModalType> onToggleModal = null)
        {
            _cmd = cmd;

            var top = UiStyleFactory.CreatePanel(
                "TopBar",
                canvasRoot,
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 1f),
                Vector2.zero,
                new Vector2(0f, 100f),
                UiStyleFactory.ColWoodDark);

            // Subtle lacquer-gold bottom edge accent
            UiStyleFactory.CreatePanel(
                "TopBarBorder",
                top,
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0.5f, 0f),
                Vector2.zero,
                new Vector2(0f, 2f),
                UiStyleFactory.ColBorderGold,
                withBorder: false,
                raycastTarget: false);

            // Row 1 Left: Village name, tier, population, happiness (56% width so long titles never wrap at 16:10)
            _villageTitleText = UiStyleFactory.CreateText(
                "VillageTitle", top, font,
                new Vector2(0f, 1f), new Vector2(0.56f, 1f), new Vector2(0f, 1f),
                new Vector2(18f, -5f), new Vector2(-18f, 28f),
                "", 17, FontStyle.Bold, UiStyleFactory.ColTextGold, TextAnchor.MiddleLeft);
            _villageTitleText.verticalOverflow = VerticalWrapMode.Truncate;

            // Row 2 Left: Next-tier hint (42% width leaves 58% = ~1042px at 16:10 for TopControls)
            _tierHintText = UiStyleFactory.CreateText(
                "TierHint", top, font,
                new Vector2(0f, 1f), new Vector2(0.42f, 1f), new Vector2(0f, 1f),
                new Vector2(18f, -35f), new Vector2(-18f, 24f),
                "", 12, FontStyle.Italic, UiStyleFactory.ColTextMuted, TextAnchor.MiddleLeft);
            _tierHintText.verticalOverflow = VerticalWrapMode.Truncate;

            // Row 1 Right: Year, season, day, clock, weather, mud & temperature (44% width)
            _clockSeasonText = UiStyleFactory.CreateText(
                "ClockText", top, font,
                new Vector2(0.56f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-16f, -5f), new Vector2(-16f, 28f),
                "", 14, FontStyle.Bold, UiStyleFactory.ColTextIvory, TextAnchor.MiddleRight);
            _clockSeasonText.verticalOverflow = VerticalWrapMode.Truncate;

            // Row 2 Right: Speed + Phase 2 Modal Triggers + Utility Buttons (total 872px, cleanly fits 16:9, 16:10 & 4:3)
            var btnRow = UiStyleFactory.CreateHorizontalRow(
                "TopControls", top,
                new Vector2(0.42f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-14f, -35f), new Vector2(-14f, 28f),
                4f, TextAnchor.MiddleRight);

            string[] speedLabels = { "||", "1x", "2x", "4x" };
            _speedBtnBgs = new Image[speedLabels.Length];
            for (int i = 0; i < speedLabels.Length; i++)
            {
                float spd = _speedValues[i];
                var btn = UiStyleFactory.CreateButton(btnRow, font, speedLabels[i], 30f, 26f, UiStyleFactory.ColButton, () => _cmd?.SetTimeSpeed(spd), 12);
                _speedBtnBgs[i] = btn.GetComponent<Image>();
            }

            // Phase 2 Modal buttons
            var dirBtn = UiStyleFactory.CreateButton(btnRow, font, "Sổ Dân", 62f, 26f, UiStyleFactory.ColButton, () => onToggleModal?.Invoke(HudModalType.VillagerDirectory), 12);
            _directoryBtnBg = dirBtn.GetComponent<Image>();

            var tradeBtn = UiStyleFactory.CreateButton(btnRow, font, "Chợ Phiên", 96f, 26f, UiStyleFactory.ColButton, () => onToggleModal?.Invoke(HudModalType.Trade), 12);
            _tradeBtnBg = tradeBtn.GetComponent<Image>();
            _tradeBtnText = tradeBtn.GetComponentInChildren<Text>();

            var ecoBtn = UiStyleFactory.CreateButton(btnRow, font, "Kinh Tế", 64f, 26f, UiStyleFactory.ColButton, () => onToggleModal?.Invoke(HudModalType.EconomyStats), 12);
            _economyBtnBg = ecoBtn.GetComponent<Image>();

            var saveLoadBtn = UiStyleFactory.CreateButton(btnRow, font, "Lưu / Tải", 76f, 26f, UiStyleFactory.ColButton, () => onToggleModal?.Invoke(HudModalType.SaveLoad), 12);
            _saveLoadBtnBg = saveLoadBtn.GetComponent<Image>();

            var settingsBtn = UiStyleFactory.CreateButton(btnRow, font, "Cài Đặt", 64f, 26f, UiStyleFactory.ColButton, () => onToggleModal?.Invoke(HudModalType.Settings), 12);
            _settingsBtnBg = settingsBtn.GetComponent<Image>();

            // Quick Gameplay Utility buttons
            var peaceBtn = UiStyleFactory.CreateButton(btnRow, font, "Hòa Bình: BẬT", 118f, 26f, UiStyleFactory.ColJade, () =>
            {
                if (read != null && read.Sim != null && read.Sim.Defense != null)
                    _cmd?.SetPeacefulMode(!read.Sim.Defense.PeacefulMode);
            }, 12);
            _peacefulBtnText = peaceBtn.GetComponentInChildren<Text>();
            _peacefulBtnBg = peaceBtn.GetComponent<Image>();

            var renderBtn = UiStyleFactory.CreateButton(btnRow, font, "Hình: Greybox", 110f, 26f, UiStyleFactory.ColButton, () =>
            {
                if (read == null) return;
                int next = ((int)read.ActiveRenderMode + 1) % 3;
                _cmd?.SetRenderMode((VisualRenderMode)next);
            }, 12);
            _renderModeBtnText = renderBtn.GetComponentInChildren<Text>();

            var muteBtn = UiStyleFactory.CreateButton(btnRow, font, "Âm: BẬT", 64f, 26f, UiStyleFactory.ColButton, () =>
            {
                if (read != null)
                    _cmd?.SetMuted(!read.IsMuted);
            }, 12);
            _muteBtnText = muteBtn.GetComponentInChildren<Text>();

            UiStyleFactory.CreateButton(btnRow, font, "Menu", 50f, 26f, UiStyleFactory.ColButton, () =>
            {
                _cmd?.SetTimeSpeed(0f);
                onOpenMenu?.Invoke();
            }, 12);

            // Subtle divider separating upper controls from resource ledger
            UiStyleFactory.CreatePanel(
                "LedgerDivider",
                top,
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -66f),
                new Vector2(-32f, 1f),
                UiStyleFactory.ColDivider,
                withBorder: false,
                raycastTarget: false);

            // Row 3: Full 13-Resource Vietnamese Ledger
            _resourceLineText = UiStyleFactory.CreateText(
                "Resources", top, font,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 6f), new Vector2(-32f, 24f),
                "", 14, FontStyle.Normal, UiStyleFactory.ColTextIvory, TextAnchor.MiddleLeft);
            _resourceLineText.verticalOverflow = VerticalWrapMode.Truncate;
        }

        public void Refresh(IGameReadModel read, HudModalType activeModal = HudModalType.None)
        {
            if (read == null || read.Sim == null) return;
            var sim = read.Sim;

            int villagerCount = sim.Villagers != null ? sim.Villagers.Count : 0;
            string villageName = string.IsNullOrEmpty(sim.VillageName) ? "Ngôi Làng Cổ" : sim.VillageName;

            _villageTitleText.text =
                $"{villageName}  •  {ViLocalization.GetTierName(sim.CurrentTier)}  •  " +
                $"Dân: {villagerCount}/{sim.GetTotalHousingCapacity()} (Tự do: {sim.GetFreeLaborerCount()})  •  " +
                $"Hạnh phúc: {Mathf.RoundToInt(sim.GetAverageHappiness())}%";

            _tierHintText.text = sim.Progression != null
                ? sim.Progression.GetNextTierRequirementText(sim)
                : "";

            var inv = sim.Inventory;
            if (inv != null)
            {
                _resourceLineText.text =
                    $"Gỗ: {inv.Get(ResourceType.Log)} | Ván: {inv.Get(ResourceType.Plank)} | Tre: {inv.Get(ResourceType.Bamboo)} | " +
                    $"Đá: {inv.Get(ResourceType.Stone)} | Sắt: {inv.Get(ResourceType.Iron)} | Củi: {inv.Get(ResourceType.Firewood)}  ||  " +
                    $"Tươi: {inv.Get(ResourceType.RawFood)} | Lúa: {inv.Get(ResourceType.Paddy)} | Gạo: {inv.Get(ResourceType.Rice)} | " +
                    $"Cơm: {inv.Get(ResourceType.Meal)} | Trà: {inv.Get(ResourceType.TeaAle)} | Áo: {inv.Get(ResourceType.Coat)} | " +
                    $"Cụ: {inv.Get(ResourceType.Tools)}  ({inv.TotalItems}/{inv.StorageCapacity})";
            }

            float spd = sim.Time != null ? sim.Time.SpeedMultiplier : 0f;
            string speedLabel = spd <= 0f ? "TẠM DỪNG" : $"{spd:0}x";
            string mudBadge = sim.MudFactor > 0.25f ? " • <color=#FA9E57>Bùn lầy</color>" : "";
            if (sim.Time != null)
            {
                _clockSeasonText.text =
                    $"Năm {sim.Time.Year} • {ViLocalization.GetSeasonName(sim.Time.CurrentSeason)} (N{sim.Time.DayOfSeason}) • " +
                    $"{sim.Time.FormatClock()} • {ViLocalization.GetWeatherName(sim.Time.CurrentWeather)} " +
                    $"{Mathf.RoundToInt(sim.Time.AmbientTemperatureC)}°C{mudBadge} [{speedLabel}]";
            }

            for (int i = 0; i < _speedBtnBgs.Length; i++)
            {
                bool active = Mathf.Abs(spd - _speedValues[i]) < 0.05f;
                _speedBtnBgs[i].color = active ? UiStyleFactory.ColButtonActive : UiStyleFactory.ColButton;
            }

            // Phase 2 Modal Button Highlights
            _directoryBtnBg.color = activeModal == HudModalType.VillagerDirectory
                ? UiStyleFactory.ColButtonActive
                : UiStyleFactory.ColButton;

            bool boatDocked = sim.Trade != null && sim.Trade.IsMerchantBoatDocked;
            _tradeBtnText.text = boatDocked ? "Chợ Phiên ★" : "Chợ Phiên";
            _tradeBtnBg.color = activeModal == HudModalType.Trade
                ? UiStyleFactory.ColButtonActive
                : (boatDocked ? UiStyleFactory.ColAmberWarm : UiStyleFactory.ColButton);

            _economyBtnBg.color = activeModal == HudModalType.EconomyStats
                ? UiStyleFactory.ColButtonActive
                : UiStyleFactory.ColButton;

            _saveLoadBtnBg.color = activeModal == HudModalType.SaveLoad
                ? UiStyleFactory.ColButtonActive
                : UiStyleFactory.ColButton;

            _settingsBtnBg.color = activeModal == HudModalType.Settings
                ? UiStyleFactory.ColButtonActive
                : UiStyleFactory.ColButton;

            bool peaceful = sim.Defense == null || sim.Defense.PeacefulMode;
            _peacefulBtnText.text = peaceful ? "Hòa Bình: BẬT" : "Phòng Thủ: NHẸ";
            _peacefulBtnBg.color = peaceful ? UiStyleFactory.ColJade : UiStyleFactory.ColAmberAlert;

            _renderModeBtnText.text = read.ActiveRenderMode switch
            {
                VisualRenderMode.PrimitiveGreybox => "Hình: Greybox",
                VisualRenderMode.ProceduralLowPoly => "Hình: LowPoly",
                VisualRenderMode.BlenderCustomAssets => "Hình: Blender",
                _ => "Hình: Greybox"
            };

            _muteBtnText.text = read.IsMuted ? "Âm: TẮT" : "Âm: BẬT";
        }
    }
}
