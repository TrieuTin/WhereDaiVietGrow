using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using WhereKingdomsGrow.Core.Localization;
using WhereKingdomsGrow.Core.Model;
using WhereKingdomsGrow.Runtime.Contracts;

namespace WhereKingdomsGrow.Runtime.UI.Widgets
{
    /// <summary>
    /// Bottom construction dock: 4 category tabs, dynamically sized building cards
    /// (fits all 8 Housing, 6 Food, 8 Resource, and 3 Defense buildings cleanly with zero clipping),
    /// Road Brush, Auto-Assign, Militia Rally, and Cancel tool.
    /// </summary>
    public sealed class BuildDockWidget
    {
        private const float DockWidth = 1460f;
        private const float DockHeight = 138f;
        private const float RowHorizontalInset = 24f;
        private const float MaxCardWidth = 196f;
        private const float MinCardWidth = 92f;

        private readonly IGameReadModel _read;
        private readonly IGameCommandBus _cmd;
        private readonly Font _font;
        private readonly TooltipWidget _tooltip;
        private readonly Action _onToolSelected;

        private readonly Dictionary<BuildingCategory, Image> _catTabBgs = new Dictionary<BuildingCategory, Image>();
        private readonly RectTransform _buildButtonsRow;
        private readonly HorizontalLayoutGroup _buildRowLayout;
        private readonly Text _autoAssignBtnText;
        private readonly Image _autoAssignBtnBg;
        private readonly Text _militiaBtnText;
        private readonly Image _militiaBtnBg;

        private BuildingCategory _activeCategory = BuildingCategory.Housing;
        private BuildingCategory _lastBuiltCat = (BuildingCategory)(-1);
        private VillageTier _lastBuiltTier = (VillageTier)(-1);
        private int _lastCatalogCount = -1;

        public BuildDockWidget(
            Transform canvasRoot,
            Font font,
            IGameReadModel read,
            IGameCommandBus cmd,
            TooltipWidget tooltip,
            Action onToolSelected = null)
        {
            _read = read;
            _cmd = cmd;
            _font = font;
            _tooltip = tooltip;
            _onToolSelected = onToolSelected;

            var dock = UiStyleFactory.CreatePanel(
                "BottomDock",
                canvasRoot,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 10f),
                new Vector2(DockWidth, DockHeight),
                UiStyleFactory.ColWoodDark,
                withBorder: true);

            // Row 1: Category Tabs + Quick Tools (total width 1282px <= 1436px)
            var tabRow = UiStyleFactory.CreateHorizontalRow(
                "CategoryRow", dock,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -8f), new Vector2(-RowHorizontalInset, 34f), 8f);

            BuildingCategory[] cats =
            {
                BuildingCategory.Housing,
                BuildingCategory.Food,
                BuildingCategory.Resource,
                BuildingCategory.Defense
            };

            for (int i = 0; i < cats.Length; i++)
            {
                BuildingCategory c = cats[i];
                var btn = UiStyleFactory.CreateButton(tabRow, _font, ViLocalization.GetCategoryName(c), 130f, 32f, UiStyleFactory.ColButton, () =>
                {
                    _activeCategory = c;
                    _tooltip?.HideAll();
                    RebuildBuildButtons();
                }, 13);
                _catTabBgs[c] = btn.GetComponent<Image>();
            }

            UiStyleFactory.CreateButton(tabRow, _font, "Lát Đường Gạch (1 Đá)", 194f, 32f, UiStyleFactory.ColButton, () =>
            {
                _onToolSelected?.Invoke();
                _cmd?.BeginRoadBrush();
            }, 13);

            var autoBtn = UiStyleFactory.CreateButton(tabRow, _font, "Tự Phân Bổ: BẬT", 162f, 32f, UiStyleFactory.ColJade, () =>
            {
                if (_read != null && _read.Sim != null && _read.Sim.Economy != null)
                    _cmd?.SetAutoAssignWorkers(!_read.Sim.Economy.AutoAssignWorkers);
            }, 13);
            _autoAssignBtnText = autoBtn.GetComponentInChildren<Text>();
            _autoAssignBtnBg = autoBtn.GetComponent<Image>();

            var milBtn = UiStyleFactory.CreateButton(tabRow, _font, "Dân Binh Làng", 196f, 32f, UiStyleFactory.ColButton, () =>
            {
                _cmd?.ToggleMilitiaRally();
            }, 13);
            _militiaBtnText = milBtn.GetComponentInChildren<Text>();
            _militiaBtnBg = milBtn.GetComponent<Image>();

