using System.Text;
using UnityEngine;
using UnityEngine.UI;
using WhereKingdomsGrow.Core.Localization;
using WhereKingdomsGrow.Core.Model;
using WhereKingdomsGrow.Runtime.Contracts;

namespace WhereKingdomsGrow.Runtime.UI.Widgets
{
    /// <summary>
    /// Right-side inspector for the currently selected villager:
    /// name, age & life stage (Trẻ em / Lao động / Cao tuổi nghỉ hưu), job, state, housing, gear,
    /// 4 visual need bars (No bụng, Ấm áp, Nghỉ ngơi, Hạnh phúc), Follow Camera button, and LifeLog journal.
    /// </summary>
    public sealed class VillagerInspectorWidget
    {
        private readonly IGameCommandBus _cmd;
        private readonly GameObject _rootGo;
        private readonly Text _titleText;
        private readonly Text _ageStageText;
        private readonly Text _infoText;
        private readonly StatBarView _hungerBar;
        private readonly StatBarView _warmthBar;
        private readonly StatBarView _restBar;
        private readonly StatBarView _happinessBar;
        private readonly Text _journalText;
        private readonly Text _followBtnText;
        private readonly Image _followBtnBg;
        private IGameReadModel _lastRead;

        public VillagerInspectorWidget(Transform canvasRoot, Font font, IGameCommandBus cmd)
        {
            _cmd = cmd;

            var panel = UiStyleFactory.CreatePanel(
                "VillagerInspector",
                canvasRoot,
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(-16f, -110f),
                new Vector2(368f, 476f),
                UiStyleFactory.ColWoodPanel,
                withBorder: true);
            _rootGo = panel.gameObject;

            _titleText = UiStyleFactory.CreateText(
                "VilTitle", panel, font,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -10f), new Vector2(-28f, 28f),
                "", 18, FontStyle.Bold, UiStyleFactory.ColTextGold, TextAnchor.MiddleLeft);

            _ageStageText = UiStyleFactory.CreateText(
                "VilAgeStage", panel, font,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -38f), new Vector2(-28f, 22f),
                "", 13, FontStyle.Bold, UiStyleFactory.ColTextJade, TextAnchor.MiddleLeft);

