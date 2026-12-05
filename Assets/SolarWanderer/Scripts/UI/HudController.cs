using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace SolarWanderer
{
    /// <summary>
    /// 视野准星：只保留瞄准点、悬停/锁定圈与屏幕外指示箭头。
    /// 所有文字信息与操作按钮都在座舱屏幕上，不再跟随头部浮动。
    /// </summary>
    public class HudController : MonoBehaviour
    {
        public static HudController Instance { get; private set; }

        Canvas _canvas;
        Image _dot, _ring, _hoverRing, _lockRing, _arrow, _vignette;
        Canvas _fadeCanvas;
        Image _fadeImage;
        Coroutine _fadeRoutine;

        const float CanvasWidth = 1100f;
        const float CanvasHeight = 720f;

        void Awake()
        {
            Instance = this;
            Build();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Build()
        {
            var cam = PlayerRig.Camera != null ? PlayerRig.Camera.transform : null;
            _canvas = UIFactory.CreateCanvas("HUD", cam, new Vector2(CanvasWidth, CanvasHeight), 0.0009f, 100);
            var rect = _canvas.GetComponent<RectTransform>();
            if (cam != null) rect.localPosition = new Vector3(0f, 0f, 0.95f);
            rect.localRotation = Quaternion.identity;

            var root = _canvas.transform;
            _vignette = UIFactory.Image(root, UIFactory.VignetteSprite, new Color(0f, 0f, 0f, 0f), new Vector2(1700, 1200), Vector2.zero);

            _dot = UIFactory.Image(root, UIFactory.CircleSprite, new Color(0.9f, 0.98f, 1f, 0.9f), new Vector2(6, 6), Vector2.zero);
            _ring = UIFactory.Image(root, UIFactory.CircleRingSprite, new Color(0.35f, 0.92f, 1f, 0.35f), new Vector2(38, 38), Vector2.zero);
            _hoverRing = UIFactory.Image(root, UIFactory.CircleRingSprite, new Color(1f, 1f, 1f, 0.55f), new Vector2(52, 52), Vector2.zero);
            _lockRing = UIFactory.Image(root, UIFactory.CircleRingSprite, new Color(0.35f, 0.92f, 1f, 0.9f), new Vector2(92, 92), Vector2.zero);
            SetActive(_hoverRing, false);
            SetActive(_lockRing, false);

            _arrow = UIFactory.Image(root, UIFactory.ArrowSprite, new Color(0.35f, 0.92f, 1f, 0.9f), new Vector2(46, 46), Vector2.zero);
            SetActive(_arrow, false);

            _fadeCanvas = UIFactory.CreateCanvas("Warp Fade", cam, new Vector2(2600, 2600), 0.001f, 500);
            var fadeRect = _fadeCanvas.GetComponent<RectTransform>();
            fadeRect.localPosition = new Vector3(0f, 0f, 0.12f);
            fadeRect.localRotation = Quaternion.identity;
            _fadeImage = UIFactory.Image(_fadeCanvas.transform, UIFactory.WhiteSprite,
                new Color(0f, 0f, 0f, 0f), new Vector2(2600, 2600), Vector2.zero);
            _fadeImage.raycastTarget = false;
            _fadeCanvas.gameObject.SetActive(false);
        }

        /// <summary>黑场过渡：中点执行瞬移，结束后淡出。</summary>
        public void PlayWarpFade(Action midpoint)
        {
            if (_fadeCanvas == null)
            {
                midpoint?.Invoke();
                return;
            }
            if (_fadeRoutine != null) StopCoroutine(_fadeRoutine);
            _fadeRoutine = StartCoroutine(WarpFadeRoutine(midpoint));
        }

        IEnumerator WarpFadeRoutine(Action midpoint)
        {
            _fadeCanvas.gameObject.SetActive(true);
            SetFadeAlpha(0f);

            float t = 0f;
            const float inDuration = 0.18f;
            while (t < inDuration)
            {
                t += Time.unscaledDeltaTime;
                SetFadeAlpha(Mathf.Clamp01(t / inDuration));
                yield return null;
            }

            SetFadeAlpha(1f);
            midpoint?.Invoke();
            yield return new WaitForSecondsRealtime(0.08f);

            t = 0f;
            const float outDuration = 0.32f;
            while (t < outDuration)
            {
                t += Time.unscaledDeltaTime;
                SetFadeAlpha(1f - Mathf.Clamp01(t / outDuration));
                yield return null;
            }

            SetFadeAlpha(0f);
            _fadeCanvas.gameObject.SetActive(false);
            _fadeRoutine = null;
        }

        void SetFadeAlpha(float alpha)
        {
            if (_fadeImage == null) return;
            var c = _fadeImage.color;
            c.a = alpha;
            _fadeImage.color = c;
        }

        static void SetActive(Graphic g, bool active)
        {
            if (g != null) g.gameObject.SetActive(active);
        }

        void Update()
        {
            var cam = PlayerRig.Camera;
            var ship = ShipController.Instance;
            var targeting = TargetingSystem.Instance;
            var solar = SolarSystemController.Instance;
            if (cam == null || ship == null) return;

            var locked = targeting != null ? targeting.Locked : null;
            var hovered = targeting != null ? targeting.Hovered : null;

            _ring.color = locked != null ? UIFactory.Accent : new Color(0.35f, 0.92f, 1f, 0.35f);
            _ring.rectTransform.localScale = Vector3.one * (locked != null ? 1.35f : 1f);

            if (locked != null)
            {
                Vector3 vp = cam.WorldToViewportPoint(locked.transform.position);
                bool onScreen = vp.z > 0f && vp.x > 0.03f && vp.x < 0.97f && vp.y > 0.04f && vp.y < 0.96f;
                SetActive(_lockRing, onScreen);
                if (onScreen)
                {
                    _lockRing.rectTransform.anchoredPosition = ViewportToCanvas(vp);
                    _lockRing.rectTransform.localScale = Vector3.one * (1f + Mathf.Sin(Time.time * 3f) * 0.05f);
                }
                UpdateOffscreenArrow(vp, cam, locked.transform.position);
            }
            else
            {
                SetActive(_lockRing, false);
                SetActive(_arrow, false);
            }

            if (hovered != null && hovered != locked)
            {
                Vector3 vp = cam.WorldToViewportPoint(hovered.transform.position);
                bool onScreen = vp.z > 0f;
                SetActive(_hoverRing, onScreen);
                if (onScreen) _hoverRing.rectTransform.anchoredPosition = ViewportToCanvas(vp);
            }
            else SetActive(_hoverRing, false);

            // 暗角（舒适度）
            float vignette = Mathf.Clamp01((ship.SpeedMs - 40f) / 700f) * 0.34f;
            if (ship.IsWarping) vignette = Mathf.Max(vignette, 0.18f + ship.WarpCharge01 * 0.22f);
            if (solar != null && solar.Sun != null)
            {
                float d = Vector3.Distance(ship.transform.position, solar.Sun.transform.position);
                if (d < solar.Sun.VisualRadius * 5f)
                {
                    float heat = 1f - Mathf.InverseLerp(solar.Sun.VisualRadius * 1.6f, solar.Sun.VisualRadius * 5f, d);
                    _vignette.color = Color.Lerp(new Color(0f, 0f, 0f, vignette), new Color(0.55f, 0.06f, 0.03f, 0.5f), heat);
                    return;
                }
            }
            _vignette.color = new Color(0f, 0f, 0f, vignette);
        }

        void UpdateOffscreenArrow(Vector3 vp, Camera cam, Vector3 worldPos)
        {
            bool onScreen = vp.z > 0f && vp.x > 0.06f && vp.x < 0.94f && vp.y > 0.07f && vp.y < 0.93f;
            if (onScreen)
            {
                SetActive(_arrow, false);
                return;
            }

            Vector3 local = cam.transform.InverseTransformPoint(worldPos);
            Vector2 dir = new Vector2(local.x, local.y);
            if (dir.sqrMagnitude < 0.0001f) dir = Vector2.up;
            dir.Normalize();

            float halfW = CanvasWidth * 0.5f - 80f;
            float halfH = CanvasHeight * 0.5f - 80f;
            float kx = Mathf.Abs(dir.x) > 0.001f ? halfW / Mathf.Abs(dir.x) : float.MaxValue;
            float ky = Mathf.Abs(dir.y) > 0.001f ? halfH / Mathf.Abs(dir.y) : float.MaxValue;
            float k = Mathf.Min(kx, ky);

            SetActive(_arrow, true);
            _arrow.rectTransform.anchoredPosition = dir * k;
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f;
            _arrow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        Vector2 ViewportToCanvas(Vector3 vp)
        {
            return new Vector2((vp.x - 0.5f) * CanvasWidth, (vp.y - 0.5f) * CanvasHeight);
        }
    }
}
