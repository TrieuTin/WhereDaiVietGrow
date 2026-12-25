using UnityEngine;
using UnityEngine.UI;
using WhereKingdomsGrow.Core.Model;
using WhereKingdomsGrow.Runtime.Contracts;

namespace WhereKingdomsGrow.Runtime.UI.Widgets
{
    /// <summary>
    /// Floating seasonal event card (Merchant Trade / Đêm hội Sân đình / Đoàn dân di cư)
    /// anchored cleanly below ChecklistWidget on the left with Accept / Decline actions and countdown.
    /// </summary>
    public sealed class EventModalWidget
    {
        private readonly GameObject _rootGo;
        private readonly Text _titleText;
        private readonly Text _descText;

        public EventModalWidget(Transform canvasRoot, Font font, IGameCommandBus cmd)
        {
            var panel = UiStyleFactory.CreatePanel(
                "EventPopup",
                canvasRoot,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(16f, -380f),
                new Vector2(384f, 216f),
                UiStyleFactory.ColWoodPanel,
                withBorder: true);
            _rootGo = panel.gameObject;

            _titleText = UiStyleFactory.CreateText(
                "EvTitle", panel, font,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -12f), new Vector2(-28f, 28f),
                "", 17, FontStyle.Bold, UiStyleFactory.ColTextGold, TextAnchor.MiddleLeft);

            _descText = UiStyleFactory.CreateText(
                "EvDesc", panel, font,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -46f), new Vector2(-28f, -110f),
                "", 14, FontStyle.Normal, UiStyleFactory.ColTextIvory, TextAnchor.UpperLeft);
            _descText.verticalOverflow = VerticalWrapMode.Truncate;

            var row = UiStyleFactory.CreateHorizontalRow(
                "EvBtns", panel,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 14f), new Vector2(-28f, 38f), 12f, TextAnchor.MiddleCenter);

            UiStyleFactory.CreateButton(row, font, "Đồng Ý", 168f, 36f, UiStyleFactory.ColJade, () => cmd?.ResolveActiveEvent(true));
            UiStyleFactory.CreateButton(row, font, "Hẹn Dịp Sau", 168f, 36f, UiStyleFactory.ColButton, () => cmd?.ResolveActiveEvent(false));

            _rootGo.SetActive(false);
        }

        public void Refresh(IGameReadModel read)
        {
            if (read == null || read.Sim == null)
            {
                _rootGo.SetActive(false);
                return;
            }

            VillageEvent ev = read.Sim.ActiveEvent;
            bool show = ev != null && !ev.IsResolved;
            _rootGo.SetActive(show);

            if (show)
            {
                _titleText.text = ev.Title ?? "";
                int secs = Mathf.Max(0, Mathf.CeilToInt(ev.RemainingSeconds));
                _descText.text = $"{ev.Description}\n<color=#FAD98F>(Còn {secs} giây)</color>";
            }
        }
    }
}
