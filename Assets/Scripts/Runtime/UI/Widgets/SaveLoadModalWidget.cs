using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using WhereKingdomsGrow.Core.Localization;
using WhereKingdomsGrow.Runtime.Contracts;

namespace WhereKingdomsGrow.Runtime.UI.Widgets
{
    /// <summary>
    /// P2-8 — Quản Lý 5 Khe Lưu + Auto-Save (Save / Load Slot Manager Modal):
    /// Displays Auto-Save (Slot -1) and 5 Manual Slots (0..4) with village metadata
    /// and Save / Load / Delete actions wired via IGameCommandBus.
    /// </summary>
    public sealed class SaveLoadModalWidget
    {
        private static readonly int[] OrderedSlotIndices = { -1, 0, 1, 2, 3, 4 };

        private sealed class SlotRowView
        {
            public int SlotIndex;
            public Image Bg;
            public Text HeaderText;
            public Text DetailText;
            public Text TimestampText;
            public Button SaveButton;
            public Image SaveBtnBg;
            public Button LoadButton;
            public Image LoadBtnBg;
            public Button DeleteButton;
            public Image DeleteBtnBg;
        }

        private readonly IGameCommandBus _cmd;
        private readonly Func<bool> _isWelcomeOpen;
        private readonly Action _onRequestClose;
        private readonly Action _onLoadedSlot;

        private readonly RectTransform _panelRt;
        private readonly GameObject _rootGo;
        private readonly Text _subtitleText;
        private readonly SlotRowView[] _rows;

        private IGameReadModel _lastRead;

        public bool IsVisible => _rootGo != null && _rootGo.activeSelf;

        public SaveLoadModalWidget(
            Transform canvasRoot,
            Font font,
            IGameCommandBus cmd,
            Func<bool> isWelcomeOpen,
            Action onRequestClose,
            Action onLoadedSlot)
        {
            _cmd = cmd;
            _isWelcomeOpen = isWelcomeOpen;
            _onRequestClose = onRequestClose;
            _onLoadedSlot = onLoadedSlot;

            var frame = UiStyleFactory.CreateModalFrame(
                "SaveLoadModal",
                canvasRoot,
                font,
                new Vector2(820f, 588f),
                "QUẢN LÝ BẢN LƯU LÀNG",
                () => _onRequestClose?.Invoke(),
                yOffset: 22f,
                withSubtitle: true);

            _panelRt = frame.Panel;
            _rootGo = frame.RootGo;
            _subtitleText = frame.SubtitleText;
            UiModalFader.Attach(_rootGo);

            var listCol = UiStyleFactory.CreateVerticalColumn(
                "SaveSlotList", frame.Panel,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -72f), new Vector2(-32f, 504f),
                8f, TextAnchor.UpperCenter, controlChildWidth: true, controlChildHeight: false);

            _rows = new SlotRowView[OrderedSlotIndices.Length];
            for (int i = 0; i < OrderedSlotIndices.Length; i++)
                _rows[i] = CreateSlotRow(listCol, font, OrderedSlotIndices[i]);

            _rootGo.SetActive(false);
        }

        public void BringToFront() => _panelRt?.SetAsLastSibling();

        public void SetVisible(bool visible, IGameReadModel read)
        {
            if (_rootGo == null) return;
            _rootGo.SetActive(visible);
            if (visible)
            {
                BringToFront();
                Refresh(read);
            }
        }

