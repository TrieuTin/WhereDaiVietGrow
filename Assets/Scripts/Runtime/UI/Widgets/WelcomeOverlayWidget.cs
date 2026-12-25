using System;
using UnityEngine;
using UnityEngine.UI;
using WhereKingdomsGrow.Runtime.Contracts;

namespace WhereKingdomsGrow.Runtime.UI.Widgets
{
    /// <summary>
    /// Start / New Village modal overlay: valley seed input, randomizer, Peaceful Mode toggle,
    /// Start New Village, Continue / Choose Save Slot, Quit Game, and release version badge.
    /// </summary>
    public sealed class WelcomeOverlayWidget
    {
        private readonly IGameCommandBus _cmd;
        private readonly GameObject _rootGo;
        private readonly InputField _seedInput;
        private readonly Toggle _peacefulToggle;
        private readonly Button _continueSaveBtn;

        public bool IsVisible => _rootGo != null && _rootGo.activeSelf;

        public WelcomeOverlayWidget(
            Transform canvasRoot,
            Font font,
            IGameReadModel read,
            IGameCommandBus cmd,
            Action onOpenSaveSlots = null)
        {
            _cmd = cmd;

            var bg = UiStyleFactory.CreatePanel(
                "WelcomeOverlay",
                canvasRoot,
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero,
                UiStyleFactory.ColOverlayDim);
            _rootGo = bg.gameObject;
            UiModalFader.Attach(_rootGo);

            var card = UiStyleFactory.CreatePanel(
                "WelcomeCard",
                bg,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(620f, 486f),
                UiStyleFactory.ColWoodPanel,
                withBorder: true);

            UiStyleFactory.CreateText(
                "Title", card, font,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -22f), new Vector2(-40f, 44f),
                "WHERE KINGDOMS GROW — LÀNG CỔ VIỆT NAM",
                23, FontStyle.Bold, UiStyleFactory.ColTextGold, TextAnchor.MiddleCenter);

            UiStyleFactory.CreateText(
                "Sub", card, font,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -72f), new Vector2(-56f, 70f),
                "Xây dựng ngôi làng cổ bình yên từ đống lửa khai hoang đầu tiên.\nDân làng tự tạo lối mòn trên cỏ, trồng lúa nước theo 4 mùa, quây quần bên sân đình & quán trà mỗi tối.",
                15, FontStyle.Normal, UiStyleFactory.ColTextIvory, TextAnchor.MiddleCenter);

            // Seed Input Row
            UiStyleFactory.CreateText(
                "SeedLbl", card, font,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(59f, -164f), new Vector2(180f, 32f),
                "Mã Thung Lũng (Seed):",
                15, FontStyle.Bold, UiStyleFactory.ColTextGold, TextAnchor.MiddleLeft);

            var seedBg = UiStyleFactory.CreatePanel(
                "SeedInputBg", card,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(245f, -162f), new Vector2(180f, 36f),
                UiStyleFactory.ColWoodDark, withBorder: true);

            _seedInput = seedBg.gameObject.AddComponent<InputField>();
            int initialSeed = read != null ? read.DefaultSeed : 2026;
            var seedTxt = UiStyleFactory.CreateText(
                "SeedText", seedBg, font,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(-16f, -6f),
                initialSeed.ToString(), 16, FontStyle.Bold, UiStyleFactory.ColTextIvory, TextAnchor.MiddleCenter,
                raycastTarget: true);
            _seedInput.textComponent = seedTxt;
            _seedInput.contentType = InputField.ContentType.IntegerNumber;
            _seedInput.characterLimit = 8;
            _seedInput.text = initialSeed.ToString();

            var randBtn = UiStyleFactory.CreateButton(card, font, "Ngẫu Nhiên", 120f, 36f, UiStyleFactory.ColButton, () =>
            {
                _seedInput.text = UnityEngine.Random.Range(1000, 99999).ToString();
            });
            var randRt = randBtn.GetComponent<RectTransform>();
            randRt.anchorMin = randRt.anchorMax = randRt.pivot = new Vector2(0f, 1f);
            randRt.anchoredPosition = new Vector2(441f, -162f);

            // Peaceful Mode Toggle
            var togGo = new GameObject("PeacefulToggle");
            togGo.transform.SetParent(card, false);
            var togRt = togGo.AddComponent<RectTransform>();
            togRt.anchorMin = togRt.anchorMax = togRt.pivot = new Vector2(0.5f, 1f);
            togRt.anchoredPosition = new Vector2(0f, -218f);
            togRt.sizeDelta = new Vector2(490f, 34f);

            _peacefulToggle = togGo.AddComponent<Toggle>();
            _peacefulToggle.isOn = read != null && read.DefaultPeacefulMode;

