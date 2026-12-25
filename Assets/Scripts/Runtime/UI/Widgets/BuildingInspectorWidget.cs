using System.Text;
using UnityEngine;
using UnityEngine.UI;
using WhereKingdomsGrow.Core.Localization;
using WhereKingdomsGrow.Core.Model;
using WhereKingdomsGrow.Runtime.Contracts;

namespace WhereKingdomsGrow.Runtime.UI.Widgets
{
    /// <summary>
    /// Right-side inspector for the currently selected building:
    /// construction/upgrade material progress, durability, housing residents, firewood fuel,
    /// rice paddy fertility & growth, +/- worker allocation, upgrade, and demolish controls.
    /// </summary>
    public sealed class BuildingInspectorWidget
    {
        private readonly IGameReadModel _read;
        private readonly IGameCommandBus _cmd;
        private readonly GameObject _rootGo;
        private readonly Image _iconImage;
        private readonly Text _titleText;
        private readonly Text _subtitleText;
        private readonly Text _bodyText;
        private readonly GameObject _workerRowGo;
        private readonly Text _workerCountText;
        private readonly GameObject _upgradeBtnGo;
        private readonly Text _upgradeBtnText;
        private readonly GameObject _demolishBtnGo;

        public BuildingInspectorWidget(Transform canvasRoot, Font font, IGameReadModel read, IGameCommandBus cmd)
        {
            _read = read;
            _cmd = cmd;

            var panel = UiStyleFactory.CreatePanel(
                "BuildingInspector",
                canvasRoot,
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(-16f, -110f),
                new Vector2(368f, 476f),
                UiStyleFactory.ColWoodPanel,
                withBorder: true);
            _rootGo = panel.gameObject;

            // Framed 48x48 building icon at top-left
            var iconBadge = UiStyleFactory.CreateIconBadge("InsIconFrame", panel, 48f, 3f, raycastTarget: false);
            iconBadge.Frame.anchorMin = new Vector2(0f, 1f);
            iconBadge.Frame.anchorMax = new Vector2(0f, 1f);
            iconBadge.Frame.pivot = new Vector2(0f, 1f);
            iconBadge.Frame.anchoredPosition = new Vector2(14f, -12f);
            _iconImage = iconBadge.Icon;

            _titleText = UiStyleFactory.CreateText(
                "InsTitle", panel, font,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(78f, -13f), new Vector2(-92f, 28f),
                "", 17, FontStyle.Bold, UiStyleFactory.ColTextGold, TextAnchor.MiddleLeft);
            _titleText.verticalOverflow = VerticalWrapMode.Truncate;

            _subtitleText = UiStyleFactory.CreateText(
                "InsSubtitle", panel, font,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(78f, -42f), new Vector2(-92f, 20f),
                "", 12, FontStyle.Italic, UiStyleFactory.ColTextMuted, TextAnchor.MiddleLeft);
            _subtitleText.verticalOverflow = VerticalWrapMode.Truncate;

            UiStyleFactory.CreatePanel(
                "InsDivider", panel,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -74f), new Vector2(-28f, 1.5f),
                UiStyleFactory.ColDivider, withBorder: false, raycastTarget: false);

            _bodyText = UiStyleFactory.CreateText(
                "InsBody", panel, font,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -82f), new Vector2(-28f, -234f),
                "", 14, FontStyle.Normal, UiStyleFactory.ColTextIvory, TextAnchor.UpperLeft);
            _bodyText.verticalOverflow = VerticalWrapMode.Truncate;

