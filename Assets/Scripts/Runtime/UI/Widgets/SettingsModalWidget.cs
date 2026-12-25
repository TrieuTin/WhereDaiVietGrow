using System;
using UnityEngine;
using UnityEngine.UI;
using WhereKingdomsGrow.Runtime.Contracts;
using WhereKingdomsGrow.Runtime.Profiles;

namespace WhereKingdomsGrow.Runtime.UI.Widgets
{
    /// <summary>
    /// P2-8 — Cài Đặt Trò Chơi (Settings Modal):
    /// Audio volume sliders (Master/Music/Ambient/SFX), Camera Pan Speed slider (0.5x..2.0x),
    /// Weather Effects toggle, Render Mode selector (Greybox / LowPoly / Blender),
    /// Reset Defaults, and Apply & Save invoking IGameCommandBus.ApplyUserSettings.
    /// </summary>
    public sealed class SettingsModalWidget
    {
        private readonly IGameCommandBus _cmd;
        private readonly Action _onRequestClose;
        private readonly GameObject _rootGo;

        private readonly SliderRowView _masterSlider;
        private readonly SliderRowView _musicSlider;
        private readonly SliderRowView _ambientSlider;
        private readonly SliderRowView _sfxSlider;
        private readonly SliderRowView _cameraPanSlider;
        private readonly Toggle _weatherToggle;
        private readonly Image[] _renderBtnBgs = new Image[3];

        private UserSettingsData _draft = new UserSettingsData();
        private VisualRenderMode _selectedRenderMode = VisualRenderMode.PrimitiveGreybox;
        private IGameReadModel _lastRead;

        public bool IsVisible => _rootGo != null && _rootGo.activeSelf;

        public SettingsModalWidget(Transform canvasRoot, Font font, IGameCommandBus cmd, Action onRequestClose)
        {
            _cmd = cmd;
            _onRequestClose = onRequestClose;

            var frame = UiStyleFactory.CreateModalFrame(
                "SettingsModal",
                canvasRoot,
                font,
                new Vector2(660f, 600f),
                "CÀI ĐẶT TRÒ CHƠI",
                () => _onRequestClose?.Invoke(),
                yOffset: 22f,
                withSubtitle: true);

            _rootGo = frame.RootGo;
            UiModalFader.Attach(_rootGo);
            frame.SubtitleText.text = "Điều chỉnh âm thanh, tốc độ camera, hiệu ứng thời tiết và chế độ hiển thị mô hình.";

            const float bodyWidth = 616f;
            const float sliderLabelWidth = 248f;
            var bodyCol = UiStyleFactory.CreateVerticalColumn(
                "SettingsBody", frame.Panel,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -74f), new Vector2(bodyWidth, 444f),
                10f, TextAnchor.UpperLeft, controlChildWidth: true, controlChildHeight: false);

            // Section 1: Audio
            CreateSectionHeader(bodyCol, font, "ÂM THANH");

            _masterSlider = UiStyleFactory.CreateSliderRow(
                bodyCol, font, "Âm lượng tổng (Master)", 0f, 1f, _draft.MasterVolume, bodyWidth,
                v =>
                {
                    _draft.MasterVolume = v;
                    UpdateSliderLabels();
                }, labelWidth: sliderLabelWidth);

            var musicGroup = UiStyleFactory.CreateVerticalColumn(
                "MusicSliderGroup", bodyCol,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(bodyWidth, 66f),
                2f, TextAnchor.UpperLeft, controlChildWidth: true, controlChildHeight: false);
            var musicGroupLe = musicGroup.gameObject.AddComponent<LayoutElement>();
            musicGroupLe.preferredWidth = bodyWidth;
            musicGroupLe.preferredHeight = 66f;

            _musicSlider = UiStyleFactory.CreateSliderRow(
                musicGroup, font, "Nhạc nền dân gian (Music)", 0f, 1f, _draft.MusicVolume, bodyWidth,
                v =>
                {
                    _draft.MusicVolume = v;
                    UpdateSliderLabels();
                }, labelWidth: sliderLabelWidth);