            UiStyleFactory.CreatePanel(
                "VilDivider1", panel,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -64f), new Vector2(-28f, 1.5f),
                UiStyleFactory.ColDivider, withBorder: false, raycastTarget: false);

            _infoText = UiStyleFactory.CreateText(
                "VilInfo", panel, font,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -68f), new Vector2(-28f, 94f),
                "", 13, FontStyle.Normal, UiStyleFactory.ColTextIvory, TextAnchor.UpperLeft);
            _infoText.verticalOverflow = VerticalWrapMode.Truncate;

            // 4 Visual Needs Bars
            var barsCol = UiStyleFactory.CreateVerticalColumn(
                "NeedBars", panel,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -166f), new Vector2(-28f, 104f),
                5f, TextAnchor.UpperLeft, controlChildWidth: false, controlChildHeight: false);

            _hungerBar = UiStyleFactory.CreateStatBar(barsCol, font, "No bụng", 340f, 22f);
            _warmthBar = UiStyleFactory.CreateStatBar(barsCol, font, "Ấm áp", 340f, 22f);
            _restBar = UiStyleFactory.CreateStatBar(barsCol, font, "Nghỉ ngơi", 340f, 22f);
            _happinessBar = UiStyleFactory.CreateStatBar(barsCol, font, "Hạnh phúc", 340f, 22f);

            UiStyleFactory.CreatePanel(
                "VilDivider2", panel,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -276f), new Vector2(-28f, 1.5f),
                UiStyleFactory.ColDivider, withBorder: false, raycastTarget: false);

            _journalText = UiStyleFactory.CreateText(
                "VilJournal", panel, font,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -284f), new Vector2(-28f, -346f),
                "", 12, FontStyle.Normal, UiStyleFactory.ColTextIvory, TextAnchor.UpperLeft);
            _journalText.verticalOverflow = VerticalWrapMode.Truncate;

            var followBtn = UiStyleFactory.CreateButton(panel, font, "Đi Theo Ngắm (Follow)", 336f, 38f, UiStyleFactory.ColJade, () =>
            {
                _cmd?.ToggleFollowSelectedVillager();
                Refresh(_lastRead);
            }, 14);
            UiStyleFactory.AnchorBottomCenter(followBtn.GetComponent<RectTransform>(), 14f);
            _followBtnText = followBtn.GetComponentInChildren<Text>();
            _followBtnBg = followBtn.GetComponent<Image>();

            _rootGo.SetActive(false);
        }

        public void Refresh(IGameReadModel read)
        {
            _lastRead = read;
            if (read == null || read.Sim == null || read.SelectedBuildingId != -1 || read.SelectedVillagerId < 0)
            {
                _rootGo.SetActive(false);
                return;
            }

            VillagerEntity v = read.Sim.GetVillagerById(read.SelectedVillagerId);
            if (v == null)
            {
                _rootGo.SetActive(false);
                return;
            }

            _rootGo.SetActive(true);
            _titleText.text = string.IsNullOrEmpty(v.Name) ? "Cư dân làng" : v.Name;

            string lifeStage;
            string jobDisplay;
            if (v.IsChild)
            {
                lifeStage = "Trẻ em";
                _ageStageText.color = UiStyleFactory.ColTextJade;
                jobDisplay = v.Job == JobType.Laborer ? "Trẻ em (Chưa lao động)" : ViLocalization.GetJobName(v.Job);
            }
            else if (v.IsElder)
            {
                lifeStage = "Cao tuổi nghỉ hưu";
                _ageStageText.color = UiStyleFactory.ColTextGold;
                jobDisplay = v.Job == JobType.Laborer ? "Nghỉ hưu • Quây quần sân đình" : ViLocalization.GetJobName(v.Job);
            }
            else
            {
                lifeStage = "Lao động";
                _ageStageText.color = UiStyleFactory.ColTextMuted;
                jobDisplay = ViLocalization.GetJobName(v.Job);
            }

            _ageStageText.text = $"{v.Age} tuổi  •  {lifeStage}";

            BuildingInstance home = v.HomeBuildingId >= 0 ? read.Sim.GetBuildingById(v.HomeBuildingId) : null;
            string housingText = home != null
                ? $"{ViLocalization.GetBuildingName(home.Type)} (ấm áp)"
                : "Tạm trú bên Bếp Lửa";

            var info = new StringBuilder();
            info.AppendLine($"Nghề nghiệp: {jobDisplay}");
            info.AppendLine($"Trạng thái: {ViLocalization.GetStateName(v.State)}");
            info.AppendLine($"Chỗ ở: {housingText}");
            info.Append($"Trang bị: {(v.HasTools ? "Có Nông cụ" : "Tay không")} • {(v.HasWarmCoat ? "Có Áo ấm" : "Áo vải thường")}");
            _infoText.text = info.ToString();

            _hungerBar.SetValue(v.Hunger);
            _warmthBar.SetValue(v.Warmth);
            _restBar.SetValue(v.Rest);
            _happinessBar.SetValue(v.Happiness);

            var logSb = new StringBuilder();
            logSb.AppendLine("<color=#FAD98F><b>Nhật ký sinh hoạt:</b></color>");
            if (v.LifeLog == null || v.LifeLog.Count == 0)
            {
                logSb.AppendLine("  • Chưa có ghi chép sinh hoạt.");
            }
            else
            {
                int start = Mathf.Max(0, v.LifeLog.Count - 5);
                for (int i = v.LifeLog.Count - 1; i >= start; i--)
                    logSb.AppendLine($"  • {v.LifeLog[i]}");
            }
            _journalText.text = logSb.ToString();

            _followBtnText.text = read.IsFollowingVillager ? "Dừng Đi Theo" : "Đi Theo Ngắm (Follow)";
            _followBtnBg.color = read.IsFollowingVillager ? UiStyleFactory.ColButtonActive : UiStyleFactory.ColJade;
        }
    }
}
