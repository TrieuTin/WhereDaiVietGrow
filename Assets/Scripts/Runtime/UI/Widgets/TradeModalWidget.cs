using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using WhereKingdomsGrow.Core.Localization;
using WhereKingdomsGrow.Core.Model;
using WhereKingdomsGrow.Core.Systems;
using WhereKingdomsGrow.Runtime.Contracts;

namespace WhereKingdomsGrow.Runtime.UI.Widgets
{
    /// <summary>
    /// P2-7 — Bảng Chợ Phiên & Thương Thuyền (River Merchant & Market Trade Modal):
    /// Displays merchant boat docking timer / arrival countdown, missing dock/market build hints,
    /// and interactive resource exchange offers executing via IGameCommandBus.ExecuteTradeOffer.
    /// </summary>
    public sealed class TradeModalWidget
    {
        private sealed class OfferRowView
        {
            public GameObject RootGo;
            public Image Bg;
            public Text GiveText;
            public Text ReceiveText;
            public Text StockText;
            public Button TradeButton;
            public Image TradeBtnBg;
            public Text TradeBtnText;
            public int OfferIndex = -1;
        }

        private readonly IGameCommandBus _cmd;
        private readonly Font _font;
        private readonly GameObject _rootGo;
        private readonly Text _subtitleText;
        private readonly Image _statusBg;
        private readonly Text _statusTitleText;
        private readonly Text _statusHintText;
        private readonly ScrollViewRefs _scroll;
        private readonly Text _emptyText;

        private readonly List<OfferRowView> _rowPool = new List<OfferRowView>();
        private IGameReadModel _lastRead;

        public bool IsVisible => _rootGo != null && _rootGo.activeSelf;

        public TradeModalWidget(Transform canvasRoot, Font font, IGameCommandBus cmd, Action onRequestClose)
        {
            _cmd = cmd;
            _font = font;

            var frame = UiStyleFactory.CreateModalFrame(
                "TradeModal",
                canvasRoot,
                font,
                new Vector2(760f, 540f),
                "CHỢ PHIÊN & THƯƠNG THUYỀN",
                () => onRequestClose?.Invoke(),
                yOffset: 22f,
                withSubtitle: true);

            _rootGo = frame.RootGo;
            _subtitleText = frame.SubtitleText;
            UiModalFader.Attach(_rootGo);

            // Boat status banner card
            var statusCard = UiStyleFactory.CreatePanel(
                "BoatStatusCard", frame.Panel,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -72f), new Vector2(-32f, 74f),
                UiStyleFactory.ColWoodDark, withBorder: true, raycastTarget: false);
            _statusBg = statusCard.GetComponent<Image>();

            _statusTitleText = UiStyleFactory.CreateText(
                "StatusTitle", statusCard, font,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(14f, -8f), new Vector2(-28f, 26f),
                "", 15, FontStyle.Bold, UiStyleFactory.ColTextGold, TextAnchor.MiddleLeft);

            _statusHintText = UiStyleFactory.CreateText(
                "StatusHint", statusCard, font,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
                new Vector2(14f, 8f), new Vector2(-28f, 28f),
                "", 13, FontStyle.Normal, UiStyleFactory.ColTextIvory, TextAnchor.MiddleLeft);

            // Offers scroll list
            _scroll = UiStyleFactory.CreateScrollView(
                "OffersScroll", frame.Panel,
                Vector2.zero, Vector2.one,
                new Vector2(16f, 16f), new Vector2(-16f, -156f),
                itemSpacing: 8f, pad: 8);

