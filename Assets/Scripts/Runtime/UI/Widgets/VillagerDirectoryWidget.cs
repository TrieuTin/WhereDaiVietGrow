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
    /// P2-5 — Sổ Cư Dân (Villager Directory Modal):
    /// Filterable, scrollable villager roster with pooled rows (supports 200+ villagers cleanly),
    /// housing badges, happiness color coding, and instant "Xem" / "Theo" camera actions.
    /// </summary>
    public sealed class VillagerDirectoryWidget
    {
        private enum FilterMode
        {
            All = 0,
            Workers = 1,
            Homeless = 2,
            LowMood = 3,
            YoungAndElder = 4
        }

        private sealed class RowView
        {
            public GameObject RootGo;
            public Image Bg;
            public Text NameText;
            public Text AgeText;
            public Text JobText;
            public Text StateText;
            public Text HousingText;
            public Text HappinessText;
            public int BoundVillagerId = -1;
        }

        private readonly IGameCommandBus _cmd;
        private readonly Font _font;
        private readonly Action _onRequestClose;

        private readonly GameObject _rootGo;
        private readonly Text _subtitleText;
        private readonly ScrollViewRefs _scroll;
        private readonly Text _emptyText;

        private readonly Image[] _filterBtnBgs = new Image[5];
        private readonly Text[] _filterBtnTexts = new Text[5];
        private readonly List<RowView> _rowPool = new List<RowView>();
        private readonly List<VillagerEntity> _filteredBuffer = new List<VillagerEntity>(64);

        private FilterMode _activeFilter = FilterMode.All;
        private IGameReadModel _lastRead;

        public bool IsVisible => _rootGo != null && _rootGo.activeSelf;

        public VillagerDirectoryWidget(Transform canvasRoot, Font font, IGameCommandBus cmd, Action onRequestClose)
        {
            _cmd = cmd;
            _font = font;
            _onRequestClose = onRequestClose;

            var frame = UiStyleFactory.CreateModalFrame(
                "VillagerDirectoryModal",
                canvasRoot,
                font,
                new Vector2(860f, 580f),
                "SỔ CƯ DÂN LÀNG",
                () => _onRequestClose?.Invoke(),
                yOffset: 22f,
                withSubtitle: true);

            _rootGo = frame.RootGo;
            _subtitleText = frame.SubtitleText;
            UiModalFader.Attach(_rootGo);

            // Filter button row
            var filterRow = UiStyleFactory.CreateHorizontalRow(
                "FilterRow", frame.Panel,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -70f), new Vector2(-32f, 34f),
                8f, TextAnchor.MiddleLeft);

            string[] filterLabels = { "Tất cả", "Lao động", "Chưa nhà", "Tâm trạng <60%", "Trẻ & Cao tuổi" };
            float[] filterWidths = { 120f, 134f, 134f, 178f, 166f };
            for (int i = 0; i < filterLabels.Length; i++)
            {
                FilterMode mode = (FilterMode)i;
                var btn = UiStyleFactory.CreateButton(
                    filterRow, font, filterLabels[i], filterWidths[i], 30f, UiStyleFactory.ColButton,
                    () =>
                    {
                        _activeFilter = mode;
                        Refresh(_lastRead);
                    }, 13);
                _filterBtnBgs[i] = btn.GetComponent<Image>();
                _filterBtnTexts[i] = btn.GetComponentInChildren<Text>();
            }

            // Column Header Strip aligned cleanly with rows below
            var colHeader = UiStyleFactory.CreatePanel(
                "ColumnHeader", frame.Panel,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -110f), new Vector2(-32f, 28f),
                UiStyleFactory.ColWoodDark, withBorder: false, raycastTarget: false);

            var hdrRow = UiStyleFactory.CreateHorizontalRow(
                "HeaderCols", colHeader,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(-28f, 0f),
                6f, TextAnchor.MiddleLeft);

            CreateCellText(hdrRow, "Họ Tên", 156f, 12, FontStyle.Bold, UiStyleFactory.ColTextGold, TextAnchor.MiddleLeft);
            CreateCellText(hdrRow, "Tuổi", 42f, 12, FontStyle.Bold, UiStyleFactory.ColTextGold, TextAnchor.MiddleCenter);
            CreateCellText(hdrRow, "Nghề nghiệp", 138f, 12, FontStyle.Bold, UiStyleFactory.ColTextGold, TextAnchor.MiddleLeft);
            CreateCellText(hdrRow, "Trạng thái", 162f, 12, FontStyle.Bold, UiStyleFactory.ColTextGold, TextAnchor.MiddleLeft);
            CreateCellText(hdrRow, "Nhà ở", 84f, 12, FontStyle.Bold, UiStyleFactory.ColTextGold, TextAnchor.MiddleCenter);
            CreateCellText(hdrRow, "Vui vẻ", 54f, 12, FontStyle.Bold, UiStyleFactory.ColTextGold, TextAnchor.MiddleRight);
            CreateCellText(hdrRow, "Thao tác", 114f, 12, FontStyle.Bold, UiStyleFactory.ColTextGold, TextAnchor.MiddleCenter);

            // Scrollable Villager Roster
            _scroll = UiStyleFactory.CreateScrollView(
                "VillagerScroll", frame.Panel,
                Vector2.zero, Vector2.one,
                new Vector2(16f, 16f), new Vector2(-16f, -142f),
                itemSpacing: 4f, pad: 6);

            _emptyText = UiStyleFactory.CreateText(
                "EmptyNote", _scroll.Root, font,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(-32f, -32f),
                "Không có cư dân nào phù hợp bộ lọc hiện tại.",
                14, FontStyle.Italic, UiStyleFactory.ColTextMuted, TextAnchor.MiddleCenter);
            _emptyText.gameObject.SetActive(false);

            _rootGo.SetActive(false);
        }

        public void SetVisible(bool visible, IGameReadModel read)
        {
            if (_rootGo == null) return;
            _rootGo.SetActive(visible);
            if (visible)
            {
                if (_scroll != null && _scroll.ScrollRect != null)
                    _scroll.ScrollRect.verticalNormalizedPosition = 1f;
                Refresh(read);
            }
        }

        public void Refresh(IGameReadModel read)
        {
            _lastRead = read;
            if (!IsVisible || read == null || read.Sim == null) return;

            var sim = read.Sim;
            var villagers = sim.Villagers;

            int countAll = villagers != null ? villagers.Count : 0;
            int countWorkers = 0;
            int countHomeless = 0;
            int countLowMood = 0;
            int countYoungElder = 0;

            _filteredBuffer.Clear();
            if (villagers != null)
            {
                for (int i = 0; i < villagers.Count; i++)
                {
                    var v = villagers[i];
                    if (v == null) continue;
                    bool isYoungOrElder = v.IsChild || v.IsElder;
                    bool isWorker = !isYoungOrElder;
                    bool isHomeless = v.HomeBuildingId < 0 || sim.GetBuildingById(v.HomeBuildingId) == null;
                    bool isLowMood = v.Happiness < 60f;

                    if (isWorker) countWorkers++;
                    if (isHomeless) countHomeless++;
                    if (isLowMood) countLowMood++;
                    if (isYoungOrElder) countYoungElder++;

                    bool matches = _activeFilter switch
                    {
                        FilterMode.Workers => isWorker,
                        FilterMode.Homeless => isHomeless,
                        FilterMode.LowMood => isLowMood,
                        FilterMode.YoungAndElder => isYoungOrElder,
                        _ => true
                    };
                    if (matches)
                        _filteredBuffer.Add(v);
                }
            }

            _subtitleText.text =
                $"Tổng dân: {countAll}  •  Lao động: {countWorkers}  •  Chưa nhà: {countHomeless}  •  " +
                $"Hạnh phúc TB: {Mathf.RoundToInt(sim.GetAverageHappiness())}%";

            string[] labels =
            {
                $"Tất cả ({countAll})",
                $"Lao động ({countWorkers})",
                $"Chưa nhà ({countHomeless})",
                $"Tâm trạng <60% ({countLowMood})",
                $"Trẻ & Cao tuổi ({countYoungElder})"
            };

            for (int i = 0; i < _filterBtnBgs.Length; i++)
            {
                bool active = (int)_activeFilter == i;
                _filterBtnBgs[i].color = active ? UiStyleFactory.ColButtonActive : UiStyleFactory.ColButton;
                _filterBtnTexts[i].text = labels[i];
            }

            int shown = _filteredBuffer.Count;
            _emptyText.gameObject.SetActive(shown == 0);
            if (shown == 0)
            {
                _emptyText.text = countAll == 0
                    ? "Ngôi làng hiện chưa có cư dân nào."
                    : "Không có cư dân nào phù hợp bộ lọc hiện tại.";
            }

            while (_rowPool.Count < shown)
                _rowPool.Add(CreateRowView());

            for (int i = 0; i < _rowPool.Count; i++)
            {
                var row = _rowPool[i];
                if (i >= shown)
                {
                    row.RootGo.SetActive(false);
                    continue;
                }

                var v = _filteredBuffer[i];
                row.RootGo.SetActive(true);
                row.BoundVillagerId = v.Id;

                bool isSelected = read.SelectedVillagerId == v.Id;
                row.Bg.color = isSelected
                    ? new Color(0.36f, 0.24f, 0.14f, 0.96f)
                    : (i % 2 == 0 ? UiStyleFactory.ColRowEven : UiStyleFactory.ColRowOdd);

                row.NameText.text = v.Name;
                row.NameText.color = isSelected ? UiStyleFactory.ColTextGold : UiStyleFactory.ColTextIvory;

                row.AgeText.text = $"{v.Age}t";
                row.AgeText.color = v.IsChild
                    ? UiStyleFactory.ColTextJade
                    : (v.IsElder ? UiStyleFactory.ColTextGold : UiStyleFactory.ColTextIvory);

                if (v.IsChild && v.Job == JobType.Laborer)
                    row.JobText.text = "Trẻ em";
                else if (v.IsElder && v.Job == JobType.Laborer)
                    row.JobText.text = "Cao tuổi nghỉ hưu";
                else
                    row.JobText.text = ViLocalization.GetJobName(v.Job);

                row.StateText.text = ViLocalization.GetStateName(v.State);

                BuildingInstance home = v.HomeBuildingId >= 0 ? sim.GetBuildingById(v.HomeBuildingId) : null;
                if (home != null)
                {
                    row.HousingText.text = home.Type == BuildingType.TileHouse ? "Nhà Ngói" : "Nhà Tranh";
                    row.HousingText.color = UiStyleFactory.ColTextJade;
                }
                else
                {
                    row.HousingText.text = "Chưa nhà";
                    row.HousingText.color = UiStyleFactory.ColTextAlert;
                }

                int happyPct = Mathf.RoundToInt(v.Happiness);
                row.HappinessText.text = $"{happyPct}%";
                row.HappinessText.color = happyPct >= 65
                    ? UiStyleFactory.ColTextJade
                    : (happyPct >= 45 ? UiStyleFactory.ColTextGold : UiStyleFactory.ColTextAlert);
            }
        }

        private RowView CreateRowView()
        {
            var rowPanel = UiStyleFactory.CreatePanel(
                "VillagerRow",
                _scroll.Content,
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 1f),
                Vector2.zero,
                new Vector2(0f, 36f),
                UiStyleFactory.ColRowEven,
                withBorder: false,
                raycastTarget: true);

            var le = rowPanel.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 36f;
            le.minHeight = 36f;

            var hRow = UiStyleFactory.CreateHorizontalRow(
                "Cols", rowPanel,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(-12f, 0f),
                6f, TextAnchor.MiddleLeft);

            var view = new RowView
            {
                RootGo = rowPanel.gameObject,
                Bg = rowPanel.GetComponent<Image>(),
                NameText = CreateCellText(hRow, "", 156f, 13, FontStyle.Bold, UiStyleFactory.ColTextIvory, TextAnchor.MiddleLeft),
                AgeText = CreateCellText(hRow, "", 42f, 13, FontStyle.Normal, UiStyleFactory.ColTextIvory, TextAnchor.MiddleCenter),
                JobText = CreateCellText(hRow, "", 138f, 12, FontStyle.Normal, UiStyleFactory.ColTextIvory, TextAnchor.MiddleLeft),
                StateText = CreateCellText(hRow, "", 162f, 12, FontStyle.Normal, UiStyleFactory.ColTextMuted, TextAnchor.MiddleLeft),
                HousingText = CreateCellText(hRow, "", 84f, 12, FontStyle.Bold, UiStyleFactory.ColTextJade, TextAnchor.MiddleCenter),
                HappinessText = CreateCellText(hRow, "", 54f, 13, FontStyle.Bold, UiStyleFactory.ColTextJade, TextAnchor.MiddleRight)
            };

            UiStyleFactory.CreateButton(hRow, _font, "Xem", 52f, 26f, UiStyleFactory.ColButton, () =>
            {
                if (view.BoundVillagerId >= 0)
                {
                    _cmd?.SelectAndFocusVillager(view.BoundVillagerId, follow: false);
                    Refresh(_lastRead);
                }
            }, 12);

            UiStyleFactory.CreateButton(hRow, _font, "Theo", 56f, 26f, UiStyleFactory.ColJade, () =>
            {
                if (view.BoundVillagerId >= 0)
                {
                    _cmd?.SelectAndFocusVillager(view.BoundVillagerId, follow: true);
                    _onRequestClose?.Invoke();
                }
            }, 12);

            return view;
        }

        private Text CreateCellText(Transform parent, string text, float width, int fontSize, FontStyle style, Color color, TextAnchor align)
        {
            var txt = UiStyleFactory.CreateText(
                "Cell", parent, _font,
                Vector2.zero, Vector2.zero, new Vector2(0f, 0.5f),
                Vector2.zero, new Vector2(width, 32f),
                text, fontSize, style, color, align);
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Truncate;
            var le = txt.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = width;
            le.preferredHeight = 32f;
            return txt;
        }
    }
}