            var musicCaption = UiStyleFactory.CreateText(
                "MusicSeasonalCaption", musicGroup, font,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                Vector2.zero, new Vector2(0f, 34f),
                "Nhạc dân gian ngũ cung tự đổi theo 4 mùa & Đêm hội (có thể gắn file nhạc riêng vào AudioLibrary.asset)",
                12, FontStyle.Italic, UiStyleFactory.ColTextMuted, TextAnchor.UpperLeft);
            musicCaption.lineSpacing = 1.05f;
            var musicCaptionLe = musicCaption.gameObject.AddComponent<LayoutElement>();
            musicCaptionLe.preferredHeight = 34f;

            _ambientSlider = UiStyleFactory.CreateSliderRow(
                bodyCol, font, "Âm thanh thiên nhiên (Ambient)", 0f, 1f, _draft.AmbientVolume, bodyWidth,
                v =>
                {
                    _draft.AmbientVolume = v;
                    UpdateSliderLabels();
                }, labelWidth: sliderLabelWidth);

            _sfxSlider = UiStyleFactory.CreateSliderRow(
                bodyCol, font, "Hiệu ứng & thông báo (SFX)", 0f, 1f, _draft.SfxVolume, bodyWidth,
                v =>
                {
                    _draft.SfxVolume = v;
                    UpdateSliderLabels();
                }, labelWidth: sliderLabelWidth);

            UiStyleFactory.CreateDivider(bodyCol, 1.5f);

            // Section 2: Camera & Weather
            CreateSectionHeader(bodyCol, font, "CAMERA & THỜI TIẾT");

            _cameraPanSlider = UiStyleFactory.CreateSliderRow(
                bodyCol, font, "Tốc độ kéo Camera", 0.5f, 2.0f, _draft.CameraPanMultiplier, bodyWidth,
                v =>
                {
                    _draft.CameraPanMultiplier = Mathf.Round(v * 20f) / 20f;
                    UpdateSliderLabels();
                }, labelWidth: sliderLabelWidth);

            _weatherToggle = UiStyleFactory.CreateToggleRow(
                bodyCol, font, "Bật hiệu ứng Thời tiết (Mưa / Tuyết 4 mùa)", _draft.WeatherEffectsEnabled, bodyWidth,
                isOn => _draft.WeatherEffectsEnabled = isOn);

            UiStyleFactory.CreateDivider(bodyCol, 1.5f);

            // Section 3: Render Mode
            CreateSectionHeader(bodyCol, font, "CHẾ ĐỘ HIỂN THỊ MÔ HÌNH 3D");

            var renderRow = UiStyleFactory.CreateHorizontalRow(
                "RenderModeRow", bodyCol,
                Vector2.zero, Vector2.zero, new Vector2(0f, 0.5f),
                Vector2.zero, new Vector2(bodyWidth, 38f),
                14f, TextAnchor.MiddleCenter);
            var renderRowLe = renderRow.gameObject.AddComponent<LayoutElement>();
            renderRowLe.preferredWidth = bodyWidth;
            renderRowLe.preferredHeight = 38f;

            string[] renderLabels = { "Greybox (Khối thử)", "LowPoly (Cách điệu)", "Blender (3D Tùy chỉnh)" };
            VisualRenderMode[] modes =
            {
                VisualRenderMode.PrimitiveGreybox,
                VisualRenderMode.ProceduralLowPoly,
                VisualRenderMode.BlenderCustomAssets
            };

            for (int i = 0; i < modes.Length; i++)
            {
                VisualRenderMode mode = modes[i];
                var btn = UiStyleFactory.CreateButton(
                    renderRow, font, renderLabels[i], 196f, 36f, UiStyleFactory.ColButton,
                    () =>
                    {
                        _selectedRenderMode = mode;
                        _cmd?.SetRenderMode(mode);
                        RefreshRenderModeButtons();
                    }, 13);
                _renderBtnBgs[i] = btn.GetComponent<Image>();
            }

            // Bottom Action Bar
            var bottomRow = UiStyleFactory.CreateHorizontalRow(
                "SettingsActions", frame.Panel,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 18f), new Vector2(-44f, 44f),
                14f, TextAnchor.MiddleCenter);

