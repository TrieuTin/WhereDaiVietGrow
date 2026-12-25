using System.Text;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using WhereKingdomsGrow.Core.Localization;
using WhereKingdomsGrow.Core.Model;

namespace WhereKingdomsGrow.Runtime.UI
{
    /// <summary>
    /// Reusable horizontal progress bar component for villager needs and build progress.
    /// </summary>
    public sealed class StatBarView
    {
        public RectTransform Root;
        public Image Fill;
        public Text ValueText;

        public void SetValue(float pct)
        {
            float clamped = Mathf.Clamp(pct, 0f, 100f);
            if (Fill != null)
            {
                Fill.rectTransform.anchorMax = new Vector2(clamped / 100f, 1f);
                Fill.color = clamped >= 65f
                    ? UiStyleFactory.ColJadeBright
                    : (clamped >= 35f ? UiStyleFactory.ColAmberWarm : UiStyleFactory.ColButtonActive);
            }

            if (ValueText != null)
                ValueText.text = $"{Mathf.RoundToInt(clamped)}%";
        }
    }

    /// <summary>
    /// Reusable uGUI ScrollRect container with RectMask2D viewport, vertical content column, and slim scrollbar.
    /// </summary>
    public sealed class ScrollViewRefs
    {
        public RectTransform Root;
        public ScrollRect ScrollRect;
        public RectTransform Content;
    }

    /// <summary>
    /// Reusable labeled uGUI Slider row with dynamic value readout for SettingsModalWidget.
    /// </summary>
    public sealed class SliderRowView
    {
        public RectTransform Root;
        public Slider Slider;
        public Text ValueText;
    }

    /// <summary>
    /// Reusable modal shell with wood lacquer frame, gold header title, optional subtitle, and close button.
    /// </summary>
    public sealed class ModalFrameRefs
    {
        public RectTransform Panel;
        public GameObject RootGo;
        public Text TitleText;
        public Text SubtitleText;
        public Button CloseButton;
    }

    /// <summary>
    /// Reusable framed building/resource icon badge with lacquer-gold rim and aspect-preserving image.
    /// </summary>
    public sealed class IconBadgeRefs
    {
        public RectTransform Frame;
        public Image FrameBg;
        public Image Icon;
    }

    /// <summary>
    /// Shared Vietnamese warm lacquer wood & dó-paper palette and lightweight uGUI builders.
    /// </summary>
    public static class UiStyleFactory
    {
        // Palette: Lacquer Wood, Dó Parchment, Terracotta, Jade, Warm Gold
        public static readonly Color ColWoodDark = new Color(0.14f, 0.10f, 0.07f, 0.94f);
        public static readonly Color ColWoodPanel = new Color(0.20f, 0.14f, 0.10f, 0.95f);
        public static readonly Color ColRowEven = new Color(0.17f, 0.12f, 0.08f, 0.92f);
        public static readonly Color ColRowOdd = new Color(0.22f, 0.16f, 0.11f, 0.92f);
        public static readonly Color ColDoParchment = new Color(0.93f, 0.88f, 0.77f, 0.96f);
        public static readonly Color ColBorderGold = new Color(0.80f, 0.63f, 0.32f, 0.58f);
        public static readonly Color ColDivider = new Color(0.76f, 0.59f, 0.30f, 0.34f);
        public static readonly Color ColBadgeBg = new Color(0.13f, 0.09f, 0.06f, 0.96f);
        public static readonly Color ColBadgeBorderGold = new Color(0.84f, 0.66f, 0.34f, 0.72f);
        public static readonly Color ColIconTintUnlocked = Color.white;
        public static readonly Color ColIconTintLocked = new Color(0.62f, 0.58f, 0.54f, 0.55f);
        public static readonly Color ColButton = new Color(0.30f, 0.21f, 0.14f, 0.96f);
        public static readonly Color ColButtonActive = new Color(0.66f, 0.27f, 0.18f, 0.98f);
        public static readonly Color ColButtonLocked = new Color(0.15f, 0.12f, 0.10f, 0.76f);
        public static readonly Color ColJade = new Color(0.20f, 0.48f, 0.28f, 0.98f);
        public static readonly Color ColJadeBright = new Color(0.32f, 0.72f, 0.44f, 0.98f);
        public static readonly Color ColAmberAlert = new Color(0.76f, 0.42f, 0.12f, 0.98f);
        public static readonly Color ColAmberWarm = new Color(0.84f, 0.64f, 0.24f, 0.98f);
        public static readonly Color ColWarningBg = new Color(0.34f, 0.16f, 0.08f, 0.95f);
        public static readonly Color ColTextGold = new Color(0.98f, 0.86f, 0.56f, 1f);
        public static readonly Color ColTextIvory = new Color(0.96f, 0.93f, 0.86f, 1f);
        public static readonly Color ColTextMuted = new Color(0.78f, 0.72f, 0.62f, 1f);
        public static readonly Color ColTextJade = new Color(0.42f, 0.86f, 0.54f, 1f);
        public static readonly Color ColTextAlert = new Color(0.98f, 0.64f, 0.34f, 1f);
        public static readonly Color ColBarTrack = new Color(0.10f, 0.07f, 0.05f, 0.92f);
        public static readonly Color ColOverlayDim = new Color(0.05f, 0.04f, 0.03f, 0.64f);

