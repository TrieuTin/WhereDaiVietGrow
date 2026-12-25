using UnityEngine;
using UnityEngine.UI;
using WhereKingdomsGrow.Core.Model;
using WhereKingdomsGrow.Runtime.Contracts;

namespace WhereKingdomsGrow.Runtime.UI.Widgets
{
    /// <summary>
    /// Collapsible 5-step cozy starter checklist anchored top-left below the TopBar and above the EventModal.
    /// Evaluates pioneer progress live from IGameReadModel.Sim without coupling to Core internals.
    /// </summary>
    public sealed class ChecklistWidget
    {
        private const float PanelWidth = 384f;
        private const float ExpandedHeight = 258f;
        private const float CollapsedHeight = 42f;

        private readonly RectTransform _panelRt;
        private readonly GameObject _bodyGo;
        private readonly Text _headerText;
        private readonly Text _toggleBtnText;
        private readonly Text[] _stepTexts = new Text[5];
        private readonly Text _completeNoteText;

        private bool _isCollapsed;

        public ChecklistWidget(Transform canvasRoot, Font font)
        {
            _panelRt = UiStyleFactory.CreatePanel(
                "StarterChecklist",
                canvasRoot,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(16f, -110f),
                new Vector2(PanelWidth, ExpandedHeight),
                UiStyleFactory.ColWoodPanel,
                withBorder: true);

            // Header bar with title and collapse toggle button
            _headerText = UiStyleFactory.CreateText(
                "ChecklistHeader", _panelRt, font,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(12f, -6f), new Vector2(-144f, 30f),
                "Khởi Đầu Khai Hoang (0/5)", 13, FontStyle.Bold, UiStyleFactory.ColTextGold, TextAnchor.MiddleLeft);

            var toggleBtn = UiStyleFactory.CreateButton(
                _panelRt, font, "Ẩn Hướng Dẫn", 124f, 26f, UiStyleFactory.ColButton, ToggleCollapse, 12);
            var toggleRt = toggleBtn.GetComponent<RectTransform>();
            toggleRt.anchorMin = new Vector2(1f, 1f);
            toggleRt.anchorMax = new Vector2(1f, 1f);
            toggleRt.pivot = new Vector2(1f, 1f);
            toggleRt.anchoredPosition = new Vector2(-10f, -8f);
            _toggleBtnText = toggleBtn.GetComponentInChildren<Text>();

            // Body column with divider + 5 steps + cozy completion line
            var bodyRt = UiStyleFactory.CreateVerticalColumn(
                "ChecklistBody", _panelRt,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -40f), new Vector2(-24f, -48f),
                5f, TextAnchor.UpperLeft, controlChildWidth: true, controlChildHeight: false);
            _bodyGo = bodyRt.gameObject;

            UiStyleFactory.CreateDivider(bodyRt, 1.5f);

            for (int i = 0; i < _stepTexts.Length; i++)
            {
                var stepTxt = UiStyleFactory.CreateText(
                    $"Step_{i + 1}", bodyRt, font,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                    Vector2.zero, new Vector2(0f, 28f),
                    "", 13, FontStyle.Normal, UiStyleFactory.ColTextIvory, TextAnchor.MiddleLeft);
                var le = stepTxt.gameObject.AddComponent<LayoutElement>();
                le.preferredHeight = 28f;
                _stepTexts[i] = stepTxt;
            }

            _completeNoteText = UiStyleFactory.CreateText(
                "CompleteNote", bodyRt, font,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                Vector2.zero, new Vector2(0f, 22f),
                "Làng cổ đã vững nền móng — chúc bạn xây dựng thư giãn!",
                12, FontStyle.Italic, UiStyleFactory.ColTextGold, TextAnchor.MiddleLeft);
            var noteLe = _completeNoteText.gameObject.AddComponent<LayoutElement>();
            noteLe.preferredHeight = 22f;
            _completeNoteText.gameObject.SetActive(false);
        }

        public void Refresh(IGameReadModel read)
        {
            if (read == null || read.Sim == null) return;
            var sim = read.Sim;

            int constructedHousing = 0;
            bool hasWoodcutter = false;
            bool hasFoodSource = false;
            bool hasRicePaddy = false;
            bool hasCommunalHouse = false;

            if (sim.Buildings != null)
            {
                for (int i = 0; i < sim.Buildings.Count; i++)
                {
                    var b = sim.Buildings[i];
                    if (b == null || !b.IsConstructed || b.Definition == null) continue;

                    if (b.Definition.HousingCapacity > 0) constructedHousing++;
                    if (b.Type == BuildingType.WoodcutterCamp) hasWoodcutter = true;
                    if (b.Type == BuildingType.FishingDock || b.Type == BuildingType.ForagerHut) hasFoodSource = true;
                    if (b.Type == BuildingType.RicePaddy) hasRicePaddy = true;
                    if (b.Type == BuildingType.CommunalHouse) hasCommunalHouse = true;
                }
            }

            bool step1 = constructedHousing >= 2;
            bool step2 = hasWoodcutter;
            bool step3 = hasFoodSource;
            bool step4 = (int)sim.CurrentTier >= (int)VillageTier.SmallHamlet && hasRicePaddy;
            bool step5 = (int)sim.CurrentTier >= (int)VillageTier.AncientVillage && hasCommunalHouse;

            bool[] done = { step1, step2, step3, step4, step5 };
            string[] labels =
            {
                step1 ? "Dựng thêm Nhà Tranh (≥ 2 nhà ở)" : $"Dựng thêm Nhà Tranh ({constructedHousing}/2 nhà ở)",
                "Mở Trại Đốn Gỗ & Tre",
                "Đảm bảo nguồn ăn (Đánh Cá / Hái Lượm)",
                "Lên Xóm Nhỏ & gieo Ruộng Lúa Nước",
                "Lên Làng Cổ & dựng Đình Làng"
            };

            int completed = 0;
            for (int i = 0; i < done.Length; i++)
            {
                if (done[i]) completed++;
                _stepTexts[i].text = FormatStep(done[i], labels[i]);
            }

            _headerText.text = completed == 5
                ? "Khởi Đầu Khai Hoang (5/5 ✓)"
                : $"Khởi Đầu Khai Hoang ({completed}/5)";
            _headerText.color = completed == 5 ? UiStyleFactory.ColTextJade : UiStyleFactory.ColTextGold;
            _completeNoteText.gameObject.SetActive(completed == 5);
        }

        private void ToggleCollapse()
        {
            _isCollapsed = !_isCollapsed;
            _bodyGo.SetActive(!_isCollapsed);
            _panelRt.sizeDelta = new Vector2(PanelWidth, _isCollapsed ? CollapsedHeight : ExpandedHeight);
            _toggleBtnText.text = _isCollapsed ? "Hiện Hướng Dẫn" : "Ẩn Hướng Dẫn";
        }

        private static string FormatStep(bool completed, string text)
        {
            return completed
                ? $"<color=#6BD98A><b>[✓]</b></color> <color=#B8C8B0>{text}</color>"
                : $"<color=#F5EFE0><b>[ ]</b></color> {text}";
        }
    }
}