            UiStyleFactory.CreateButton(bottomRow, font, "Khôi Phục Mặc Định", 200f, 42f, UiStyleFactory.ColButton, () =>
            {
                _draft = new UserSettingsData();
                SyncControlsFromDraft();
            }, 14);

            UiStyleFactory.CreateButton(bottomRow, font, "Áp Dụng & Lưu Cài Đặt", 360f, 42f, UiStyleFactory.ColJade, () =>
            {
                if (_lastRead != null && _selectedRenderMode != _lastRead.ActiveRenderMode)
                    _cmd?.SetRenderMode(_selectedRenderMode);
                _cmd?.ApplyUserSettings(_draft.Clone());
                _onRequestClose?.Invoke();
            }, 14);

            SyncControlsFromDraft();
            _rootGo.SetActive(false);
        }

        public void SetVisible(bool visible, IGameReadModel read)
        {
            if (_rootGo == null) return;
            _rootGo.SetActive(visible);
            if (visible)
                LoadFromReadModel(read);
        }

        public void Refresh(IGameReadModel read)
        {
            _lastRead = read;
            if (!IsVisible || read == null) return;
            if (_selectedRenderMode != read.ActiveRenderMode)
            {
                _selectedRenderMode = read.ActiveRenderMode;
                RefreshRenderModeButtons();
            }
        }

        private void LoadFromReadModel(IGameReadModel read)
        {
            _lastRead = read;
            _draft = (read != null && read.UserSettings != null)
                ? read.UserSettings.Clone()
                : new UserSettingsData();
            _selectedRenderMode = read != null ? read.ActiveRenderMode : VisualRenderMode.PrimitiveGreybox;
            SyncControlsFromDraft();
        }

        private void SyncControlsFromDraft()
        {
            _masterSlider.Slider.SetValueWithoutNotify(Mathf.Clamp01(_draft.MasterVolume));
            _musicSlider.Slider.SetValueWithoutNotify(Mathf.Clamp01(_draft.MusicVolume));
            _ambientSlider.Slider.SetValueWithoutNotify(Mathf.Clamp01(_draft.AmbientVolume));
            _sfxSlider.Slider.SetValueWithoutNotify(Mathf.Clamp01(_draft.SfxVolume));
            _cameraPanSlider.Slider.SetValueWithoutNotify(Mathf.Clamp(_draft.CameraPanMultiplier, 0.5f, 2.0f));
            _weatherToggle.SetIsOnWithoutNotify(_draft.WeatherEffectsEnabled);
            UpdateSliderLabels();
            RefreshRenderModeButtons();
        }

        private void UpdateSliderLabels()
        {
            _masterSlider.ValueText.text = $"{Mathf.RoundToInt(_draft.MasterVolume * 100f)}%";
            _musicSlider.ValueText.text = $"{Mathf.RoundToInt(_draft.MusicVolume * 100f)}%";
            _ambientSlider.ValueText.text = $"{Mathf.RoundToInt(_draft.AmbientVolume * 100f)}%";
            _sfxSlider.ValueText.text = $"{Mathf.RoundToInt(_draft.SfxVolume * 100f)}%";
            _cameraPanSlider.ValueText.text = $"{_draft.CameraPanMultiplier:0.00}x";
        }

        private void RefreshRenderModeButtons()
        {
            for (int i = 0; i < _renderBtnBgs.Length; i++)
            {
                bool active = (int)_selectedRenderMode == i;
                _renderBtnBgs[i].color = active ? UiStyleFactory.ColButtonActive : UiStyleFactory.ColButton;
            }
        }

        private static void CreateSectionHeader(Transform parent, Font font, string text)
        {
            var txt = UiStyleFactory.CreateText(
                "Sec_" + text, parent, font,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                Vector2.zero, new Vector2(0f, 20f),
                text, 12, FontStyle.Bold, UiStyleFactory.ColTextGold, TextAnchor.MiddleLeft);
            var le = txt.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 20f;
        }
    }
}