        public void Refresh(IGameReadModel read)
        {
            _lastRead = read;
            if (!IsVisible || read == null) return;

            bool welcomeOpen = _isWelcomeOpen != null && _isWelcomeOpen.Invoke();
            if (welcomeOpen)
            {
                _subtitleText.text = "Chọn một bản lưu bên dưới để tiếp tục xây dựng ngôi làng cổ của bạn.";
            }
            else if (read.Sim != null)
            {
                _subtitleText.text =
                    $"Đang chơi: {read.Sim.VillageName} (Năm {read.Sim.Time.Year} • {ViLocalization.GetSeasonName(read.Sim.Time.CurrentSeason)})  •  " +
                    "Khe Tự Động tự lưu mỗi đầu mùa.";
            }
            else
            {
                _subtitleText.text = "Quản lý Khe Tự Động và 5 Khe Lưu thủ công.";
            }

            IReadOnlyList<SaveSlotInfo> slots = read.GetSaveSlots();

            for (int i = 0; i < _rows.Length; i++)
            {
                var row = _rows[i];
                SaveSlotInfo info = FindSlot(slots, row.SlotIndex);
                bool exists = info != null && info.Exists;
                bool isAuto = row.SlotIndex < 0;

                row.Bg.color = isAuto
                    ? new Color(0.22f, 0.17f, 0.10f, 0.96f)
                    : (i % 2 == 0 ? UiStyleFactory.ColRowEven : UiStyleFactory.ColRowOdd);

                string badge = isAuto ? "<color=#FAD98F>[TỰ ĐỘNG]</color>" : $"<color=#6BD98A>[KHE {row.SlotIndex + 1}]</color>";
                string defaultTitle = isAuto ? "Lưu Tự Động Đầu Mùa" : $"Khe Lưu Thủ Công {row.SlotIndex + 1}";
                string title = (info != null && !string.IsNullOrEmpty(info.SlotName)) ? info.SlotName : defaultTitle;
                row.HeaderText.text = $"{badge}  {title}";

                if (exists)
                {
                    string vName = string.IsNullOrEmpty(info.VillageName) ? "Ngôi Làng Cổ" : info.VillageName;
                    row.DetailText.text =
                        $"<b>{vName}</b>  •  Năm {info.Year} — {ViLocalization.GetSeasonName(info.Season)}  •  {info.Population} cư dân";
                    row.DetailText.color = UiStyleFactory.ColTextIvory;

                    string savedAt = string.IsNullOrEmpty(info.SavedAtText) ? "Không rõ thời gian" : info.SavedAtText;
                    row.TimestampText.text = $"Lưu lúc: {savedAt}";
                    row.TimestampText.color = UiStyleFactory.ColTextMuted;
                }
                else
                {
                    row.DetailText.text = "Khe trống — chưa có dữ liệu lưu";
                    row.DetailText.color = UiStyleFactory.ColTextMuted;
                    row.TimestampText.text = isAuto
                        ? "Tự động tạo khi ngôi làng bước sang mùa mới"
                        : "Nhấn \"Lưu\" để ghi lại trạng thái làng hiện tại vào khe này";
                    row.TimestampText.color = new Color(0.64f, 0.59f, 0.50f, 0.85f);
                }

                if (row.SaveButton != null)
                {
                    bool canSave = !welcomeOpen && read.Sim != null;
                    row.SaveButton.interactable = canSave;
                    row.SaveBtnBg.color = canSave ? UiStyleFactory.ColJade : UiStyleFactory.ColButtonLocked;
                }

                row.LoadButton.interactable = exists;
                row.LoadBtnBg.color = exists ? UiStyleFactory.ColAmberWarm : UiStyleFactory.ColButtonLocked;

                row.DeleteButton.interactable = exists;
                row.DeleteBtnBg.color = exists ? UiStyleFactory.ColButtonActive : UiStyleFactory.ColButtonLocked;
            }
        }

        private SlotRowView CreateSlotRow(Transform parent, Font font, int slotIndex)
        {
            var card = UiStyleFactory.CreatePanel(
                slotIndex < 0 ? "Slot_AutoSave" : $"Slot_{slotIndex + 1}",
                parent,
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 1f),
                Vector2.zero,
                new Vector2(0f, 76f),
                UiStyleFactory.ColRowEven,
                withBorder: true,
                raycastTarget: true);

            var le = card.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 76f;
            le.minHeight = 76f;

