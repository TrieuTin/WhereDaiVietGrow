using System;
using UnityEngine;
using UnityEngine.UI;
using WhereKingdomsGrow.Core.Localization;
using WhereKingdomsGrow.Core.Model;
using WhereKingdomsGrow.Runtime.Contracts;

namespace WhereKingdomsGrow.Runtime.UI.Widgets
{
    /// <summary>
    /// P2-7 — Thống Kê Kinh Tế 4 Mùa (Seasonal Economy & Winter Readiness Dashboard):
    /// Displays a comparative diverging horizontal bar chart and table of Current Season (Thu / Chi / Cân đối)
    /// vs Last Season across 11 key survival & craft resources, plus a Winter Readiness alert banner.
    /// </summary>
    public sealed class EconomyStatsWidget
    {
        private static readonly ResourceType[] TrackedResources =
        {
            ResourceType.RawFood,
            ResourceType.Paddy,
            ResourceType.Rice,
            ResourceType.Meal,
            ResourceType.Firewood,
            ResourceType.Log,
            ResourceType.Plank,
            ResourceType.Bamboo,
            ResourceType.Stone,
            ResourceType.Tools,
            ResourceType.Coat
        };

        private sealed class StatRowView
        {
            public ResourceType Type;
            public Text StockText;
            public Text CurrentIoText;
            public RectTransform BarFillRt;
            public Image BarFillImg;
            public Text CurrentNetText;
            public Text LastSeasonText;
        }

        private readonly GameObject _rootGo;
        private readonly Text _subtitleText;
        private readonly Image _alertBg;
        private readonly Text _alertText;
        private readonly StatRowView[] _rows;

        public bool IsVisible => _rootGo != null && _rootGo.activeSelf;

        public EconomyStatsWidget(Transform canvasRoot, Font font, Action onRequestClose)
        {
            var frame = UiStyleFactory.CreateModalFrame(
                "EconomyStatsModal",
                canvasRoot,
                font,
                new Vector2(860f, 610f),
                "THỐNG KÊ KINH TẾ 4 MÙA",
                () => onRequestClose?.Invoke(),
                yOffset: 22f,
                withSubtitle: true);

            _rootGo = frame.RootGo;
            _subtitleText = frame.SubtitleText;
            UiModalFader.Attach(_rootGo);

            // Winter readiness & survival trend banner
            var alertPanel = UiStyleFactory.CreatePanel(
                "WinterReadinessBanner", frame.Panel,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -68f), new Vector2(-32f, 48f),
                UiStyleFactory.ColWoodDark, withBorder: true, raycastTarget: false);
            _alertBg = alertPanel.GetComponent<Image>();

            _alertText = UiStyleFactory.CreateText(
                "AlertText", alertPanel, font,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(-24f, -6f),
                "", 13, FontStyle.Bold, UiStyleFactory.ColTextJade, TextAnchor.MiddleLeft);
            _alertText.verticalOverflow = VerticalWrapMode.Truncate;

            // Column headers
            var headerBar = UiStyleFactory.CreatePanel(
                "StatsColHeader", frame.Panel,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -122f), new Vector2(-32f, 26f),
                UiStyleFactory.ColWoodDark, withBorder: false, raycastTarget: false);

            var hdrCols = UiStyleFactory.CreateHorizontalRow(
                "Cols", headerBar,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(-20f, 0f),
                8f, TextAnchor.MiddleLeft);

            CreateCell(hdrCols, font, "Tài nguyên", 132f, 12, FontStyle.Bold, UiStyleFactory.ColTextGold, TextAnchor.MiddleLeft);
            CreateCell(hdrCols, font, "Kho", 54f, 12, FontStyle.Bold, UiStyleFactory.ColTextGold, TextAnchor.MiddleRight);
            CreateCell(hdrCols, font, "Mùa Này (Thu/Chi)", 128f, 12, FontStyle.Bold, UiStyleFactory.ColTextGold, TextAnchor.MiddleCenter);
            CreateCell(hdrCols, font, "Biểu đồ Cân đối (- / +)", 182f, 12, FontStyle.Bold, UiStyleFactory.ColTextGold, TextAnchor.MiddleCenter);
            CreateCell(hdrCols, font, "Ròng", 54f, 12, FontStyle.Bold, UiStyleFactory.ColTextGold, TextAnchor.MiddleRight);
            CreateCell(hdrCols, font, "Mùa Trước (Thu/Chi/Ròng)", 200f, 12, FontStyle.Bold, UiStyleFactory.ColTextGold, TextAnchor.MiddleRight);

