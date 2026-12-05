using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SolarWanderer
{
    /// <summary>运行时 UI 构建工具：生成 9 宫格圆角面板、图标、按钮与 TMP 文本。</summary>
    public static class UIFactory
    {
        static Sprite _rounded, _ring, _circle, _circleRing, _vignette, _arrow, _white, _glowDot, _grid, _corner;
        public static TMP_FontAsset Font { get; private set; }

        public static readonly Color PanelBg = new Color(0.035f, 0.06f, 0.1f, 0.86f);
        public static readonly Color PanelBgLight = new Color(0.06f, 0.1f, 0.16f, 0.9f);
        public static readonly Color Accent = new Color(0.35f, 0.92f, 1f, 1f);
        public static readonly Color AccentDim = new Color(0.35f, 0.92f, 1f, 0.35f);
        public static readonly Color Gold = new Color(1f, 0.78f, 0.36f, 1f);
        public static readonly Color TextMain = new Color(0.93f, 0.97f, 1f, 1f);
        public static readonly Color TextDim = new Color(0.62f, 0.72f, 0.82f, 1f);
        public static readonly Color Danger = new Color(1f, 0.42f, 0.36f, 1f);

        public static void Initialize()
        {
            Font = Resources.Load<TMP_FontAsset>("Fonts/SolarFont");
            if (Font == null)
            {
                Font = TMP_Settings.defaultFontAsset;
                if (Font == null)
                    Debug.LogError("[SolarWanderer] 未找到 TMP 字体资源，请在编辑器中运行 Solar 资源生成器。");
            }
        }

        public static Sprite WhiteSprite => _white ??= MakeFlat(Color.white);
        public static Sprite RoundedSprite => _rounded ??= MakeRounded(128, 26, false);
        public static Sprite RingSprite => _ring ??= MakeRounded(128, 26, true);
        public static Sprite CircleSprite => _circle ??= MakeCircle(128);
        public static Sprite CircleRingSprite => _circleRing ??= MakeCircleRing(128, 7);
        public static Sprite GlowDotSprite => _glowDot ??= MakeGlowDot(128);
        public static Sprite VignetteSprite => _vignette ??= MakeVignette(256);
        public static Sprite ArrowSprite => _arrow ??= MakeTriangle(96);
        public static Sprite GridSprite => _grid ??= MakeGrid(64);
        public static Sprite CornerSprite => _corner ??= MakeCorner(64, 7);

        static Sprite MakeFlat(Color color)
        {
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            var px = new Color[16];
            for (int i = 0; i < 16; i++) px[i] = color;
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 100f);
        }

        static Sprite MakeRounded(int size, int radius, bool onlyRing)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(Mathf.Abs(x + 0.5f - half) - (half - radius - 2f), 0f);
                    float dy = Mathf.Max(Mathf.Abs(y + 0.5f - half) - (half - radius - 2f), 0f);
                    float dist = Mathf.Sqrt(dx * dx + dy * dy) - radius;
                    float alpha;
                    if (onlyRing)
                        alpha = Mathf.Clamp01(1f - Mathf.Abs(dist + 2f) / 2.4f);
                    else
                        alpha = Mathf.Clamp01(0.5f - dist);
                    px[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            tex.wrapMode = TextureWrapMode.Clamp;
            var border = new Vector4(radius + 6, radius + 6, radius + 6, radius + 6);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, border);
        }

        static Sprite MakeCircle(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x + 0.5f - half) * (x + 0.5f - half) + (y + 0.5f - half) * (y + 0.5f - half));
                    float a = Mathf.Clamp01(half - 2f - d);
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        static Sprite MakeCircleRing(int size, int thickness)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x + 0.5f - half) * (x + 0.5f - half) + (y + 0.5f - half) * (y + 0.5f - half));
                    float a = Mathf.Clamp01(thickness * 0.5f - Mathf.Abs(d - (half - thickness - 1f)));
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        static Sprite MakeGlowDot(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x + 0.5f - half) * (x + 0.5f - half) + (y + 0.5f - half) * (y + 0.5f - half)) / half;
                    float a = Mathf.Clamp01(1f - d);
                    px[y * size + x] = new Color(1f, 1f, 1f, a * a * 1.4f);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        static Sprite MakeVignette(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f - half) / half;
                    float ny = (y + 0.5f - half) / half;
                    float d = Mathf.Sqrt(nx * nx + ny * ny);
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.48f, 1.32f, d));
                    px[y * size + x] = new Color(0f, 0f, 0f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        static Sprite MakeTriangle(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = Mathf.Abs(x + 0.5f - size * 0.5f) / (size * 0.5f);
                    float ny = (y + 0.5f) / size;
                    float a = Mathf.Clamp01((ny * 1.15f) - nx);
                    px[y * size + x] = new Color(1f, 1f, 1f, a * 1.6f);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        static Sprite MakeGrid(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool line = x % (size / 2) == 0 || y % (size / 2) == 0;
                    px[y * size + x] = new Color(1f, 1f, 1f, line ? 0.055f : 0f);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            tex.wrapMode = TextureWrapMode.Repeat;
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        static Sprite MakeCorner(int size, int thickness)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool armV = x < thickness;
                    bool armH = y > size - thickness - 1;
                    px[y * size + x] = new Color(1f, 1f, 1f, armV || armH ? 1f : 0f);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            tex.wrapMode = TextureWrapMode.Clamp;
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        public static Canvas CreateCanvas(string name, Transform parent, Vector2 sizePixels, float worldScale, int sortingOrder)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            if (parent != null) go.transform.SetParent(parent, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = PlayerRig.Camera;
            canvas.sortingOrder = sortingOrder;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.dynamicPixelsPerUnit = 4f;
            scaler.referencePixelsPerUnit = 100f;
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = sizePixels;
            rt.localScale = Vector3.one * worldScale;
            return canvas;
        }

        public static RectTransform Rect(GameObject go)
        {
            var rt = go.GetComponent<RectTransform>();
            if (rt == null) rt = go.AddComponent<RectTransform>();
            return rt;
        }

        public static Image Image(Transform parent, Sprite sprite, Color color, Vector2 size, Vector2 pos)
        {
            var go = new GameObject("Image", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.type = sprite != null && sprite.border.sqrMagnitude > 0f ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            img.raycastTarget = false;
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            return img;
        }

        public static TextMeshProUGUI Text(Transform parent, string text, float fontSize, Color color,
            TextAlignmentOptions alignment = TextAlignmentOptions.Left, Vector2 size = default, Vector2 pos = default)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            if (Font != null) tmp.font = Font;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.raycastTarget = false;
            tmp.richText = true;
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = size == default ? new Vector2(400f, 60f) : size;
            rt.anchoredPosition = pos;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            return tmp;
        }

        public static Button Button(Transform parent, string label, Vector2 size, Vector2 pos, Action onClick,
            float fontSize = 22f, Color? bg = null)
        {
            var go = new GameObject("Button_" + label, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);

            var img = go.GetComponent<Image>();
            img.sprite = RoundedSprite;
            img.type = UnityEngine.UI.Image.Type.Sliced;
            img.color = bg ?? new Color(0.1f, 0.18f, 0.26f, 0.95f);
            img.raycastTarget = true;

            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.25f, 1.35f, 1.45f, 1f);
            colors.pressedColor = new Color(0.8f, 0.9f, 1f, 1f);
            colors.selectedColor = Color.white;
            colors.fadeDuration = 0.08f;
            btn.colors = colors;
            if (onClick != null) btn.onClick.AddListener(() => onClick());

            var text = Text(go.transform, label, fontSize, TextMain, TextAlignmentOptions.Center, size, Vector2.zero);
            text.raycastTarget = false;

            // 视线驻留进度条：位于按钮底部，点击前逐渐充满
            var track = Image(go.transform, WhiteSprite, new Color(0.35f, 0.92f, 1f, 0.12f),
                new Vector2(size.x - 16f, 4f), new Vector2(0f, -size.y * 0.5f + 6f));
            var fill = Image(track.transform, WhiteSprite, Accent, new Vector2(size.x - 16f, 4f), Vector2.zero);
            fill.type = UnityEngine.UI.Image.Type.Filled;
            fill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            fill.fillAmount = 0f;
            track.gameObject.SetActive(false);

            var ui = go.AddComponent<SolarUiButton>();
            ui.ProgressTrack = track.gameObject;
            ui.ProgressFill = fill;
            return btn;
        }
    }

    /// <summary>世界空间 UI 按钮：由 SolarUiRaycaster 统一做射线命中与点击。</summary>
    public class SolarUiButton : MonoBehaviour
    {
        public static readonly System.Collections.Generic.List<SolarUiButton> All =
            new System.Collections.Generic.List<SolarUiButton>();

        public Image Background;
        public TextMeshProUGUI Label;
        public GameObject ProgressTrack;
        public Image ProgressFill;
        public bool Hovered;
        public bool Enabled = true;
        Color _baseColor;
        Vector3 _baseScale;

        void Awake()
        {
            Background = GetComponent<Image>();
            Label = GetComponentInChildren<TextMeshProUGUI>();
            if (Background != null) _baseColor = Background.color;
            _baseScale = transform.localScale;
        }

        void OnEnable()
        {
            if (!All.Contains(this)) All.Add(this);
        }

        void OnDisable()
        {
            All.Remove(this);
        }

        public void SetBaseColor(Color color)
        {
            _baseColor = color;
            if (Background != null && !Hovered) Background.color = color;
        }

        public void SetEnabled(bool enabled)
        {
            Enabled = enabled;
            if (Label != null) Label.color = enabled ? UIFactory.TextMain : UIFactory.TextDim;
        }

        public void SetHovered(bool hovered)
        {
            Hovered = hovered;
            if (Background != null)
                Background.color = hovered
                    ? new Color(0.16f, 0.42f, 0.55f, 0.98f)
                    : _baseColor;
            transform.localScale = hovered ? _baseScale * 1.04f : _baseScale;
            if (!hovered) SetProgress(0f);
        }

        public void SetProgress(float progress)
        {
            if (ProgressTrack == null) return;
            bool show = progress > 0.001f;
            if (ProgressTrack.activeSelf != show) ProgressTrack.SetActive(show);
            if (show && ProgressFill != null) ProgressFill.fillAmount = progress;
        }
    }
}