        private static Font _cachedVietnameseFont;
        private static Texture2D _doPaperTex;
        private static Sprite _doPaperSprite;
        private static Texture2D _lacquerButtonTex;
        private static Sprite _lacquerButtonSprite;
        private static Texture2D _badgeTex;
        private static Sprite _badgeSprite;
        private static bool _quittingHooked;

        public static Sprite GetDoPaperSprite()
        {
            if (_doPaperSprite != null && _doPaperTex != null)
                return _doPaperSprite;

            DestroyProceduralAsset(ref _doPaperSprite, ref _doPaperTex);
            EnsureQuittingHook();

            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "WKG_DoPaper_9Slice",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };

            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                int dy = Mathf.Min(y, size - 1 - y);
                float vNorm = y / (float)(size - 1);

                for (int x = 0; x < size; x++)
                {
                    int dx = Mathf.Min(x, size - 1 - x);
                    int edge = Mathf.Min(dx, dy);
                    int cornerSum = dx + dy;

                    Color c;
                    if (cornerSum == 0)
                    {
                        c = new Color(0f, 0f, 0f, 0f);
                    }
                    else if (cornerSum == 1)
                    {
                        c = new Color(0.46f, 0.39f, 0.30f, 0.78f);
                    }
                    else if (edge == 0)
                    {
                        // Outer carved dark lacquer edge
                        c = new Color(0.44f, 0.37f, 0.28f, 1f);
                    }
                    else if (edge == 1)
                    {
                        // Outer lacquer-gold hairline highlight
                        float topBoost = y == size - 2 ? 0.04f : 0f;
                        c = new Color(1.00f, Mathf.Min(1f, 0.94f + topBoost), Mathf.Min(1f, 0.78f + topBoost), 1f);
                    }
                    else if (edge == 2)
                    {
                        // Recessed channel between double hairlines
                        c = new Color(0.48f, 0.41f, 0.33f, 1f);
                    }
                    else if (edge == 3)
                    {
                        // Soft inner lacquer-gold hairline
                        c = new Color(0.96f, 0.90f, 0.76f, 1f);
                    }
                    else if (dx == 4 && dy == 4)
                    {
                        // Antique Vietnamese lacquer corner bead (fixed inside 6px 9-slice corner)
                        c = new Color(0.98f, 0.92f, 0.78f, 1f);
                    }
                    else
                    {
                        // Warm handmade dó mulberry-paper organic fiber grain
                        float mottle = (SampleValueNoise(x * 0.14f, y * 0.14f, 11) - 0.5f) * 0.064f;
                        float hFiber = (SampleValueNoise(x * 0.07f, y * 0.42f, 29) - 0.5f) * 0.072f;
                        float vFiber = (SampleValueNoise(x * 0.34f, y * 0.11f, 47) - 0.5f) * 0.032f;
                        float fleckHash = Hash2D(x, y, 73);
                        float fleck = fleckHash > 0.955f ? -0.045f : (fleckHash < 0.035f ? 0.035f : 0f);
                        float lightGrad = (vNorm - 0.5f) * 0.050f;

                        float baseLum = edge == 4 ? 0.80f : (edge == 5 ? 0.86f : 0.895f);
                        float lum = Mathf.Clamp(baseLum + mottle + hFiber + vFiber + fleck + lightGrad, 0.70f, 0.98f);
                        c = new Color(lum, lum * 0.985f, lum * 0.955f, 1f);
                    }

                    pixels[y * size + x] = (Color32)c;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, makeNoLongerReadable: true);

            _doPaperTex = tex;
            _doPaperSprite = Sprite.Create(
                tex,
                new Rect(0f, 0f, size, size),
                new Vector2(0.5f, 0.5f),
                100f,
                0u,
                SpriteMeshType.FullRect,
                new Vector4(6f, 6f, 6f, 6f));
            _doPaperSprite.name = "WKG_DoPaper_Sprite";
            _doPaperSprite.hideFlags = HideFlags.HideAndDontSave;
            return _doPaperSprite;
        }

        public static Sprite GetLacquerButtonSprite()
        {
            if (_lacquerButtonSprite != null && _lacquerButtonTex != null)
                return _lacquerButtonSprite;

            DestroyProceduralAsset(ref _lacquerButtonSprite, ref _lacquerButtonTex);
            EnsureQuittingHook();

            const int size = 32;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "WKG_LacquerButton_9Slice",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };

            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                int dy = Mathf.Min(y, size - 1 - y);
                float vNorm = y / (float)(size - 1);