            var hRow = UiStyleFactory.CreateHorizontalRow(
                "SlotRow", card,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(-24f, 0f),
                10f, TextAnchor.MiddleLeft);

            // Left info block
            var infoCol = UiStyleFactory.CreateVerticalColumn(
                "InfoCol", hRow,
                Vector2.zero, Vector2.zero, new Vector2(0f, 0.5f),
                Vector2.zero, new Vector2(506f, 64f),
                2f, TextAnchor.MiddleLeft, controlChildWidth: true, controlChildHeight: false);
            var infoLe = infoCol.gameObject.AddComponent<LayoutElement>();
            infoLe.preferredWidth = 506f;
            infoLe.preferredHeight = 64f;

            var hdrTxt = CreateLine(infoCol, font, 22f, 14, FontStyle.Bold, UiStyleFactory.ColTextGold);
            var detTxt = CreateLine(infoCol, font, 21f, 13, FontStyle.Normal, UiStyleFactory.ColTextIvory);
            var timeTxt = CreateLine(infoCol, font, 17f, 11, FontStyle.Italic, UiStyleFactory.ColTextMuted);

            var view = new SlotRowView
            {
                SlotIndex = slotIndex,
                Bg = card.GetComponent<Image>(),
                HeaderText = hdrTxt,
                DetailText = detTxt,
                TimestampText = timeTxt
            };

            if (slotIndex >= 0)
            {
                var saveBtn = UiStyleFactory.CreateButton(hRow, font, "Lưu", 72f, 36f, UiStyleFactory.ColJade, () =>
                {
                    _cmd?.SaveToSlot(slotIndex, null);
                    Refresh(_lastRead);
                }, 13);
                view.SaveButton = saveBtn;
                view.SaveBtnBg = saveBtn.GetComponent<Image>();
            }
            else
            {
                // Spacer matching Save button width so Load/Delete columns stay perfectly aligned
                var spacer = new GameObject("AutoSpacer");
                spacer.transform.SetParent(hRow, false);
                var spRt = spacer.AddComponent<RectTransform>();
                spRt.sizeDelta = new Vector2(72f, 36f);
                var spLe = spacer.AddComponent<LayoutElement>();
                spLe.preferredWidth = 72f;
                spLe.preferredHeight = 36f;
            }

            var loadBtn = UiStyleFactory.CreateButton(hRow, font, "Tải", 72f, 36f, UiStyleFactory.ColAmberWarm, () =>
            {
                if (_cmd != null && _cmd.LoadFromSlot(slotIndex))
                {
                    _onRequestClose?.Invoke();
                    _onLoadedSlot?.Invoke();
                }
            }, 13);
            view.LoadButton = loadBtn;
            view.LoadBtnBg = loadBtn.GetComponent<Image>();

            var delBtn = UiStyleFactory.CreateButton(hRow, font, "Xóa", 68f, 36f, UiStyleFactory.ColButtonActive, () =>
            {
                _cmd?.DeleteSaveSlot(slotIndex);
                Refresh(_lastRead);
            }, 13);
            view.DeleteButton = delBtn;
            view.DeleteBtnBg = delBtn.GetComponent<Image>();

            return view;
        }

        private static Text CreateLine(Transform parent, Font font, float height, int fontSize, FontStyle style, Color color)
        {
            var txt = UiStyleFactory.CreateText(
                "Line", parent, font,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                Vector2.zero, new Vector2(0f, height),
                "", fontSize, style, color, TextAnchor.MiddleLeft);
            var le = txt.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            return txt;
        }

        private static SaveSlotInfo FindSlot(IReadOnlyList<SaveSlotInfo> slots, int slotIndex)
        {
            if (slots == null) return null;
            for (int i = 0; i < slots.Count; i++)
            {
                if (slots[i] != null && slots[i].SlotIndex == slotIndex)
                    return slots[i];
            }
            return null;
        }
    }
}