            // Worker +/- control row
            var wRow = UiStyleFactory.CreateHorizontalRow(
                "WorkerRow", panel,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 104f), new Vector2(-24f, 36f), 8f, TextAnchor.MiddleCenter);
            _workerRowGo = wRow.gameObject;

            UiStyleFactory.CreateButton(wRow, font, "-", 38f, 32f, UiStyleFactory.ColButton, () =>
            {
                if (_read == null || _read.SelectedBuildingId < 0) return;
                _cmd?.AdjustBuildingWorkers(_read.SelectedBuildingId, -1);
                Refresh(_read);
            });

            _workerCountText = UiStyleFactory.CreateText(
                "WorkerLbl", wRow, font,
                Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(248f, 32f),
                "", 13, FontStyle.Bold, UiStyleFactory.ColTextIvory, TextAnchor.MiddleCenter);
            var wLe = _workerCountText.gameObject.AddComponent<LayoutElement>();
            wLe.preferredWidth = 248f;
            wLe.preferredHeight = 32f;

            UiStyleFactory.CreateButton(wRow, font, "+", 38f, 32f, UiStyleFactory.ColJade, () =>
            {
                if (_read == null || _read.SelectedBuildingId < 0) return;
                _cmd?.AdjustBuildingWorkers(_read.SelectedBuildingId, +1);
                Refresh(_read);
            });

            // Upgrade Button
            var upBtn = UiStyleFactory.CreateButton(panel, font, "Nâng Cấp", 336f, 38f, UiStyleFactory.ColJade, () =>
            {
                if (_read == null || _read.SelectedBuildingId < 0 || _cmd == null) return;
                if (!_cmd.UpgradeBuilding(_read.SelectedBuildingId, out string msg) && !string.IsNullOrEmpty(msg))
                    _cmd.NotifyToast(msg);
                Refresh(_read);
            }, 12);
            UiStyleFactory.AnchorBottomCenter(upBtn.GetComponent<RectTransform>(), 56f);
            _upgradeBtnGo = upBtn.gameObject;
            _upgradeBtnText = upBtn.GetComponentInChildren<Text>();

            // Demolish Button
            var demBtn = UiStyleFactory.CreateButton(panel, font, "Tháo Dỡ Công Trình (Hoàn 40%)", 336f, 34f, UiStyleFactory.ColButtonActive, () =>
            {
                if (_read == null || _read.SelectedBuildingId < 0) return;
                _cmd?.DemolishBuilding(_read.SelectedBuildingId);
                Refresh(_read);
            }, 13);
            UiStyleFactory.AnchorBottomCenter(demBtn.GetComponent<RectTransform>(), 14f);
            _demolishBtnGo = demBtn.gameObject;

            _rootGo.SetActive(false);
        }

        public void Refresh(IGameReadModel read)
        {
            if (read == null || read.Sim == null || read.SelectedBuildingId < 0)
            {
                _rootGo.SetActive(false);
                return;
            }

            BuildingInstance b = read.Sim.GetBuildingById(read.SelectedBuildingId);
            if (b == null || b.Definition == null)
            {
                _rootGo.SetActive(false);
                return;
            }

            BuildingDefinition def = b.Definition;
            _rootGo.SetActive(true);
            _titleText.text = ViLocalization.GetBuildingName(b.Type);

            if (_subtitleText != null)
            {
                string statusTag = b.IsUpgrading
                    ? "Đang nâng cấp"
                    : (b.IsConstructed ? "Đang hoạt động" : "Đang xây dựng");
                _subtitleText.text = $"{ViLocalization.GetCategoryName(def.Category)} • {statusTag}";
            }

            if (_iconImage != null)
            {
                Sprite icon = read.GetBuildingIcon(b.Type);
                _iconImage.sprite = icon;
                _iconImage.enabled = icon != null;
                _iconImage.color = UiStyleFactory.ColIconTintUnlocked;
            }

            var sb = new StringBuilder();
            sb.AppendLine(ViLocalization.GetBuildingDesc(b.Type));
            sb.AppendLine();

            if (!b.IsConstructed || b.IsUpgrading)
            {
                float pct = b.ConstructionRatio * 100f;
                string label = b.IsUpgrading ? "Đang nâng cấp" : "Đang xây dựng";
                sb.AppendLine($"{label}: {UiStyleFactory.MakeBar(pct)} {Mathf.RoundToInt(pct)}%");
                if (b.Materials != null)
                {
                    for (int i = 0; i < b.Materials.Count; i++)
                    {
                        var m = b.Materials[i];
                        sb.AppendLine($"  • {ViLocalization.GetResourceName(m.Type)}: {m.Delivered}/{m.Required}");
                    }
                }
            }
            else
            {
                sb.AppendLine($"Độ bền công trình: {Mathf.RoundToInt(b.Integrity)}%");

                if (def.HousingCapacity > 0)
                {
                    int resCount = b.ResidentIds != null ? b.ResidentIds.Count : 0;
                    sb.AppendLine($"Cư dân đang ở: {resCount}/{def.HousingCapacity}");
                    sb.AppendLine($"Củi sưởi dự trữ: {Mathf.RoundToInt(b.FirewoodFuel)}");
                }

                if (def.IsFarm)
                {
                    sb.AppendLine($"Độ phì nhiêu đất: {Mathf.RoundToInt(b.LocalSoilFertility * 100f)}%");
                    sb.AppendLine(b.IsCropPlanted
                        ? $"Lúa sinh trưởng: {UiStyleFactory.MakeBar(b.CropGrowth * 100f)} {Mathf.RoundToInt(b.CropGrowth * 100f)}%"
                        : "Đất đang nghỉ chờ mùa gieo cấy (Xuân/Hạ)");
                }

                if (def.IsBuffaloBarn)
                {
                    int barnBuffaloes = 0;
                    if (read.Sim.Buffaloes != null)
                    {
                        for (int i = 0; i < read.Sim.Buffaloes.Count; i++)
                        {
                            if (read.Sim.Buffaloes[i] != null && read.Sim.Buffaloes[i].BarnBuildingId == b.Id)
                                barnBuffaloes++;
                        }
                    }
                    sb.AppendLine($"Trâu tại chuồng: {barnBuffaloes}/2 (Cày ruộng +35%, kéo hàng ×3)");
                }

                if (def.IsTradeDock && read.Sim.Trade != null)
                {
                    sb.AppendLine(read.Sim.Trade.IsMerchantBoatDocked
                        ? $"Thương thuyền: Đang cập bến (còn {Mathf.Max(0, Mathf.CeilToInt(read.Sim.Trade.BoatTimeRemaining))}s)"
                        : $"Thương thuyền: Dự kiến cập bến sau {Mathf.Max(0, Mathf.CeilToInt(read.Sim.Trade.NextBoatCountdown))}s");
                }

                if (def.IsBridge)
                    sb.AppendLine("Cầu gỗ bắc qua sông: dân làng đi lại thuận tiện giữa hai bờ");
                else if (def.IsGate)
                    sb.AppendLine("Cổng làng: dân làng qua tự do, làm chậm kẻ lạ mặt");

                if (def.StorageBonus > 0)
                    sb.AppendLine($"Sức chứa kho cộng thêm: +{def.StorageBonus}");

                if (def.HappinessAura > 0f)
                    sb.AppendLine($"Tỏa hạnh phúc: +{def.HappinessAura:0}% (bán kính {def.HappinessRadius:0}m)");

                if (def.RecipeOutputs != null && def.RecipeOutputs.Length > 0)
                {
                    string outStr = UiStyleFactory.FormatResourceList(def.RecipeOutputs);
                    if (def.RecipeInputs != null && def.RecipeInputs.Length > 0)
                        sb.AppendLine($"Sản xuất: {UiStyleFactory.FormatResourceList(def.RecipeInputs)} → {outStr}");
                    else
                        sb.AppendLine($"Thu hoạch: {outStr}");
                }
            }

            _bodyText.text = sb.ToString();

            bool hasWorkers = b.IsConstructed && def.MaxWorkers > 0;
            _workerRowGo.SetActive(hasWorkers);
            if (hasWorkers)
            {
                int assigned = b.AssignedWorkerIds != null ? b.AssignedWorkerIds.Count : 0;
                _workerCountText.text = $"Nhân công: {assigned}/{b.DesiredWorkers} (Tối đa {def.MaxWorkers})";
            }

            bool canShowUpgrade = b.IsConstructed && !b.IsUpgrading && def.UpgradesTo.HasValue;
            _upgradeBtnGo.SetActive(canShowUpgrade);
            if (canShowUpgrade)
            {
                string targetName = ViLocalization.GetBuildingName(def.UpgradesTo.Value);
                string costStr = UiStyleFactory.FormatCostCompact(def.UpgradeCosts);
                _upgradeBtnText.text = $"Nâng Cấp → {targetName} ({costStr})";
            }

            _demolishBtnGo.SetActive(true);
        }
    }
}
