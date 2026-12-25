using System;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using WhereKingdomsGrow.Core.Localization;
using WhereKingdomsGrow.Core.Model;
using WhereKingdomsGrow.Runtime.Contracts;

namespace WhereKingdomsGrow.Runtime.UI.Widgets
{
    /// <summary>
    /// Pointer hover relay attached to each building button in BuildDockWidget.
    /// Automatically invokes onExit when disabled so tooltips never remain stuck on tab switches.
    /// </summary>
    public sealed class BuildCardHoverTrigger : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private Action _onEnter;
        private Action _onExit;
        private bool _isHovered;

        public void Configure(Action onEnter, Action onExit)
        {
            _onEnter = onEnter;
            _onExit = onExit;
        }

        public void OnPointerEnter(PointerEventData eventData) { _isHovered = true; _onEnter?.Invoke(); }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (!_isHovered) return;
            _isHovered = false;
            _onExit?.Invoke();
        }

        private void OnDisable()
        {
            if (!_isHovered) return;
            _isHovered = false;
            _onExit?.Invoke();
        }
    }

    /// <summary>
    /// Smart Vietnamese building tooltip displayed cleanly above the BottomDock on card hover.
    /// Shows title, unlock tier, full description, build costs, workers, aura/housing/storage stats, and production chain.
    /// </summary>
    public sealed class TooltipWidget
    {
        private readonly RectTransform _panelRt;
        private readonly GameObject _rootGo;
        private readonly Image _iconFrameBg;
        private readonly Image _iconImage;
        private readonly Text _titleText;
        private readonly Text _tierText;
        private readonly Text _descText;
        private readonly Text _detailsText;
        private readonly Text _chainText;
        private BuildingType? _hoveredType;

        public TooltipWidget(Transform canvasRoot, Font font)
        {
            _panelRt = UiStyleFactory.CreatePanel(
                "BuildingTooltip", canvasRoot,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 158f), new Vector2(640f, 180f),
                UiStyleFactory.ColWoodPanel, withBorder: true, raycastTarget: false);
            _rootGo = _panelRt.gameObject;

            var layout = _rootGo.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(16, 16, 12, 12);
            layout.spacing = 6f;
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            var fitter = _rootGo.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Header row: prominent framed 52x52 building icon + neatly offset Vietnamese title & tier badge
            var headerRow = UiStyleFactory.CreateHorizontalRow(
                "TooltipHeader", _panelRt,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                Vector2.zero, new Vector2(608f, 58f),
                12f, TextAnchor.MiddleLeft);
            var headerRowLe = headerRow.gameObject.AddComponent<LayoutElement>();
            headerRowLe.minHeight = 58f;
            headerRowLe.preferredHeight = 58f;

            var iconBadge = UiStyleFactory.CreateIconBadge("TooltipIconFrame", headerRow, 52f, 3f, raycastTarget: false);
            var iconFrameLe = iconBadge.Frame.gameObject.AddComponent<LayoutElement>();
            iconFrameLe.minWidth = 58f;
            iconFrameLe.minHeight = 58f;
            iconFrameLe.preferredWidth = 58f;
            iconFrameLe.preferredHeight = 58f;
            _iconFrameBg = iconBadge.FrameBg;
            _iconImage = iconBadge.Icon;

            var headerTextCol = UiStyleFactory.CreateVerticalColumn(
                "TooltipHeaderText", headerRow,
                Vector2.zero, Vector2.zero, new Vector2(0f, 0.5f),
                Vector2.zero, new Vector2(538f, 56f),
                4f, TextAnchor.MiddleLeft, controlChildWidth: true, controlChildHeight: true);
            var headerTextLe = headerTextCol.gameObject.AddComponent<LayoutElement>();
            headerTextLe.preferredWidth = 538f;
            headerTextLe.preferredHeight = 56f;

            _titleText = CreateTooltipLine("TooltipTitle", headerTextCol, font, 18, FontStyle.Bold, UiStyleFactory.ColTextGold);
            _tierText = CreateTooltipLine("TooltipTier", headerTextCol, font, 13, FontStyle.Bold, UiStyleFactory.ColTextJade);
            _descText = CreateTooltipLine("TooltipDesc", _panelRt, font, 13, FontStyle.Normal, UiStyleFactory.ColTextIvory);
            UiStyleFactory.CreateDivider(_panelRt, 1.5f);
            _detailsText = CreateTooltipLine("TooltipDetails", _panelRt, font, 13, FontStyle.Normal, UiStyleFactory.ColTextIvory);
            _chainText = CreateTooltipLine("TooltipChain", _panelRt, font, 13, FontStyle.Bold, UiStyleFactory.ColTextGold);
            _rootGo.SetActive(false);
        }

        public void BringToFront() => _panelRt.SetAsLastSibling();

        public void Show(BuildingDefinition def, IGameReadModel read)
        {
            if (def == null || read == null || read.Sim == null) return;
            _hoveredType = def.Type;
            Bind(def, read);
            _rootGo.SetActive(true);
            LayoutRebuilder.ForceRebuildLayoutImmediate(_panelRt);
        }

        public void Hide(BuildingType type)
        {
            if (_hoveredType.HasValue && _hoveredType.Value == type) HideAll();
        }

        public void HideAll()
        {
            _hoveredType = null;
            if (_rootGo != null) _rootGo.SetActive(false);
        }

        public void RefreshIfVisible(IGameReadModel read)
        {
            if (!_hoveredType.HasValue || _rootGo == null || !_rootGo.activeSelf || read == null || read.Sim == null) return;
            Bind(BuildingCatalog.Get(_hoveredType.Value), read);
            LayoutRebuilder.ForceRebuildLayoutImmediate(_panelRt);
        }

        private void Bind(BuildingDefinition def, IGameReadModel read)
        {
            if (def == null || read == null || read.Sim == null) return;

            bool hasPlacementBanner = !string.IsNullOrEmpty(read.PlacementStatusText);
            _panelRt.anchoredPosition = new Vector2(0f, hasPlacementBanner ? 200f : 158f);

            bool unlocked = (int)read.Sim.CurrentTier >= (int)def.RequiredTier;
            string tierName = ViLocalization.GetTierName(def.RequiredTier);

            Sprite icon = read.GetBuildingIcon(def.Type);
            if (_iconImage != null)
            {
                _iconImage.sprite = icon;
                _iconImage.enabled = icon != null;
                _iconImage.color = unlocked ? UiStyleFactory.ColIconTintUnlocked : UiStyleFactory.ColIconTintLocked;
            }
            if (_iconFrameBg != null)
            {
                _iconFrameBg.color = unlocked ? UiStyleFactory.ColBadgeBg : UiStyleFactory.ColButtonLocked;
            }

            _titleText.text = ViLocalization.GetBuildingName(def.Type);
            _tierText.color = unlocked ? UiStyleFactory.ColTextJade : UiStyleFactory.ColTextAlert;
            _tierText.text = unlocked
                ? $"[Đã mở khóa • Cấp {tierName}]"
                : $"[Chưa mở khóa • Yêu cầu cấp {tierName}]";

            string desc = ViLocalization.GetBuildingDesc(def.Type);
            bool hasDesc = !string.IsNullOrEmpty(desc);
            _descText.gameObject.SetActive(hasDesc);
            if (hasDesc) _descText.text = desc;

            var sb = new StringBuilder();
            sb.Append("Chi phí: ").Append(UiStyleFactory.FormatCostShort(def.BuildCosts));
            sb.Append(def.MaxWorkers > 0
                ? $"   |   Nhân công: {def.MaxWorkers} ({ViLocalization.GetJobName(def.WorkerJob)})"
                : "   |   Nhân công: Tự vận hành");

            var stats = new StringBuilder();
            if (def.HousingCapacity > 0) AppendStat(stats, $"Chỗ ở: +{def.HousingCapacity} dân");
            if (def.StorageBonus > 0) AppendStat(stats, $"Kho chứa: +{def.StorageBonus}");
            if (def.HappinessAura > 0f) AppendStat(stats, $"Hạnh phúc: +{def.HappinessAura:0}% ({def.HappinessRadius:0}m)");
            if (def.WarmthRadius > 0f) AppendStat(stats, $"Sưởi ấm: {def.WarmthRadius:0}m");
            if (def.RequiresWaterEdge) AppendStat(stats, "Đặt ven bờ sông/hồ");
            if (def.IsBridge) AppendStat(stats, "Bắc qua sông/ao cho dân đi lại");
            if (def.IsSocialHub) AppendStat(stats, "Điểm tụ tập buổi tối");
            if (def.IsBuffaloBarn) AppendStat(stats, "Nuôi 2 Trâu cày ruộng & kéo hàng ×3");
            if (def.IsTradeDock) AppendStat(stats, "Đón Thương Thuyền giao thương theo mùa");
            if (def.IsDefenseTower) AppendStat(stats, "Chòi bắn tên phòng thủ");
            if (def.IsGate) AppendStat(stats, "Cổng làng: dân qua tự do, làm chậm kẻ địch");
            else if (def.IsPalisade) AppendStat(stats, "Lũy tre làm chậm kẻ địch");
            if (def.UpgradesTo.HasValue)
                AppendStat(stats, $"Nâng cấp → {ViLocalization.GetBuildingName(def.UpgradesTo.Value)}");

            if (stats.Length > 0) sb.AppendLine().Append(stats);
            _detailsText.text = sb.ToString();

            string chain = BuildProductionChainText(def);
            bool hasChain = !string.IsNullOrEmpty(chain);
            _chainText.gameObject.SetActive(hasChain);
            if (hasChain) _chainText.text = chain;
        }

        private static string BuildProductionChainText(BuildingDefinition def)
        {
            if (def.IsFarm)
                return "Chuỗi sản xuất: Xuân cấy → Hạ xanh → Thu gặt Lúa thóc (Đông nghỉ đất)";

            if (def.IsBuffaloBarn)
                return "Hỗ trợ nông nghiệp: Trâu tự cày ruộng (+35% sản lượng, +20% tốc độ) & chở vật liệu ×3";

            if (def.IsTradeDock)
                return "Giao thương đường sông: Thương Thuyền định kỳ cập bến trao đổi hàng hóa quý";

            bool hasIn = def.RecipeInputs != null && def.RecipeInputs.Length > 0;
            bool hasOut = def.RecipeOutputs != null && def.RecipeOutputs.Length > 0;
            if (!hasIn && !hasOut) return string.Empty;

            string cycle = def.ProductionCycleSeconds > 0f ? $" ({def.ProductionCycleSeconds:0}s/lượt)" : "";
            string outStr = UiStyleFactory.FormatResourceList(def.RecipeOutputs);
            if (hasIn && hasOut)
                return $"Chuỗi sản xuất: {UiStyleFactory.FormatResourceList(def.RecipeInputs)}  →  {outStr}{cycle}";
            return hasOut
                ? $"Chuỗi sản xuất: Khai thác tự nhiên  →  {outStr}{cycle}"
                : $"Tiêu thụ: {UiStyleFactory.FormatResourceList(def.RecipeInputs)}{cycle}";
        }

        private static void AppendStat(StringBuilder sb, string item)
        {
            if (sb.Length > 0) sb.Append("  •  ");
            sb.Append(item);
        }

        private static Text CreateTooltipLine(string name, Transform parent, Font font, int fontSize, FontStyle style, Color color) =>
            UiStyleFactory.CreateText(
                name, parent, font,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                Vector2.zero, Vector2.zero, "", fontSize, style, color, TextAnchor.UpperLeft, raycastTarget: false);
    }
}