            UiStyleFactory.CreateButton(tabRow, _font, "Hủy Công Cụ (ESC)", 154f, 32f, UiStyleFactory.ColButton, () =>
            {
                _cmd?.CancelTool();
            }, 13);

            // Row 2: Dynamic Building Cards
            _buildButtonsRow = UiStyleFactory.CreateHorizontalRow(
                "BuildRow", dock,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 9f), new Vector2(-RowHorizontalInset, 80f), 8f);
            _buildRowLayout = _buildButtonsRow.GetComponent<HorizontalLayoutGroup>();

            RebuildBuildButtons();
        }

        public void Refresh(IGameReadModel read)
        {
            if (read == null || read.Sim == null) return;
            var sim = read.Sim;

            bool autoAssign = sim.Economy != null && sim.Economy.AutoAssignWorkers;
            _autoAssignBtnText.text = autoAssign ? "Tự Phân Bổ: BẬT" : "Tự Phân Bổ: TẮT";
            _autoAssignBtnBg.color = autoAssign ? UiStyleFactory.ColJade : UiStyleFactory.ColButton;

            int threatCount = sim.Threats != null ? sim.Threats.Count : 0;
            bool warningActive = sim.Defense != null && sim.Defense.WarningSecondsRemaining > 0f;
            bool militiaRallied = sim.Defense != null && sim.Defense.MilitiaRallied;
            bool threatAlert = threatCount > 0 || warningActive;

            _militiaBtnText.text = militiaRallied
                ? "Thu Quân Dân Binh"
                : (threatAlert ? $"Triệu Tập Dân Binh! ({threatCount})" : "Dân Binh Làng");
            _militiaBtnBg.color = militiaRallied
                ? UiStyleFactory.ColButtonActive
                : (threatAlert ? UiStyleFactory.ColAmberAlert : UiStyleFactory.ColButton);

            var defs = BuildingCatalog.GetBuildableByCategory(_activeCategory);
            int catCount = defs != null ? defs.Count : 0;
            if (_lastBuiltCat != _activeCategory || _lastBuiltTier != sim.CurrentTier || _lastCatalogCount != catCount)
                RebuildBuildButtons();
        }

        private void RebuildBuildButtons()
        {
            if (_buildButtonsRow == null || _read == null || _read.Sim == null) return;

            var defs = BuildingCatalog.GetBuildableByCategory(_activeCategory);
            int count = defs != null ? defs.Count : 0;
            _lastBuiltCat = _activeCategory;
            _lastBuiltTier = _read.Sim.CurrentTier;
            _lastCatalogCount = count;

            foreach (var kv in _catTabBgs)
                kv.Value.color = kv.Key == _activeCategory ? UiStyleFactory.ColButtonActive : UiStyleFactory.ColButton;

            for (int i = _buildButtonsRow.childCount - 1; i >= 0; i--)
            {
                GameObject child = _buildButtonsRow.GetChild(i).gameObject;
                if (Application.isPlaying)
                    UnityEngine.Object.Destroy(child);
                else
                    UnityEngine.Object.DestroyImmediate(child);
            }

            if (count <= 0) return;

            // Dynamically fit all category cards inside the exact inner row width with zero clipping or overflow
            float availableWidth = _buildButtonsRow.rect.width > 100f
                ? _buildButtonsRow.rect.width
                : (DockWidth - RowHorizontalInset);
            float spacing = count > 8 ? 6f : 8f;
            if (_buildRowLayout != null)
                _buildRowLayout.spacing = spacing;

            float fitWidth = Mathf.Floor((availableWidth - spacing * Mathf.Max(0, count - 1)) / count);
            float cardWidth = Mathf.Clamp(fitWidth, MinCardWidth, MaxCardWidth);
            int titleFontSize = cardWidth < 180f ? 11 : 12;
            int costFontSize = cardWidth < 180f ? 10 : 11;
            float iconSize = cardWidth >= 180f ? 38f : 34f;
            float badgePad = cardWidth < 120f ? 2f : 3f;
            float leftMargin = cardWidth >= 180f ? 7f : 6f;
            float iconTextGap = cardWidth >= 180f ? 7f : 6f;

            for (int i = 0; i < count; i++)
            {
                BuildingDefinition def = defs[i];
                bool unlocked = (int)_read.Sim.CurrentTier >= (int)def.RequiredTier;
                string costStr = UiStyleFactory.FormatCostCompact(def.BuildCosts);
                string label = unlocked
                    ? $"<b>{ViLocalization.GetBuildingName(def.Type)}</b>\n<size={costFontSize}><color=#D8CEBC>{costStr}</color></size>"
                    : $"<b>{ViLocalization.GetBuildingName(def.Type)}</b>\n<size={costFontSize}>[Mở ở {ViLocalization.GetTierName(def.RequiredTier)}]</size>";

                BuildingType bt = def.Type;
                var btn = UiStyleFactory.CreateButton(
                    _buildButtonsRow,
                    _font,
                    label,
                    cardWidth,
                    78f,
                    unlocked ? UiStyleFactory.ColWoodPanel : UiStyleFactory.ColButtonLocked,
                    () =>
                    {
                        if (_read == null || _read.Sim == null) return;
                        if ((int)_read.Sim.CurrentTier < (int)def.RequiredTier)
                        {
                            _cmd?.NotifyToast($"Cần đạt cấp {ViLocalization.GetTierName(def.RequiredTier)} để xây {ViLocalization.GetBuildingName(bt)}!");
                            return;
                        }
                        _onToolSelected?.Invoke();
                        _cmd?.BeginPlaceBuilding(bt);
                    },
                    titleFontSize);

                var cardOutline = btn.gameObject.AddComponent<Outline>();
                cardOutline.effectColor = unlocked
                    ? new Color(0.80f, 0.63f, 0.32f, 0.46f)
                    : new Color(0.55f, 0.48f, 0.38f, 0.22f);
                cardOutline.effectDistance = new Vector2(1f, -1f);

                // Framed building icon thumbnail from IGameReadModel.GetBuildingIcon
                var badge = UiStyleFactory.CreateIconBadge("IconBadge", btn.transform, iconSize, badgePad, raycastTarget: false);
                float frameSize = iconSize + badgePad * 2f;
                Sprite iconSprite = _read.GetBuildingIcon(bt);
                badge.Icon.sprite = iconSprite;
                badge.Icon.enabled = iconSprite != null;
                badge.Icon.color = unlocked ? UiStyleFactory.ColIconTintUnlocked : UiStyleFactory.ColIconTintLocked;
                badge.FrameBg.color = unlocked ? UiStyleFactory.ColBadgeBg : UiStyleFactory.ColButtonLocked;

                Text txt = btn.GetComponentInChildren<Text>();
                if (cardWidth >= 120f)
                {
                    badge.Frame.anchorMin = new Vector2(0f, 0.5f);
                    badge.Frame.anchorMax = new Vector2(0f, 0.5f);
                    badge.Frame.pivot = new Vector2(0f, 0.5f);
                    badge.Frame.anchoredPosition = new Vector2(leftMargin, 0f);

                    if (txt != null)
                    {
                        var txtRt = txt.rectTransform;
                        txtRt.anchorMin = Vector2.zero;
                        txtRt.anchorMax = Vector2.one;
                        txtRt.pivot = new Vector2(0.5f, 0.5f);
                        txtRt.offsetMin = new Vector2(leftMargin + frameSize + iconTextGap, 4f);
                        txtRt.offsetMax = new Vector2(-6f, -4f);
                        txt.alignment = TextAnchor.MiddleLeft;
                    }
                }
                else
                {
                    // Compact stacked fallback for ultra-narrow cards
                    badge.Frame.anchorMin = new Vector2(0.5f, 1f);
                    badge.Frame.anchorMax = new Vector2(0.5f, 1f);
                    badge.Frame.pivot = new Vector2(0.5f, 1f);
                    badge.Frame.anchoredPosition = new Vector2(0f, -4f);

                    if (txt != null)
                    {
                        var txtRt = txt.rectTransform;
                        txtRt.anchorMin = Vector2.zero;
                        txtRt.anchorMax = Vector2.one;
                        txtRt.pivot = new Vector2(0.5f, 0.5f);
                        txtRt.offsetMin = new Vector2(4f, 3f);
                        txtRt.offsetMax = new Vector2(-4f, -(frameSize + 6f));
                        txt.alignment = TextAnchor.MiddleCenter;
                    }
                }

                if (txt != null)
                {
                    txt.color = unlocked ? UiStyleFactory.ColTextIvory : UiStyleFactory.ColTextMuted;
                    txt.lineSpacing = 1.05f;
                    txt.verticalOverflow = VerticalWrapMode.Truncate;
                }

                if (_tooltip != null)
                {
                    var hover = btn.gameObject.AddComponent<BuildCardHoverTrigger>();
                    hover.Configure(
                        () => _tooltip.Show(def, _read),
                        () => _tooltip.Hide(bt));
                }
            }
        }
    }
}
