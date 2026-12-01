using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SolarWanderer
{
    /// <summary>HUD：准星、目标信息、天体标签、速度/油门、时间、比例、提示与跃迁充能。</summary>
    public class HudController : MonoBehaviour
    {
        public static HudController Instance { get; private set; }

        Canvas _canvas;
        RectTransform _rect;
        TextMeshProUGUI _targetName, _targetDistance, _scaleText, _speedText, _speedSub, _assistText;
        TextMeshProUGUI _timeText, _timeDate, _hint, _toast, _status, _warpLabel;
        Image _dot, _ring, _hoverRing, _lockRing, _arrow, _vignette;
        Image _throttleFill, _warpFill, _warpBg;
        Canvas _fadeCanvas;
        Image _fadeImage;
        Coroutine _fadeRoutine;

        float _toastTimer;
        string _toastText = "";
        float _toastAlpha;
        float _textTimer;

        const float CanvasWidth = 1100f;
        const float CanvasHeight = 720f;

        void Awake()
        {
            Instance = this;
            Build();
            GameEvents.Toast += OnToast;
        }

        void OnDestroy()
        {
            GameEvents.Toast -= OnToast;
            if (Instance == this) Instance = null;
        }

        void Build()
        {
            var cam = PlayerRig.Camera != null ? PlayerRig.Camera.transform : null;
            _canvas = UIFactory.CreateCanvas("HUD", cam, new Vector2(CanvasWidth, CanvasHeight), 0.0009f, 100);
            _rect = _canvas.GetComponent<RectTransform>();
            if (cam != null) _rect.localPosition = new Vector3(0f, 0f, 0.95f);
            _rect.localRotation = Quaternion.identity;

            var root = _canvas.transform;

            _vignette = UIFactory.Image(root, UIFactory.VignetteSprite, new Color(0f, 0f, 0f, 0f), new Vector2(1700, 1200), Vector2.zero);

            // 准星
            _dot = UIFactory.Image(root, UIFactory.CircleSprite, new Color(0.9f, 0.98f, 1f, 0.9f), new Vector2(6, 6), Vector2.zero);
            _ring = UIFactory.Image(root, UIFactory.CircleRingSprite, new Color(0.35f, 0.92f, 1f, 0.35f), new Vector2(38, 38), Vector2.zero);
            _hoverRing = UIFactory.Image(root, UIFactory.CircleRingSprite, new Color(1f, 1f, 1f, 0.55f), new Vector2(52, 52), Vector2.zero);
            _lockRing = UIFactory.Image(root, UIFactory.CircleRingSprite, new Color(0.35f, 0.92f, 1f, 0.9f), new Vector2(92, 92), Vector2.zero);
            SetActive(_hoverRing, false);
            SetActive(_lockRing, false);

            _targetName = UIFactory.Text(root, "", 27, UIFactory.TextMain, TextAlignmentOptions.Center, new Vector2(700, 36), new Vector2(0, 300));
            _targetDistance = UIFactory.Text(root, "", 20, UIFactory.Accent, TextAlignmentOptions.Center, new Vector2(700, 28), new Vector2(0, 270));
            _status = UIFactory.Text(root, "", 17, UIFactory.Gold, TextAlignmentOptions.Center, new Vector2(700, 24), new Vector2(0, -46));

            _scaleText = UIFactory.Text(root, "探索比例", 18, new Color(0.55f, 0.8f, 0.95f, 0.9f), TextAlignmentOptions.Left, new Vector2(260, 26), new Vector2(-400, 350));

            _speedText = UIFactory.Text(root, "0 m/s", 25, UIFactory.TextMain, TextAlignmentOptions.Left, new Vector2(320, 32), new Vector2(-380, -262));
            _speedSub = UIFactory.Text(root, "0.000 AU/s", 18, UIFactory.TextDim, TextAlignmentOptions.Left, new Vector2(320, 24), new Vector2(-380, -292));
            UIFactory.Image(root, UIFactory.RoundedSprite, new Color(0.1f, 0.2f, 0.28f, 0.7f), new Vector2(264, 10), new Vector2(-380, -318));
            _throttleFill = UIFactory.Image(root, UIFactory.WhiteSprite, new Color(0.35f, 0.92f, 1f, 0.9f), new Vector2(260, 7), new Vector2(-382, -318));
            _throttleFill.type = Image.Type.Filled;
            _throttleFill.fillMethod = Image.FillMethod.Horizontal;
            _throttleFill.fillAmount = 0f;
            _throttleFill.rectTransform.pivot = new Vector2(0f, 0.5f);
            _throttleFill.rectTransform.anchoredPosition = new Vector2(-510, -318);
            _assistText = UIFactory.Text(root, "", 17, UIFactory.Gold, TextAlignmentOptions.Left, new Vector2(320, 22), new Vector2(-380, -342));

            _timeText = UIFactory.Text(root, "", 21, UIFactory.TextMain, TextAlignmentOptions.Right, new Vector2(320, 28), new Vector2(380, -262));
            _timeDate = UIFactory.Text(root, "", 18, UIFactory.TextDim, TextAlignmentOptions.Right, new Vector2(320, 24), new Vector2(380, -292));

            _hint = UIFactory.Text(root, "", 22, new Color(1f, 0.95f, 0.85f, 1f), TextAlignmentOptions.Center, new Vector2(900, 56), new Vector2(0, -176));
            _toast = UIFactory.Text(root, "", 24, UIFactory.Gold, TextAlignmentOptions.Center, new Vector2(900, 40), new Vector2(0, -124));
            _toast.alpha = 0f;

            _warpBg = UIFactory.Image(root, UIFactory.WhiteSprite, new Color(0.2f, 0.35f, 0.45f, 0.55f), new Vector2(260, 8), new Vector2(0, -66));
            _warpFill = UIFactory.Image(root, UIFactory.WhiteSprite, new Color(1f, 0.78f, 0.36f, 1f), new Vector2(256, 6), new Vector2(0, -66));
            _warpFill.type = Image.Type.Filled;
            _warpFill.fillMethod = Image.FillMethod.Horizontal;
            _warpFill.fillAmount = 0f;
            _warpLabel = UIFactory.Text(root, "跃迁充能", 16, UIFactory.Gold, TextAlignmentOptions.Center, new Vector2(260, 22), new Vector2(0, -86));
            SetActive(_warpBg, false);
            SetActive(_warpFill, false);
            SetActive(_warpLabel, false);

            _arrow = UIFactory.Image(root, UIFactory.ArrowSprite, new Color(0.35f, 0.92f, 1f, 0.9f), new Vector2(46, 46), Vector2.zero);
            SetActive(_arrow, false);

            UIFactory.Button(root, "时间面板", new Vector2(116, 36), new Vector2(452, 318),
                () => WristPanel.Instance?.Toggle(), 16f, new Color(0.06f, 0.16f, 0.22f, 0.92f));
            UIFactory.Button(root, "暂停菜单", new Vector2(116, 36), new Vector2(-452, 318),
                () => MenuPanel.Instance?.Toggle(), 16f, new Color(0.06f, 0.16f, 0.22f, 0.92f));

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

        void OnToast(string message, float duration)
        {
            _toastText = message;
            _toastTimer = duration;
        }

        void Update()
        {
            var cam = PlayerRig.Camera;
            var ship = ShipController.Instance;
            var time = TimeService.Instance;
            var targeting = TargetingSystem.Instance;
            var solar = SolarSystemController.Instance;
            if (cam == null || ship == null) return;

            _textTimer -= Time.deltaTime;
            bool refreshText = _textTimer <= 0f;
            if (refreshText) _textTimer = 0.12f;

            bool panelOpen = UiState.AnyOpen;
            bool consoleOpen = ConsoleNavigator.Instance != null && ConsoleNavigator.Instance.IsExpanded;
            _targetName.enabled = !panelOpen;
            _targetDistance.enabled = !panelOpen;
            _status.enabled = !panelOpen;
            _hint.enabled = !panelOpen && !consoleOpen;

            // 准星与锁定
            var locked = targeting != null ? targeting.Locked : null;
            var hovered = targeting != null ? targeting.Hovered : null;

            Color ringColor = locked != null ? UIFactory.Accent : new Color(0.35f, 0.92f, 1f, 0.35f);
            _ring.color = ringColor;
            float ringScale = locked != null ? 1.35f : 1f;
            _ring.rectTransform.localScale = Vector3.one * ringScale;

            if (locked != null)
            {
                Vector3 vp = cam.WorldToViewportPoint(locked.transform.position);
                bool onScreen = vp.z > 0f && vp.x > 0.03f && vp.x < 0.97f && vp.y > 0.04f && vp.y < 0.96f;
                SetActive(_lockRing, onScreen);
                if (onScreen)
                {
                    _lockRing.rectTransform.anchoredPosition = ViewportToCanvas(vp);
                    float pulse = 1f + Mathf.Sin(Time.time * 3f) * 0.05f;
                    _lockRing.rectTransform.localScale = Vector3.one * pulse;
                }
                UpdateOffscreenArrow(vp, cam, locked.transform.position);
            }
            else
            {
                SetActive(_lockRing, false);
                UpdateOffscreenArrow(new Vector3(0.5f, 0.5f, 1f), cam, Vector3.zero, false);
            }

            if (hovered != null && hovered != locked)
            {
                Vector3 vp = cam.WorldToViewportPoint(hovered.transform.position);
                bool onScreen = vp.z > 0f;
                SetActive(_hoverRing, onScreen);
                if (onScreen) _hoverRing.rectTransform.anchoredPosition = ViewportToCanvas(vp);
            }
            else SetActive(_hoverRing, false);

            // 顶部目标信息
            if (locked != null || hovered != null)
            {
                var body = locked != null ? locked : hovered;
                var head = PlayerRig.Head != null ? PlayerRig.Head.position : cam.transform.position;
                _targetName.text = body.Def.NameCn + "  <size=60%><color=#6f9bb6>" + body.Def.NameEn + "</color></size>";
                _targetName.color = locked != null ? UIFactory.TextMain : UIFactory.TextDim;
                _targetDistance.text = InfoPanelController.TypeName(body.Def) + "   ·   " + body.DistanceLabel(head);
            }
            else
            {
                _targetName.text = "";
                _targetDistance.text = "";
            }

            // 状态
            string status = "";
            if (ship.IsWarping) status = "跃迁充能  " + (ship.WarpCharge01 * 100f).ToString("0") + "%";
            else if (ship.IsAutoPiloting)
            {
                string dest = ship.AutoTarget != null ? ship.AutoTarget.Def.NameCn : "太阳系全览视角";
                status = "自动导航中 · 前往 " + dest + "（B 取消）";
            }
            else if (ship.IsAutoOrbiting)
                status = "环绕 " + (ship.AutoTarget != null ? ship.AutoTarget.Def.NameCn : "目标") + " 中 · 操作台查看信息 · 摇杆接管";
            else if (locked != null && targeting != null && targeting.IsScanning)
                status = "扫描中  " + (targeting.ScanProgress01 * 100f).ToString("0") + "%";
            else if (locked != null) status = "目标已锁定 · 右扳机冲刺 / 按住 A 环绕";
            _status.text = status;

            // 跃迁 / 自动导航进度
            bool warping = ship.IsWarping;
            bool navigating = ship.IsAutoPiloting;
            bool showProgress = warping || navigating;
            SetActive(_warpBg, showProgress);
            SetActive(_warpFill, showProgress);
            SetActive(_warpLabel, showProgress);
            if (warping)
            {
                _warpFill.fillAmount = ship.WarpCharge01;
                _warpFill.color = new Color(1f, 0.78f, 0.36f, 1f);
                _warpLabel.color = UIFactory.Gold;
                _warpLabel.text = "跃迁充能";
            }
            else if (navigating)
            {
                _warpFill.fillAmount = ship.AutoPilotProgress01;
                _warpFill.color = new Color(0.35f, 0.92f, 1f, 0.9f);
                _warpLabel.color = UIFactory.Accent;
                _warpLabel.text = "自动导航  " + (ship.AutoPilotProgress01 * 100f).ToString("0") + "%";
            }

            // 速度与时间
            if (refreshText)
            {
                float speed = ship.SpeedMs;
                _speedText.text = speed < 10f ? speed.ToString("0.0") + " m/s" : speed.ToString("0") + " m/s";
                _speedText.text += "   <size=70%><color=#7fa8c4>" + SpeedBandName(speed) + "</color></size>";
                _speedSub.text = (speed / ScaleService.AuToScene).ToString("0.0000") + " AU/s";
                _assistText.text = ship.AssistActive ? "接近辅助 生效" : "";
                _assistText.color = ship.AssistActive ? UIFactory.Gold : UIFactory.TextDim;

                if (time != null)
                {
                    _timeText.text = time.Paused ? "已暂停" : TimeService.SpeedLabels[time.SpeedIndex];
                    _timeDate.text = time.FormatDate();
                    _scaleText.text = ScaleService.Label;
                }
            }
            _throttleFill.fillAmount = Mathf.Lerp(_throttleFill.fillAmount, ship.Throttle, 8f * Time.deltaTime);

            // 暗角（舒适度）
            float vignette = Mathf.Clamp01((ship.SpeedMs - 40f) / 700f) * 0.34f;
            if (ship.IsWarping) vignette = Mathf.Max(vignette, 0.18f + ship.WarpCharge01 * 0.22f);
            if (solar != null && solar.Sun != null)
            {
                float d = Vector3.Distance(ship.transform.position, solar.Sun.transform.position);
                if (d < solar.Sun.VisualRadius * 5f)
                {
                    float heat = 1f - Mathf.InverseLerp(solar.Sun.VisualRadius * 1.6f, solar.Sun.VisualRadius * 5f, d);
                    Color c = Color.Lerp(new Color(0f, 0f, 0f, vignette), new Color(0.55f, 0.06f, 0.03f, 0.5f), heat);
                    _vignette.color = c;
                }
                else _vignette.color = new Color(0f, 0f, 0f, vignette);
            }
            else _vignette.color = new Color(0f, 0f, 0f, vignette);

            // 引导与提示
            _hint.text = TutorialDirector.Instance != null ? TutorialDirector.Instance.CurrentHint : "";

            if (_toastTimer > 0f)
            {
                _toastTimer -= Time.deltaTime;
                _toastAlpha = Mathf.MoveTowards(_toastAlpha, 1f, Time.deltaTime * 6f);
            }
            else
            {
                _toastAlpha = Mathf.MoveTowards(_toastAlpha, 0f, Time.deltaTime * 2.5f);
            }
            _toast.text = _toastText;
            _toast.alpha = _toastAlpha;
        }

        void UpdateOffscreenArrow(Vector3 vp, Camera cam, Vector3 worldPos, bool allow = true)
        {
            if (!allow)
            {
                SetActive(_arrow, false);
                return;
            }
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
            Vector2 pos = dir * k;

            SetActive(_arrow, true);
            _arrow.rectTransform.anchoredPosition = pos;
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f;
            _arrow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        Vector2 ViewportToCanvas(Vector3 vp)
        {
            return new Vector2((vp.x - 0.5f) * CanvasWidth, (vp.y - 0.5f) * CanvasHeight);
        }

        static string SpeedBandName(float speed)
        {
            if (speed < 5f) return "微调";
            if (speed < 60f) return "巡航";
            if (speed < 300f) return "加速";
            return "冲刺";
        }
    }
}