            var box = UiStyleFactory.CreatePanel("Box", togRt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(24f, 24f), UiStyleFactory.ColWoodDark, withBorder: true);
            var check = UiStyleFactory.CreatePanel("Check", box, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-8f, -8f), UiStyleFactory.ColJadeBright, withBorder: false, raycastTarget: false);
            _peacefulToggle.targetGraphic = box.GetComponent<Image>();
            _peacefulToggle.graphic = check.GetComponent<Image>();

            UiStyleFactory.CreateText(
                "TogLbl", togRt, font,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f),
                new Vector2(44f, 0f), new Vector2(-48f, 0f),
                "Chế độ Hòa Bình 100% (tắt sói rừng & cướp nhỏ; có thể đổi bất cứ lúc nào)",
                14, FontStyle.Normal, UiStyleFactory.ColTextIvory, TextAnchor.MiddleLeft);

            // Subtle divider above action buttons
            UiStyleFactory.CreatePanel(
                "ActionDivider", card,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -268f), new Vector2(-130f, 1.5f),
                UiStyleFactory.ColDivider, withBorder: false, raycastTarget: false);

            // Primary Action Button
            var startBtn = UiStyleFactory.CreateButton(card, font, "Bắt Đầu Lập Làng Mới", 490f, 48f, UiStyleFactory.ColJade, () =>
            {
                int seed = int.TryParse(_seedInput.text, out int parsed) ? parsed : UnityEngine.Random.Range(1000, 99999);
                _cmd?.StartNewVillage(seed, _peacefulToggle.isOn, showWelcome: false);
            }, 15);
            UiStyleFactory.AnchorBottomCenter(startBtn.GetComponent<RectTransform>(), 150f);

            // Secondary Action Row: Continue / Save Slots + Quit Game
            var secondaryRow = UiStyleFactory.CreateHorizontalRow(
                "SecondaryActionRow", card,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 94f), new Vector2(490f, 42f),
                12f, TextAnchor.MiddleCenter);

            _continueSaveBtn = UiStyleFactory.CreateButton(secondaryRow, font, "Tiếp Tục / Chọn Bản Lưu", 318f, 42f, UiStyleFactory.ColButton, () =>
            {
                if (onOpenSaveSlots != null)
                    onOpenSaveSlots.Invoke();
                else
                    _cmd?.LoadVillage();
            }, 14);
            _continueSaveBtn.interactable = HasAnySave(read);

            UiStyleFactory.CreateButton(secondaryRow, font, "Thoát Game", 160f, 42f, UiStyleFactory.ColButtonActive, () =>
            {
                _cmd?.QuitGame();
            }, 14);

            // Subtle footer divider + clean release version badge
            UiStyleFactory.CreatePanel(
                "FooterDivider", card,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 71f), new Vector2(-130f, 1.5f),
                UiStyleFactory.ColDivider, withBorder: false, raycastTarget: false);

            var versionBadge = UiStyleFactory.CreatePanel(
                "VersionFooterBadge",
                card,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 22f),
                new Vector2(404f, 28f),
                UiStyleFactory.ColBadgeBg,
                withBorder: false,
                raycastTarget: false);
            var badgeImg = versionBadge.GetComponent<Image>();
            badgeImg.sprite = UiStyleFactory.GetBadgeSprite();
            badgeImg.type = Image.Type.Sliced;

            var badgeOutline = versionBadge.gameObject.AddComponent<Outline>();
            badgeOutline.effectColor = new Color(0.80f, 0.63f, 0.32f, 0.48f);
            badgeOutline.effectDistance = new Vector2(1f, -1f);

            var versionText = UiStyleFactory.CreateText(
                "VersionFooterText", versionBadge, font,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(-16f, -2f),
                "v1.0.0 • Unity 6 URP • Làng Cổ Việt Nam",
                12, FontStyle.Bold, UiStyleFactory.ColTextMuted, TextAnchor.MiddleCenter);
            versionText.verticalOverflow = VerticalWrapMode.Truncate;
        }

        public void SetVisible(bool visible, IGameReadModel read)
        {
            if (_rootGo == null) return;
            _rootGo.SetActive(visible);
            if (visible)
                Refresh(read);
        }

        public void Refresh(IGameReadModel read)
        {
            if (_continueSaveBtn != null)
                _continueSaveBtn.interactable = HasAnySave(read);
        }

        private static bool HasAnySave(IGameReadModel read)
        {
            if (read == null) return false;
            if (read.HasSaveFile) return true;
            var slots = read.GetSaveSlots();
            if (slots == null) return false;
            for (int i = 0; i < slots.Count; i++)
            {
                if (slots[i] != null && slots[i].Exists)
                    return true;
            }
            return false;
        }
    }
}