            _emptyText = UiStyleFactory.CreateText(
                "EmptyOffers", _scroll.Root, font,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(-40f, -32f),
                "Hiện chưa có chuyến hàng nào. Khi Thương Thuyền cập bến, các đơn trao đổi sẽ hiện tại đây.",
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
            if (sim.Inventory != null)
            {
                _subtitleText.text =
                    $"Kho làng: {sim.Inventory.TotalItems}/{sim.Inventory.StorageCapacity}  •  " +
                    $"Gạo: {sim.Inventory.Get(ResourceType.Rice)} • Gỗ: {sim.Inventory.Get(ResourceType.Log)} • " +
                    $"Đá: {sim.Inventory.Get(ResourceType.Stone)} • Nông cụ: {sim.Inventory.Get(ResourceType.Tools)}";
            }

            var trade = sim.Trade;
            if (trade == null)
            {
                _statusBg.color = UiStyleFactory.ColWoodDark;
                _statusTitleText.color = UiStyleFactory.ColTextMuted;
                _statusTitleText.text = "Hệ thống giao thương chưa sẵn sàng.";
                _statusHintText.text = "Hãy thử mở lại bảng Chợ Phiên sau khi ngôi làng khởi tạo xong.";
                _emptyText.gameObject.SetActive(true);
                for (int i = 0; i < _rowPool.Count; i++)
                    _rowPool[i].RootGo.SetActive(false);
                return;
            }

            bool hasDockOrMarket = HasTradeStructure(sim);

            if (trade.IsMerchantBoatDocked)
            {
                int secLeft = Mathf.Max(0, Mathf.CeilToInt(trade.BoatTimeRemaining));
                _statusBg.color = new Color(0.20f, 0.28f, 0.16f, 0.95f);
                _statusTitleText.color = UiStyleFactory.ColTextGold;
                _statusTitleText.text = $"★ Thương Thuyền đang cập bến — còn {secLeft} giây trước khi nhổ neo!";
                _statusHintText.text = "Chọn nút \"Trao Đổi\" ở các đơn hàng bên dưới để mua/bán trực tiếp qua Kho Làng.";
            }
            else if (hasDockOrMarket)
            {
                int nextSec = Mathf.Max(0, Mathf.CeilToInt(trade.NextBoatCountdown));
                _statusBg.color = UiStyleFactory.ColWoodDark;
                _statusTitleText.color = UiStyleFactory.ColTextGold;
                _statusTitleText.text = $"Thương Thuyền đang trên đường tới — dự kiến còn {nextSec} giây";
                _statusHintText.text = "Bến giao thương đã sẵn sàng đón thuyền buôn mang theo Nông cụ, Áo ấm, Gạo và vật liệu quý.";
            }
            else
            {
                _statusBg.color = UiStyleFactory.ColWarningBg;
                _statusTitleText.color = UiStyleFactory.ColTextAlert;
                _statusTitleText.text = "Chưa có Bến Thương Thuyền hoặc Chợ Phiên!";
                _statusHintText.text = "Hãy xây \"Bến Thương Thuyền\" (ven sông) hoặc \"Chợ Phiên\" (cấp Trấn Thị) để mở giao thương định kỳ.";
            }

            var offers = trade.CurrentOffers;
            int count = (trade.IsMerchantBoatDocked && offers != null) ? offers.Count : 0;
            _emptyText.gameObject.SetActive(count == 0);
            if (count == 0)
            {
                _emptyText.text = hasDockOrMarket
                    ? "Thương Thuyền chưa cập bến — hãy chờ chuyến thuyền tiếp theo ghé làng!"
                    : "Xây dựng Bến Thương Thuyền hoặc Chợ Phiên để các thương lái ghé thăm và mở đơn trao đổi.";
            }

            while (_rowPool.Count < count)
                _rowPool.Add(CreateOfferRow());

            for (int i = 0; i < _rowPool.Count; i++)
            {
                var row = _rowPool[i];
                if (i >= count)
                {
                    row.RootGo.SetActive(false);
                    continue;
                }

                var offer = offers[i];
                if (offer == null)
                {
                    row.RootGo.SetActive(false);
                    continue;
                }

                row.RootGo.SetActive(true);
                row.OfferIndex = i;
                row.Bg.color = i % 2 == 0 ? UiStyleFactory.ColRowEven : UiStyleFactory.ColRowOdd;

                int haveGive = sim.Inventory != null ? sim.Inventory.Get(offer.GiveType) : 0;
                bool hasEnough = haveGive >= offer.GiveAmount;
                bool hasStock = offer.RemainingTrades > 0;
                bool canExecute = trade.IsMerchantBoatDocked && hasEnough && hasStock;

                string giveName = ViLocalization.GetResourceName(offer.GiveType);
                string recvName = ViLocalization.GetResourceName(offer.ReceiveType);
                string stockHex = hasEnough ? "#6BD98A" : "#FA9E57";

                row.GiveText.text =
                    $"<color=#F5EFE0>Đưa ra: <b>{offer.GiveAmount} {giveName}</b></color>\n" +
                    $"<size=11><color={stockHex}>Trong kho hiện có: {haveGive}</color></size>";

                row.ReceiveText.text =
                    $"<color=#FAD98F>Nhận về: <b>{offer.ReceiveAmount} {recvName}</b></color>";

                row.StockText.text = hasStock
                    ? $"Còn {offer.RemainingTrades}/{offer.MaxTrades} lượt"
                    : "Đã hết hàng";
                row.StockText.color = hasStock ? UiStyleFactory.ColTextIvory : UiStyleFactory.ColTextMuted;

                row.TradeButton.interactable = canExecute;
                row.TradeBtnBg.color = canExecute
                    ? UiStyleFactory.ColJade
                    : UiStyleFactory.ColButtonLocked;
                row.TradeBtnText.text = !hasStock
                    ? "Hết lượt"
                    : (hasEnough ? "Trao Đổi" : "Thiếu hàng");
            }
        }