            // 11 fixed rows for key survival & craft resources (11*35 + 10*3 = 415px -> bottom at -567px)
            var listCol = UiStyleFactory.CreateVerticalColumn(
                "ResourceRows", frame.Panel,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -152f), new Vector2(-32f, 420f),
                3f, TextAnchor.UpperCenter, controlChildWidth: true, controlChildHeight: false);

            _rows = new StatRowView[TrackedResources.Length];
            for (int i = 0; i < TrackedResources.Length; i++)
                _rows[i] = CreateStatRow(listCol, font, TrackedResources[i], i);

            // Single-line legend footer cleanly anchored above bottom frame border
            var legendText = UiStyleFactory.CreateText(
                "StatsLegend", frame.Panel, font,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 10f), new Vector2(-32f, 22f),
                "<color=#6BD98A>■ Xanh ngọc: Thặng dư (+)</color>  •  " +
                "<color=#FA9E57>■ Hổ phách: Thâm hụt (-)</color>  •  " +
                "Tự tổng kết sang cột Mùa Trước mỗi khi chuyển mùa.",
                12, FontStyle.Italic, UiStyleFactory.ColTextMuted, TextAnchor.MiddleCenter);
            legendText.verticalOverflow = VerticalWrapMode.Truncate;

            _rootGo.SetActive(false);
        }

        public void SetVisible(bool visible, IGameReadModel read)
        {
            if (_rootGo == null) return;
            _rootGo.SetActive(visible);
            if (visible) Refresh(read);
        }

        public void Refresh(IGameReadModel read)
        {
            if (!IsVisible || read == null || read.Sim == null) return;

            var sim = read.Sim;
            var stats = sim.Stats;
            if (stats == null || sim.Inventory == null)
            {
                _alertBg.color = UiStyleFactory.ColWoodDark;
                _alertText.color = UiStyleFactory.ColTextMuted;
                _alertText.text = "Chưa có dữ liệu thống kê kinh tế.";
                return;
            }

            int pop = sim.Villagers != null ? sim.Villagers.Count : 0;
            if (sim.Time != null)
            {
                _subtitleText.text =
                    $"Năm {sim.Time.Year}  •  {ViLocalization.GetSeasonName(sim.Time.CurrentSeason)} (Ngày {sim.Time.DayOfSeason})  •  " +
                    $"Dân số: {pop}  •  Kho: {sim.Inventory.TotalItems}/{sim.Inventory.StorageCapacity}";
            }

            // Determine max magnitude across tracked resources so the diverging bars scale cleanly
            int maxAbsNet = 8;
            for (int i = 0; i < _rows.Length; i++)
            {
                int absNet = Mathf.Abs(stats.GetNetCurrentSeason(_rows[i].Type));
                if (absNet > maxAbsNet) maxAbsNet = absNet;
            }

            for (int i = 0; i < _rows.Length; i++)
            {
                var row = _rows[i];
                ResourceType type = row.Type;

                int stock = sim.Inventory.Get(type);
                int curProd = stats.GetCurrentProduced(type);
                int curCons = stats.GetCurrentConsumed(type);
                int curNet = stats.GetNetCurrentSeason(type);

                int lastProd = stats.GetLastProduced(type);
                int lastCons = stats.GetLastConsumed(type);
                int lastNet = lastProd - lastCons;

                row.StockText.text = stock.ToString();
                row.CurrentIoText.text = $"<color=#6BD98A>+{curProd}</color> / <color=#FA9E57>-{curCons}</color>";

                // Diverging bar centered at x = 0.5
                float ratio = Mathf.Clamp01(Mathf.Abs(curNet) / (float)maxAbsNet) * 0.5f;
                if (curNet > 0)
                {
                    row.BarFillRt.anchorMin = new Vector2(0.5f, 0f);
                    row.BarFillRt.anchorMax = new Vector2(0.5f + ratio, 1f);
                    row.BarFillImg.color = UiStyleFactory.ColJadeBright;
                    row.CurrentNetText.text = $"+{curNet}";
                    row.CurrentNetText.color = UiStyleFactory.ColTextJade;
                }
                else if (curNet < 0)
                {
                    row.BarFillRt.anchorMin = new Vector2(0.5f - ratio, 0f);
                    row.BarFillRt.anchorMax = new Vector2(0.5f, 1f);
                    row.BarFillImg.color = UiStyleFactory.ColAmberAlert;
                    row.CurrentNetText.text = curNet.ToString();
                    row.CurrentNetText.color = UiStyleFactory.ColTextAlert;
                }
                else
                {
                    row.BarFillRt.anchorMin = new Vector2(0.5f, 0f);
                    row.BarFillRt.anchorMax = new Vector2(0.5f, 1f);
                    row.CurrentNetText.text = "0";
                    row.CurrentNetText.color = UiStyleFactory.ColTextMuted;
                }

                string lastNetColor = lastNet > 0 ? "#6BD98A" : (lastNet < 0 ? "#FA9E57" : "#C7B89E");
                row.LastSeasonText.text =
                    $"+{lastProd} / -{lastCons}  (<color={lastNetColor}><b>{FormatSigned(lastNet)}</b></color>)";
            }

            // Winter Readiness Warning Banner
            int firewoodNet = stats.GetNetCurrentSeason(ResourceType.Firewood);
            int foodNet =
                stats.GetNetCurrentSeason(ResourceType.RawFood) +
                stats.GetNetCurrentSeason(ResourceType.Paddy) +
                stats.GetNetCurrentSeason(ResourceType.Rice) +
                stats.GetNetCurrentSeason(ResourceType.Meal);

            int curFirewood = sim.Inventory.Get(ResourceType.Firewood);
            int curFood = sim.Inventory.TotalFood;

            bool firewoodRisk = firewoodNet < 0 || curFirewood < Mathf.Max(10, pop * 2);
            bool foodRisk = foodNet < 0 || curFood < Mathf.Max(15, pop * 2);

            if (firewoodRisk && foodRisk)
            {
                _alertBg.color = UiStyleFactory.ColWarningBg;
                _alertText.color = UiStyleFactory.ColTextAlert;
                _alertText.text =
                    $"⚠ Cảnh báo Mùa Đông: Củi sưởi ({FormatSigned(firewoodNet)}, kho {curFirewood}) và Lương thực ({FormatSigned(foodNet)}, kho {curFood}) đang thiếu hụt! Hãy bổ sung Sân Bổ Củi & Ruộng/Bến Cá.";
            }
            else if (firewoodRisk)
            {
                _alertBg.color = UiStyleFactory.ColWarningBg;
                _alertText.color = UiStyleFactory.ColTextAlert;
                _alertText.text =
                    $"⚠ Cảnh báo Củi Mùa Đông: Củi sưởi đang thấp (kho {curFirewood}, {FormatSigned(firewoodNet)} mùa này). Hãy tăng nhân công Sân Bổ Củi & Trại Gỗ!";
            }
            else if (foodRisk)
            {
                _alertBg.color = UiStyleFactory.ColWarningBg;
                _alertText.color = UiStyleFactory.ColTextAlert;
                _alertText.text =
                    $"⚠ Cảnh báo Lương Thực: Dự trữ thực phẩm đang thấp (kho ăn {curFood}, {FormatSigned(foodNet)} mùa này). Hãy mở rộng Ruộng Lúa, Bến Cá hoặc Lều Hái Lượm!";
            }
            else
            {
                _alertBg.color = new Color(0.14f, 0.24f, 0.16f, 0.94f);
                _alertText.color = UiStyleFactory.ColTextJade;
                _alertText.text =
                    $"✓ Dự trữ Mùa Đông an toàn: Lương thực kho {curFood} ({FormatSigned(foodNet)} mùa này)  •  Củi sưởi kho {curFirewood} ({FormatSigned(firewoodNet)} mùa này)";
            }
        }

        private StatRowView CreateStatRow(Transform parent, Font font, ResourceType type, int index)
        {
            var rowRt = UiStyleFactory.CreatePanel(
                "StatRow_" + type,
                parent,
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 1f),
                Vector2.zero,
                new Vector2(0f, 35f),
                index % 2 == 0 ? UiStyleFactory.ColRowEven : UiStyleFactory.ColRowOdd,
                withBorder: false,
                raycastTarget: false);

            var le = rowRt.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 35f;
            le.minHeight = 35f;

            var hRow = UiStyleFactory.CreateHorizontalRow(
                "Cols", rowRt,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(-20f, 0f),
                8f, TextAnchor.MiddleLeft);

            CreateCell(hRow, font, ViLocalization.GetResourceName(type), 132f, 13, FontStyle.Bold, UiStyleFactory.ColTextIvory, TextAnchor.MiddleLeft);
            var stockTxt = CreateCell(hRow, font, "0", 54f, 13, FontStyle.Bold, UiStyleFactory.ColTextGold, TextAnchor.MiddleRight);
            var curIoTxt = CreateCell(hRow, font, "+0 / -0", 128f, 13, FontStyle.Normal, UiStyleFactory.ColTextIvory, TextAnchor.MiddleCenter);

            // Diverging center-zero bar track
            var trackRt = UiStyleFactory.CreatePanel(
                "BarTrack", hRow,
                Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(182f, 14f),
                UiStyleFactory.ColBarTrack, withBorder: false, raycastTarget: false);
            var trackLe = trackRt.gameObject.AddComponent<LayoutElement>();
            trackLe.preferredWidth = 182f;
            trackLe.preferredHeight = 14f;

            var fillRt = UiStyleFactory.CreatePanel(
                "BarFill", trackRt,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero,
                UiStyleFactory.ColJadeBright, withBorder: false, raycastTarget: false);
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;

            // Center 0-axis tick mark
            UiStyleFactory.CreatePanel(
                "ZeroAxis", trackRt,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(2f, 4f),
                UiStyleFactory.ColBorderGold, withBorder: false, raycastTarget: false);

            var curNetTxt = CreateCell(hRow, font, "0", 54f, 13, FontStyle.Bold, UiStyleFactory.ColTextMuted, TextAnchor.MiddleRight);
            var lastSeasonTxt = CreateCell(hRow, font, "+0 / -0 (0)", 200f, 12, FontStyle.Normal, UiStyleFactory.ColTextMuted, TextAnchor.MiddleRight);

            return new StatRowView
            {
                Type = type,
                StockText = stockTxt,
                CurrentIoText = curIoTxt,
                BarFillRt = fillRt,
                BarFillImg = fillRt.GetComponent<Image>(),
                CurrentNetText = curNetTxt,
                LastSeasonText = lastSeasonTxt
            };
        }

        private static Text CreateCell(Transform parent, Font font, string text, float width, int fontSize, FontStyle style, Color color, TextAnchor align)
        {
            var txt = UiStyleFactory.CreateText(
                "Cell", parent, font,
                Vector2.zero, Vector2.zero, new Vector2(0f, 0.5f),
                Vector2.zero, new Vector2(width, 28f),
                text, fontSize, style, color, align);
            var le = txt.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = width;
            le.preferredHeight = 28f;
            return txt;
        }

        private static string FormatSigned(int value)
        {
            return value > 0 ? $"+{value}" : value.ToString();
        }
    }
}