                for (int x = 0; x < size; x++)
                {
                    int dx = Mathf.Min(x, size - 1 - x);
                    int edge = Mathf.Min(dx, dy);
                    int cornerSum = dx + dy;

                    Color c;
                    if (cornerSum == 0)
                    {
                        c = new Color(0f, 0f, 0f, 0f);
                    }
                    else if (cornerSum == 1)
                    {
                        c = new Color(0.48f, 0.42f, 0.34f, 0.78f);
                    }
                    else if (edge == 0)
                    {
                        if (y == size - 1)
                            c = new Color(0.62f, 0.54f, 0.42f, 1f);
                        else if (y == 0)
                            c = new Color(0.38f, 0.32f, 0.26f, 1f);
                        else
                            c = new Color(0.50f, 0.44f, 0.36f, 1f);
                    }
                    else if (edge == 1)
                    {
                        if (y == size - 2)
                            c = new Color(1.00f, 0.96f, 0.84f, 1f); // Refined gold top highlight
                        else if (y == 1)
                            c = new Color(0.66f, 0.60f, 0.52f, 1f); // Subtle bottom bevel shade
                        else
                            c = new Color(0.94f, 0.90f, 0.84f, 1f);
                    }
                    else if (edge == 2)
                    {
                        if (y == size - 3)
                            c = new Color(0.97f, 0.94f, 0.88f, 1f);
                        else if (y == 2)
                            c = new Color(0.80f, 0.76f, 0.70f, 1f);
                        else
                            c = new Color(0.90f, 0.88f, 0.85f, 1f);
                    }
                    else
                    {
                        float grad = Mathf.Lerp(0.85f, 0.96f, vNorm);
                        float grain = (SampleValueNoise(x * 0.12f, y * 0.55f, 101) - 0.5f) * 0.040f;
                        float lum = Mathf.Clamp(grad + grain, 0.78f, 0.99f);
                        c = new Color(lum, lum * 0.99f, lum * 0.97f, 1f);
                    }

                    pixels[y * size + x] = (Color32)c;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, makeNoLongerReadable: true);