        private OfferRowView CreateOfferRow()
        {
            var card = UiStyleFactory.CreatePanel(
                "TradeOfferRow",
                _scroll.Content,
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 1f),
                Vector2.zero,
                new Vector2(0f, 64f),
                UiStyleFactory.ColRowEven,
                withBorder: true,
                raycastTarget: true);

            var le = card.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 64f;
            le.minHeight = 64f;

            var hRow = UiStyleFactory.CreateHorizontalRow(
                "OfferCols", card,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(-16f, 0f),
                8f, TextAnchor.MiddleLeft);

            var giveTxt = CreateColText(hRow, 212f, 52f, 13, FontStyle.Normal, UiStyleFactory.ColTextIvory, TextAnchor.MiddleLeft);
            CreateColText(hRow, 32f, 36f, 20, FontStyle.Bold, UiStyleFactory.ColTextGold, TextAnchor.MiddleCenter).text = "→";
            var recvTxt = CreateColText(hRow, 192f, 52f, 13, FontStyle.Normal, UiStyleFactory.ColTextGold, TextAnchor.MiddleLeft);
            var stockTxt = CreateColText(hRow, 108f, 36f, 12, FontStyle.Bold, UiStyleFactory.ColTextIvory, TextAnchor.MiddleCenter);

            var view = new OfferRowView
            {
                RootGo = card.gameObject,
                Bg = card.GetComponent<Image>(),
                GiveText = giveTxt,
                ReceiveText = recvTxt,
                StockText = stockTxt
            };

            var btn = UiStyleFactory.CreateButton(hRow, _font, "Trao Đổi", 104f, 36f, UiStyleFactory.ColJade, () =>
            {
                if (view.OfferIndex >= 0 && _cmd != null)
                {
                    _cmd.ExecuteTradeOffer(view.OfferIndex);
                    Refresh(_lastRead);
                }
            }, 13);
            view.TradeButton = btn;
            view.TradeBtnBg = btn.GetComponent<Image>();
            view.TradeBtnText = btn.GetComponentInChildren<Text>();

            return view;
        }

        private Text CreateColText(Transform parent, float width, float height, int fontSize, FontStyle style, Color color, TextAnchor align)
        {
            var txt = UiStyleFactory.CreateText(
                "Col", parent, _font,
                Vector2.zero, Vector2.zero, new Vector2(0f, 0.5f),
                Vector2.zero, new Vector2(width, height),
                "", fontSize, style, color, align);
            var le = txt.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = width;
            le.preferredHeight = height;
            return txt;
        }

        private static bool HasTradeStructure(WorldSimulation sim)
        {
            if (sim == null || sim.Buildings == null) return false;
            for (int i = 0; i < sim.Buildings.Count; i++)
            {
                var b = sim.Buildings[i];
                if (b != null && b.IsConstructed && (b.Type == BuildingType.RiverTradeDock || b.Type == BuildingType.VillageMarket))
                    return true;
            }
            return false;
        }
    }
}
