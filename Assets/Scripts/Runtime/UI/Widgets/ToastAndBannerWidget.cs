using UnityEngine;
using UnityEngine.UI;
using WhereKingdomsGrow.Runtime.Contracts;

namespace WhereKingdomsGrow.Runtime.UI.Widgets
{
    /// <summary>
    /// Displays floating toast notifications below the TopBar, the active placement status pill
    /// above the BottomDock, and the subtle bottom-left camera/keyboard shortcut legend.
    /// </summary>
    public sealed class ToastAndBannerWidget
    {
        private readonly GameObject _toastGo;
        private readonly Text _toastText;
        private readonly GameObject _placementBannerGo;
        private readonly Text _placementBannerText;

        private float _toastTimer;

        public ToastAndBannerWidget(Transform canvasRoot, Font font)
        {
            // Toast notification banner below TopBar (clear of top-left Checklist & center modals)
            var toastPanel = UiStyleFactory.CreatePanel(
                "ToastBanner",
                canvasRoot,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -108f),
                new Vector2(760f, 42f),
                new Color(0.18f, 0.13f, 0.08f, 0.94f),
                withBorder: true,
                raycastTarget: false);
            _toastGo = toastPanel.gameObject;
            _toastText = UiStyleFactory.CreateText(
                "ToastTxt", toastPanel, font,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(-24f, -6f),
                "", 15, FontStyle.Bold, UiStyleFactory.ColTextGold, TextAnchor.MiddleCenter);
            _toastText.verticalOverflow = VerticalWrapMode.Truncate;
            _toastGo.SetActive(false);

            // Placement status pill cleanly above BottomDock (10px gap above 148px top edge)
            var placePanel = UiStyleFactory.CreatePanel(
                "PlacementBanner",
                canvasRoot,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 158f),
                new Vector2(680f, 34f),
                UiStyleFactory.ColWoodDark,
                withBorder: true,
                raycastTarget: false);
            _placementBannerGo = placePanel.gameObject;
            _placementBannerText = UiStyleFactory.CreateText(
                "PlaceTxt", placePanel, font,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(-20f, -4f),
                "", 14, FontStyle.Bold, UiStyleFactory.ColTextIvory, TextAnchor.MiddleCenter);
            _placementBannerText.verticalOverflow = VerticalWrapMode.Truncate;
            _placementBannerGo.SetActive(false);

            // Subtle single-line bottom-left camera & shortcut hint (clear of BottomDock & PlacementBanner at 16:10)
            var controlsHint = UiStyleFactory.CreateText(
                "ControlsHint", canvasRoot, font,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(14f, 154f), new Vector2(530f, 24f),
                "WASD: Di chuyển • Cuộn: Zoom • Chuột phải: Xoay • Space: Dừng • Click: Chọn",
                12, FontStyle.Italic, new Color(0.95f, 0.92f, 0.84f, 0.84f), TextAnchor.MiddleLeft);
            controlsHint.verticalOverflow = VerticalWrapMode.Truncate;
        }

        public void BringToastToFront()
        {
            if (_toastGo != null)
                _toastGo.transform.SetAsLastSibling();
        }

        public void ShowToast(string message)
        {
            if (_toastGo == null || _toastText == null || string.IsNullOrEmpty(message)) return;
            _toastText.text = message;
            _toastGo.SetActive(true);
            _toastTimer = 5.5f;
        }

        public void Tick(float unscaledDeltaTime)
        {
            if (_toastTimer <= 0f) return;
            _toastTimer -= unscaledDeltaTime;
            if (_toastTimer <= 0f && _toastGo != null)
                _toastGo.SetActive(false);
        }

        public void Refresh(IGameReadModel read)
        {
            if (read == null || _placementBannerGo == null) return;
            bool hasPlaceHint = !string.IsNullOrEmpty(read.PlacementStatusText);
            _placementBannerGo.SetActive(hasPlaceHint);
            if (hasPlaceHint)
                _placementBannerText.text = read.PlacementStatusText;
        }
    }
}