            _lacquerButtonTex = tex;
            _lacquerButtonSprite = Sprite.Create(
                tex,
                new Rect(0f, 0f, size, size),
                new Vector2(0.5f, 0.5f),
                100f,
                0u,
                SpriteMeshType.FullRect,
                new Vector4(4f, 4f, 4f, 4f));
            _lacquerButtonSprite.name = "WKG_LacquerButton_Sprite";
            _lacquerButtonSprite.hideFlags = HideFlags.HideAndDontSave;
            return _lacquerButtonSprite;
        }

        public static Sprite GetBadgeSprite()
        {
            if (_badgeSprite != null && _badgeTex != null)
                return _badgeSprite;

            DestroyProceduralAsset(ref _badgeSprite, ref _badgeTex);
            EnsureQuittingHook();

            const int size = 32;
            const float half = (size - 1) * 0.5f;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "WKG_BadgePill_9Slice",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };

            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                int dy = Mathf.Min(y, size - 1 - y);
                for (int x = 0; x < size; x++)
                {
                    int dx = Mathf.Min(x, size - 1 - x);
                    int edge = Mathf.Min(dx, dy);
                    int cornerSum = dx + dy;

                    Color c;
                    if (cornerSum <= 1)
                    {
                        c = new Color(0f, 0f, 0f, 0f);
                    }
                    else if (cornerSum == 2)
                    {
                        c = new Color(0.84f, 0.76f, 0.58f, 0.78f);
                    }
                    else if (edge == 0)
                    {
                        c = new Color(0.44f, 0.36f, 0.26f, 1f);
                    }
                    else if (edge == 1)
                    {
                        // Crisp warm gold badge rim
                        c = new Color(1.00f, 0.95f, 0.80f, 1f);
                    }
                    else if (edge == 2)
                    {
                        c = new Color(0.86f, 0.78f, 0.62f, 1f);
                    }
                    else if (edge == 3)
                    {
                        // Subtle recessed inner bevel so framed icons stand out cleanly
                        c = new Color(0.58f, 0.52f, 0.44f, 1f);
                    }
                    else if (edge == 4)
                    {
                        c = new Color(0.76f, 0.72f, 0.66f, 1f);
                    }
                    else
                    {
                        float nx = (x - half) / half;
                        float ny = (y - half) / half;
                        float dist = Mathf.Clamp01(Mathf.Sqrt(nx * nx + ny * ny));
                        float vignette = Mathf.Lerp(0.94f, 0.83f, dist * dist);
                        float grain = (SampleValueNoise(x * 0.25f, y * 0.25f, 137) - 0.5f) * 0.028f;
                        float lum = Mathf.Clamp(vignette + grain, 0.76f, 0.97f);
                        c = new Color(lum, lum * 0.985f, lum * 0.955f, 1f);
                    }

                    pixels[y * size + x] = (Color32)c;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, makeNoLongerReadable: true);

            _badgeTex = tex;
            _badgeSprite = Sprite.Create(
                tex,
                new Rect(0f, 0f, size, size),
                new Vector2(0.5f, 0.5f),
                100f,
                0u,
                SpriteMeshType.FullRect,
                new Vector4(5f, 5f, 5f, 5f));
            _badgeSprite.name = "WKG_BadgePill_Sprite";
            _badgeSprite.hideFlags = HideFlags.HideAndDontSave;
            return _badgeSprite;
        }

        public static void ReleaseProceduralSprites()
        {
            DestroyProceduralAsset(ref _doPaperSprite, ref _doPaperTex);
            DestroyProceduralAsset(ref _lacquerButtonSprite, ref _lacquerButtonTex);
            DestroyProceduralAsset(ref _badgeSprite, ref _badgeTex);
        }

        public static IconBadgeRefs CreateIconBadge(
            string name,
            Transform parent,
            float iconSize,
            float borderPadding = 3f,
            bool raycastTarget = false)
        {
            float frameSize = iconSize + borderPadding * 2f;

            var frameGo = new GameObject(name);
            frameGo.transform.SetParent(parent, false);
            var frameRt = frameGo.AddComponent<RectTransform>();
            frameRt.sizeDelta = new Vector2(frameSize, frameSize);

            var frameImg = frameGo.AddComponent<Image>();
            frameImg.sprite = GetBadgeSprite();
            frameImg.type = Image.Type.Sliced;
            frameImg.color = ColBadgeBg;
            frameImg.raycastTarget = raycastTarget;

            var outline = frameGo.AddComponent<Outline>();
            outline.effectColor = ColBadgeBorderGold;
            outline.effectDistance = new Vector2(1.25f, -1.25f);

            var iconGo = new GameObject("Icon");
            iconGo.transform.SetParent(frameRt, false);
            var iconRt = iconGo.AddComponent<RectTransform>();
            iconRt.anchorMin = new Vector2(0.5f, 0.5f);
            iconRt.anchorMax = new Vector2(0.5f, 0.5f);
            iconRt.pivot = new Vector2(0.5f, 0.5f);
            iconRt.anchoredPosition = Vector2.zero;
            iconRt.sizeDelta = new Vector2(iconSize, iconSize);

            var iconImg = iconGo.AddComponent<Image>();
            iconImg.preserveAspect = true;
            iconImg.color = ColIconTintUnlocked;
            iconImg.raycastTarget = false;
            iconImg.enabled = false;

            return new IconBadgeRefs
            {
                Frame = frameRt,
                FrameBg = frameImg,
                Icon = iconImg
            };
        }

        private static void EnsureQuittingHook()
        {
            if (_quittingHooked) return;
            _quittingHooked = true;
            Application.quitting += ReleaseProceduralSprites;
        }

        private static void DestroyProceduralAsset(ref Sprite sprite, ref Texture2D tex)
        {
            if (sprite != null)
            {
                if (Application.isPlaying)
                    UnityEngine.Object.Destroy(sprite);
                else
                    UnityEngine.Object.DestroyImmediate(sprite);
                sprite = null;
            }

            if (tex != null)
            {
                if (Application.isPlaying)
                    UnityEngine.Object.Destroy(tex);
                else
                    UnityEngine.Object.DestroyImmediate(tex);
                tex = null;
            }
        }

        private static float SampleValueNoise(float x, float y, int seed)
        {
            int x0 = Mathf.FloorToInt(x);
            int y0 = Mathf.FloorToInt(y);
            float tx = x - x0;
            float ty = y - y0;
            tx = tx * tx * (3f - 2f * tx);
            ty = ty * ty * (3f - 2f * ty);

            float v00 = Hash2D(x0, y0, seed);
            float v10 = Hash2D(x0 + 1, y0, seed);
            float v01 = Hash2D(x0, y0 + 1, seed);
            float v11 = Hash2D(x0 + 1, y0 + 1, seed);

            float vx0 = Mathf.Lerp(v00, v10, tx);
            float vx1 = Mathf.Lerp(v01, v11, tx);
            return Mathf.Lerp(vx0, vx1, ty);
        }

        private static float Hash2D(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFu) / 65535f;
            }
        }

        public static Font ResolveVietnameseFont()
        {
            if (_cachedVietnameseFont != null)
                return _cachedVietnameseFont;

            string[] candidates = { "Segoe UI", "Tahoma", "Arial", "Roboto" };
            try
            {
                Font osFont = Font.CreateDynamicFontFromOSFont(candidates, 16);
                if (osFont != null)
                {
                    _cachedVietnameseFont = osFont;
                    return _cachedVietnameseFont;
                }
            }
            catch
            {
                // Fallback to built-in runtime font on headless or non-Windows platforms
            }

            _cachedVietnameseFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return _cachedVietnameseFont;
        }

        public static RectTransform CreatePanel(
            string name,
            Transform parent,
            Vector2 aMin,
            Vector2 aMax,
            Vector2 pivot,
            Vector2 pos,
            Vector2 size,
            Color color,
            bool withBorder = false,
            bool raycastTarget = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            var img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = raycastTarget;

            if (withBorder)
            {
                img.sprite = GetDoPaperSprite();
                img.type = Image.Type.Sliced;

                var outline = go.AddComponent<Outline>();
                outline.effectColor = ColBorderGold;
                outline.effectDistance = new Vector2(1.5f, -1.5f);
            }

            return rt;
        }

        public static RectTransform CreateHorizontalRow(
            string name,
            Transform parent,
            Vector2 aMin,
            Vector2 aMax,
            Vector2 pivot,
            Vector2 pos,
            Vector2 size,
            float spacing,
            TextAnchor alignment = TextAnchor.MiddleLeft)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            var layout = go.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = spacing;
            layout.childAlignment = alignment;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            return rt;
        }

        public static RectTransform CreateVerticalColumn(
            string name,
            Transform parent,
            Vector2 aMin,
            Vector2 aMax,
            Vector2 pivot,
            Vector2 pos,
            Vector2 size,
            float spacing,
            TextAnchor alignment = TextAnchor.UpperLeft,
            bool controlChildWidth = false,
            bool controlChildHeight = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            var layout = go.AddComponent<VerticalLayoutGroup>();
            layout.spacing = spacing;
            layout.childAlignment = alignment;
            layout.childControlWidth = controlChildWidth;
            layout.childControlHeight = controlChildHeight;
            layout.childForceExpandWidth = controlChildWidth;
            layout.childForceExpandHeight = false;
            return rt;
        }

        public static Text CreateText(
            string name,
            Transform parent,
            Font font,
            Vector2 aMin,
            Vector2 aMax,
            Vector2 pivot,
            Vector2 pos,
            Vector2 size,
            string content,
            int fontSize,
            FontStyle style,
            Color color,
            TextAnchor align,
            bool raycastTarget = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            var txt = go.AddComponent<Text>();
            txt.font = font;
            txt.text = content;
            txt.fontSize = fontSize;
            txt.fontStyle = style;
            txt.color = color;
            txt.alignment = align;
            txt.supportRichText = true;
            txt.raycastTarget = raycastTarget;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            return txt;
        }

        public static Button CreateButton(
            Transform parent,
            Font font,
            string label,
            float width,
            float height,
            Color bgColor,
            UnityAction onClick,
            int fontSize = 14)
        {
            var go = new GameObject("Btn_" + label);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.sizeDelta = new Vector2(width, height);

            var le = go.AddComponent<LayoutElement>();
            le.preferredWidth = width;
            le.preferredHeight = height;

            var img = go.AddComponent<Image>();
            img.sprite = GetLacquerButtonSprite();
            img.type = Image.Type.Sliced;
            img.color = bgColor;

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);

            var colors = btn.colors;
            colors.highlightedColor = new Color(1.15f, 1.12f, 1.05f, 1f);
            colors.pressedColor = new Color(0.85f, 0.80f, 0.72f, 1f);
            colors.disabledColor = new Color(0.45f, 0.42f, 0.38f, 0.65f);
            btn.colors = colors;

            var btnText = CreateText(
                "Label",
                rt,
                font,
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(-8f, -4f),
                label,
                fontSize,
                FontStyle.Bold,
                ColTextIvory,
                TextAnchor.MiddleCenter);
            btnText.verticalOverflow = VerticalWrapMode.Truncate;

            return btn;
        }

        public static StatBarView CreateStatBar(Transform parent, Font font, string label, float width = 336f, float height = 22f)
        {
            var row = CreateHorizontalRow("Bar_" + label, parent, Vector2.zero, Vector2.zero, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(width, height), 8f);
            var rowLe = row.gameObject.AddComponent<LayoutElement>();
            rowLe.preferredWidth = width;
            rowLe.preferredHeight = height;

            var lbl = CreateText("Label", row, font, Vector2.zero, Vector2.zero, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(88f, height), label, 13, FontStyle.Bold, ColTextIvory, TextAnchor.MiddleLeft);
            var lblLe = lbl.gameObject.AddComponent<LayoutElement>();
            lblLe.preferredWidth = 88f;
            lblLe.preferredHeight = height;

            float trackWidth = Mathf.Max(80f, width - 144f);
            var track = CreatePanel("Track", row, Vector2.zero, Vector2.zero, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(trackWidth, 12f), ColBarTrack, withBorder: false, raycastTarget: false);
            var trackLe = track.gameObject.AddComponent<LayoutElement>();
            trackLe.preferredWidth = trackWidth;
            trackLe.preferredHeight = 12f;

            var fillRt = CreatePanel("Fill", track, Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero, ColJadeBright, withBorder: false, raycastTarget: false);
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;

            var valTxt = CreateText("Value", row, font, Vector2.zero, Vector2.zero, new Vector2(1f, 0.5f), Vector2.zero, new Vector2(40f, height), "100%", 13, FontStyle.Bold, ColTextGold, TextAnchor.MiddleRight);
            var valLe = valTxt.gameObject.AddComponent<LayoutElement>();
            valLe.preferredWidth = 40f;
            valLe.preferredHeight = height;

            return new StatBarView
            {
                Root = row,
                Fill = fillRt.GetComponent<Image>(),
                ValueText = valTxt
            };
        }

        public static RectTransform CreateDivider(Transform parent, float height = 1.5f)
        {
            var rt = CreatePanel("Divider", parent, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0f, height), ColDivider, withBorder: false, raycastTarget: false);
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;
            return rt;
        }

        public static ModalFrameRefs CreateModalFrame(
            string name,
            Transform canvasRoot,
            Font font,
            Vector2 size,
            string title,
            UnityAction onClose,
            float yOffset = 22f,
            bool withSubtitle = true)
        {
            var panel = CreatePanel(
                name,
                canvasRoot,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, yOffset),
                size,
                ColWoodPanel,
                withBorder: true);

            // Top header background strip tucked cleanly inside the 4px double lacquer-gold border
            float headerHeight = withSubtitle ? 60f : 46f;
            CreatePanel(
                "HeaderBg",
                panel,
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -4f),
                new Vector2(-8f, headerHeight - 4f),
                ColWoodDark,
                withBorder: false,
                raycastTarget: false);

            var titleText = CreateText(
                "ModalTitle",
                panel,
                font,
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f),
                new Vector2(18f, -8f),
                new Vector2(-72f, 28f),
                title,
                18,
                FontStyle.Bold,
                ColTextGold,
                TextAnchor.MiddleLeft);

            Text subtitleText = null;
            if (withSubtitle)
            {
                subtitleText = CreateText(
                    "ModalSubtitle",
                    panel,
                    font,
                    new Vector2(0f, 1f),
                    new Vector2(1f, 1f),
                    new Vector2(0f, 1f),
                    new Vector2(18f, -35f),
                    new Vector2(-72f, 20f),
                    "",
                    12,
                    FontStyle.Italic,
                    ColTextMuted,
                    TextAnchor.MiddleLeft);
            }

            var closeBtn = CreateButton(panel, font, "×", 34f, 30f, ColButtonActive, onClose, 18);
            var closeRt = closeBtn.GetComponent<RectTransform>();
            closeRt.anchorMin = new Vector2(1f, 1f);
            closeRt.anchorMax = new Vector2(1f, 1f);
            closeRt.pivot = new Vector2(1f, 1f);
            closeRt.anchoredPosition = new Vector2(-12f, -9f);

            // Gold accent line under header
            CreatePanel(
                "HeaderLine",
                panel,
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -headerHeight),
                new Vector2(-8f, 2f),
                ColBorderGold,
                withBorder: false,
                raycastTarget: false);

            return new ModalFrameRefs
            {
                Panel = panel,
                RootGo = panel.gameObject,
                TitleText = titleText,
                SubtitleText = subtitleText,
                CloseButton = closeBtn
            };
        }

        public static ScrollViewRefs CreateScrollView(
            string name,
            Transform parent,
            Vector2 aMin,
            Vector2 aMax,
            Vector2 offsetMin,
            Vector2 offsetMax,
            float itemSpacing = 4f,
            int pad = 6)
        {
            var rootGo = new GameObject(name);
            rootGo.transform.SetParent(parent, false);
            var rootRt = rootGo.AddComponent<RectTransform>();
            rootRt.anchorMin = aMin;
            rootRt.anchorMax = aMax;
            rootRt.offsetMin = offsetMin;
            rootRt.offsetMax = offsetMax;

            var bgImg = rootGo.AddComponent<Image>();
            bgImg.color = ColWoodDark;
            bgImg.raycastTarget = true;

            var scroll = rootGo.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 32f;

            // Viewport with RectMask2D
            var vpGo = new GameObject("Viewport");
            vpGo.transform.SetParent(rootRt, false);
            var vpRt = vpGo.AddComponent<RectTransform>();
            vpRt.anchorMin = Vector2.zero;
            vpRt.anchorMax = Vector2.one;
            vpRt.offsetMin = new Vector2(2f, 2f);
            vpRt.offsetMax = new Vector2(-14f, -2f);
            vpGo.AddComponent<RectMask2D>();
            var vpImg = vpGo.AddComponent<Image>();
            vpImg.color = Color.clear;
            vpImg.raycastTarget = true;

            // Content column
            var contentGo = new GameObject("Content");
            contentGo.transform.SetParent(vpRt, false);
            var contentRt = contentGo.AddComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.anchoredPosition = Vector2.zero;
            contentRt.sizeDelta = new Vector2(0f, 0f);

            var vlg = contentGo.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(pad, pad, pad, pad);
            vlg.spacing = itemSpacing;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var csf = contentGo.AddComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Slim vertical scrollbar
            var sbGo = new GameObject("VerticalScrollbar");
            sbGo.transform.SetParent(rootRt, false);
            var sbRt = sbGo.AddComponent<RectTransform>();
            sbRt.anchorMin = new Vector2(1f, 0f);
            sbRt.anchorMax = new Vector2(1f, 1f);
            sbRt.pivot = new Vector2(1f, 0.5f);
            sbRt.offsetMin = new Vector2(-12f, 2f);
            sbRt.offsetMax = new Vector2(-2f, -2f);
            var sbBg = sbGo.AddComponent<Image>();
            sbBg.color = ColBarTrack;

            var slideArea = new GameObject("SlidingArea");
            slideArea.transform.SetParent(sbRt, false);
            var saRt = slideArea.AddComponent<RectTransform>();
            saRt.anchorMin = Vector2.zero;
            saRt.anchorMax = Vector2.one;
            saRt.offsetMin = new Vector2(1f, 2f);
            saRt.offsetMax = new Vector2(-1f, -2f);

            var handleGo = new GameObject("Handle");
            handleGo.transform.SetParent(saRt, false);
            var handleRt = handleGo.AddComponent<RectTransform>();
            handleRt.anchorMin = Vector2.zero;
            handleRt.anchorMax = Vector2.one;
            handleRt.offsetMin = Vector2.zero;
            handleRt.offsetMax = Vector2.zero;
            var handleImg = handleGo.AddComponent<Image>();
            handleImg.color = ColAmberWarm;

            var scrollbar = sbGo.AddComponent<Scrollbar>();
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scrollbar.handleRect = handleRt;
            scrollbar.targetGraphic = handleImg;

            scroll.viewport = vpRt;
            scroll.content = contentRt;
            scroll.verticalScrollbar = scrollbar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;

            return new ScrollViewRefs
            {
                Root = rootRt,
                ScrollRect = scroll,
                Content = contentRt
            };
        }

        public static SliderRowView CreateSliderRow(
            Transform parent,
            Font font,
            string label,
            float minValue,
            float maxValue,
            float initialValue,
            float totalWidth,
            UnityAction<float> onValueChanged,
            float labelWidth = 220f,
            float valueWidth = 64f,
            float height = 30f)
        {
            var row = CreateHorizontalRow("Slider_" + label, parent, Vector2.zero, Vector2.zero, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(totalWidth, height), 10f, TextAnchor.MiddleLeft);
            var rowLe = row.gameObject.AddComponent<LayoutElement>();
            rowLe.preferredWidth = totalWidth;
            rowLe.preferredHeight = height;

            var lbl = CreateText("Label", row, font, Vector2.zero, Vector2.zero, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(labelWidth, height), label, 14, FontStyle.Normal, ColTextIvory, TextAnchor.MiddleLeft);
            var lblLe = lbl.gameObject.AddComponent<LayoutElement>();
            lblLe.preferredWidth = labelWidth;
            lblLe.preferredHeight = height;

            float sliderWidth = Mathf.Max(120f, totalWidth - labelWidth - valueWidth - 20f);
            var sliderGo = new GameObject("SliderControl");
            sliderGo.transform.SetParent(row, false);
            var sliderRt = sliderGo.AddComponent<RectTransform>();
            sliderRt.sizeDelta = new Vector2(sliderWidth, 22f);
            var sliderLe = sliderGo.AddComponent<LayoutElement>();
            sliderLe.preferredWidth = sliderWidth;
            sliderLe.preferredHeight = 22f;

            var bgRt = CreatePanel("Track", sliderRt, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0f, 10f), ColBarTrack, withBorder: false, raycastTarget: true);

            var fillArea = new GameObject("FillArea");
            fillArea.transform.SetParent(sliderRt, false);
            var fillAreaRt = fillArea.AddComponent<RectTransform>();
            fillAreaRt.anchorMin = new Vector2(0f, 0.5f);
            fillAreaRt.anchorMax = new Vector2(1f, 0.5f);
            fillAreaRt.pivot = new Vector2(0.5f, 0.5f);
            fillAreaRt.sizeDelta = new Vector2(-8f, 10f);

            var fillRt = CreatePanel("Fill", fillAreaRt, Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero, ColJadeBright, withBorder: false, raycastTarget: false);
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;

            var handleArea = new GameObject("HandleSlideArea");
            handleArea.transform.SetParent(sliderRt, false);
            var handleAreaRt = handleArea.AddComponent<RectTransform>();
            handleAreaRt.anchorMin = Vector2.zero;
            handleAreaRt.anchorMax = Vector2.one;
            handleAreaRt.offsetMin = new Vector2(6f, 0f);
            handleAreaRt.offsetMax = new Vector2(-6f, 0f);

            var handleRt = CreatePanel("Handle", handleAreaRt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(14f, 20f), ColTextGold, withBorder: false, raycastTarget: true);

            var slider = sliderGo.AddComponent<Slider>();
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = minValue;
            slider.maxValue = maxValue;
            slider.wholeNumbers = false;
            slider.fillRect = fillRt;
            slider.handleRect = handleRt;
            slider.targetGraphic = handleRt.GetComponent<Image>();
            slider.SetValueWithoutNotify(Mathf.Clamp(initialValue, minValue, maxValue));
            if (onValueChanged != null)
                slider.onValueChanged.AddListener(onValueChanged);

            // Prevent unused warning on track reference
            bgRt.SetAsFirstSibling();

            var valTxt = CreateText("Value", row, font, Vector2.zero, Vector2.zero, new Vector2(1f, 0.5f), Vector2.zero, new Vector2(valueWidth, height), "", 14, FontStyle.Bold, ColTextGold, TextAnchor.MiddleRight);
            var valLe = valTxt.gameObject.AddComponent<LayoutElement>();
            valLe.preferredWidth = valueWidth;
            valLe.preferredHeight = height;

            return new SliderRowView
            {
                Root = row,
                Slider = slider,
                ValueText = valTxt
            };
        }

        public static Toggle CreateToggleRow(
            Transform parent,
            Font font,
            string label,
            bool initialValue,
            float totalWidth,
            UnityAction<bool> onValueChanged,
            float height = 32f)
        {
            var togGo = new GameObject("Toggle_" + label);
            togGo.transform.SetParent(parent, false);
            var togRt = togGo.AddComponent<RectTransform>();
            togRt.sizeDelta = new Vector2(totalWidth, height);
            var le = togGo.AddComponent<LayoutElement>();
            le.preferredWidth = totalWidth;
            le.preferredHeight = height;

            var toggle = togGo.AddComponent<Toggle>();
            toggle.SetIsOnWithoutNotify(initialValue);

            var box = CreatePanel("Box", togRt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(22f, 22f), ColWoodDark, withBorder: true);
            var check = CreatePanel("Check", box, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-6f, -6f), ColJadeBright, withBorder: false, raycastTarget: false);
            toggle.targetGraphic = box.GetComponent<Image>();
            toggle.graphic = check.GetComponent<Image>();

            CreateText(
                "Label",
                togRt,
                font,
                new Vector2(0f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 0.5f),
                new Vector2(32f, 0f),
                new Vector2(-36f, 0f),
                label,
                14,
                FontStyle.Normal,
                ColTextIvory,
                TextAnchor.MiddleLeft);

            if (onValueChanged != null)
                toggle.onValueChanged.AddListener(onValueChanged);

            return toggle;
        }

        public static string MakeBar(float pct)
        {
            int filled = Mathf.Clamp(Mathf.RoundToInt(pct / 12.5f), 0, 8);
            return new string('■', filled) + new string('□', 8 - filled);
        }

        public static void AnchorBottomCenter(RectTransform rt, float yOffset)
        {
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, yOffset);
        }

        public static string FormatCostShort(ResourceAmount[] costs, string emptyFallback = "Miễn phí")
        {
            if (costs == null || costs.Length == 0) return emptyFallback;
            var sb = new StringBuilder();
            for (int i = 0; i < costs.Length; i++)
            {
                if (i > 0) sb.Append(" • ");
                sb.Append(costs[i].Amount).Append(' ').Append(ViLocalization.GetResourceName(costs[i].Type));
            }
            return sb.ToString();
        }

        public static string FormatCostCompact(ResourceAmount[] costs, string emptyFallback = "Miễn phí")
        {
            if (costs == null || costs.Length == 0) return emptyFallback;
            var sb = new StringBuilder();
            for (int i = 0; i < costs.Length; i++)
            {
                if (i > 0) sb.Append(" • ");
                sb.Append(costs[i].Amount).Append(' ').Append(GetResourceShortName(costs[i].Type));
            }
            return sb.ToString();
        }

        public static string GetResourceShortName(ResourceType type) => type switch
        {
            ResourceType.Log => "Gỗ",
            ResourceType.Plank => "Ván",
            ResourceType.Firewood => "Củi",
            ResourceType.Bamboo => "Tre",
            ResourceType.Stone => "Đá",
            ResourceType.Iron => "Sắt",
            ResourceType.RawFood => "Tươi",
            ResourceType.Paddy => "Lúa",
            ResourceType.Rice => "Gạo",
            ResourceType.Meal => "Cơm",
            ResourceType.TeaAle => "Trà",
            ResourceType.Coat => "Áo",
            ResourceType.Tools => "Cụ",
            _ => ViLocalization.GetResourceName(type)
        };

        public static string FormatResourceList(ResourceAmount[] items, string separator = " + ")
        {
            if (items == null || items.Length == 0) return string.Empty;
            var sb = new StringBuilder();
            for (int i = 0; i < items.Length; i++)
            {
                if (i > 0) sb.Append(separator);
                sb.Append(items[i].Amount).Append(' ').Append(ViLocalization.GetResourceName(items[i].Type));
            }
            return sb.ToString();
        }
    }
}
