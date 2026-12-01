using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SolarWanderer
{
    /// <summary>手腕时间面板：暂停、6 档倍率、日期跳转、比例切换与引导重播。</summary>
    public class WristPanel : MonoBehaviour
    {
        public static WristPanel Instance { get; private set; }

        public bool IsOpen => _open;

        Canvas _canvas;
        CanvasGroup _group;
        TextMeshProUGUI _dateText, _speedText;
        Button[] _speedButtons = new Button[6];
        Button _pauseButton;
        TextMeshProUGUI _pauseLabel;
        Button _scaleButton;
        TextMeshProUGUI _scaleLabel;
        bool _open;

        void Awake()
        {
            Instance = this;
            Build();
            SetVisible(false);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Build()
        {
            _canvas = UIFactory.CreateCanvas("WristPanel", null, new Vector2(500, 430), 0.0008f, 50);
            var root = _canvas.transform;
            _group = _canvas.gameObject.AddComponent<CanvasGroup>();

            UIFactory.Image(root, UIFactory.RingSprite, UIFactory.AccentDim, new Vector2(500, 430), Vector2.zero);
            UIFactory.Image(root, UIFactory.RoundedSprite, UIFactory.PanelBg, new Vector2(490, 420), Vector2.zero);

            UIFactory.Text(root, "时间控制", 30, UIFactory.TextMain, TextAlignmentOptions.Left, new Vector2(420, 36), new Vector2(0, 178));
            _dateText = UIFactory.Text(root, "", 19, UIFactory.TextDim, TextAlignmentOptions.Left, new Vector2(420, 26), new Vector2(0, 146));
            _speedText = UIFactory.Text(root, "", 30, UIFactory.Accent, TextAlignmentOptions.Center, new Vector2(420, 34), new Vector2(0, 108));

            for (int i = 0; i < 6; i++)
            {
                int index = i;
                float x = (i % 3 - 1) * 155f;
                float y = i < 3 ? 52f : -2f;
                _speedButtons[i] = UIFactory.Button(root, TimeService.SpeedShortLabels[i], new Vector2(140, 46), new Vector2(x, y),
                    () => { if (TimeService.Instance != null) TimeService.Instance.SetSpeedIndex(index); }, 20f);
            }

            _pauseButton = UIFactory.Button(root, "暂停", new Vector2(140, 46), new Vector2(-155, -60),
                () => { TimeService.Instance?.TogglePause(); }, 19f);
            _pauseLabel = _pauseButton.GetComponentInChildren<TextMeshProUGUI>();

            UIFactory.Button(root, "重置视角", new Vector2(140, 46), new Vector2(0, -60),
                () => { ShipController.Instance?.ResetView(); }, 19f);

            _scaleButton = UIFactory.Button(root, "比例：探索", new Vector2(140, 46), new Vector2(155, -60),
                () => { ScaleService.ToggleMode(); GameEvents.RaiseScaleModeChanged(); }, 19f);
            _scaleLabel = _scaleButton.GetComponentInChildren<TextMeshProUGUI>();

            UIFactory.Button(root, "- 1 天", new Vector2(140, 46), new Vector2(-155, -114),
                () => { TimeService.Instance?.ShiftDays(-1); }, 19f);
            UIFactory.Button(root, "今天", new Vector2(140, 46), new Vector2(0, -114),
                () => { TimeService.Instance?.BackToToday(); }, 19f);
            UIFactory.Button(root, "+ 1 天", new Vector2(140, 46), new Vector2(155, -114),
                () => { TimeService.Instance?.ShiftDays(1); }, 19f);

            UIFactory.Button(root, "跳过引导", new Vector2(190, 46), new Vector2(-130, -170),
                () => { TutorialDirector.Instance?.Skip(); }, 19f);
            UIFactory.Button(root, "菜单", new Vector2(120, 46), new Vector2(28, -170),
                () => { MenuPanel.Instance?.Open(); }, 19f);
            UIFactory.Button(root, "关闭", new Vector2(120, 46), new Vector2(160, -170), Close, 19f);
        }

        void SetVisible(bool visible)
        {
            _open = visible;
            UiState.WristOpen = visible;
            UiState.Refresh();
            if (_group != null)
            {
                _group.alpha = visible ? 1f : 0f;
                _group.blocksRaycasts = visible;
                _group.interactable = visible;
            }
            _canvas.gameObject.SetActive(visible);
        }

        public void Toggle()
        {
            if (_open) Close();
            else Open();
        }

        public void Open()
        {
            if (_open) return;
            MenuPanel.Instance?.Close();
            InfoPanelController.Instance?.Close();
            SetVisible(true);
            PlaceNow();
            AudioDirector.PlayClickStatic();
        }

        void PlaceNow()
        {
            var head = PlayerRig.Head;
            if (head == null) return;
            var left = PlayerRig.LeftHand;
            bool handTracked = left != null && left.gameObject.activeInHierarchy && !PlayerRig.DesktopMode;
            Vector3 pos;
            if (handTracked)
            {
                Vector3 anchor = left.position + Vector3.up * 0.16f + left.right * -0.04f;
                Vector3 toHead = head.position - anchor;
                pos = anchor + toHead.normalized * 0.16f;
            }
            else
            {
                pos = head.position + head.forward * 0.75f - head.right * 0.12f - head.up * 0.14f;
            }
            _canvas.transform.position = pos;
            Vector3 toCamera = head.position - pos;
            if (toCamera.sqrMagnitude > 0.001f)
                _canvas.transform.rotation = Quaternion.LookRotation(-toCamera.normalized, head.up);
        }

        public void Close()
        {
            if (!_open) return;
            SetVisible(false);
        }

        void Update()
        {
            if (!_open) return;
            var time = TimeService.Instance;
            if (time == null) return;

            var head = PlayerRig.Head;
            if (head == null) return;

            var left = PlayerRig.LeftHand;
            bool handTracked = left != null && left.gameObject.activeInHierarchy && !PlayerRig.DesktopMode;
            if (handTracked)
            {
                Vector3 anchor = left.position + Vector3.up * 0.16f + left.right * -0.04f;
                Vector3 toHead = head.position - anchor;
                Vector3 desired = anchor + toHead.normalized * 0.16f;
                _canvas.transform.position = Vector3.Lerp(_canvas.transform.position, desired, 1f - Mathf.Exp(-12f * Time.deltaTime));
            }
            else
            {
                Vector3 desired = head.position + head.forward * 0.75f - head.right * 0.12f - head.up * 0.14f;
                _canvas.transform.position = Vector3.Lerp(_canvas.transform.position, desired, 1f - Mathf.Exp(-12f * Time.deltaTime));
            }
            Vector3 toCamera = head.position - _canvas.transform.position;
            if (toCamera.sqrMagnitude > 0.001f)
                _canvas.transform.rotation = Quaternion.LookRotation(-toCamera.normalized, head.up);

            _dateText.text = time.FormatDate();
            _speedText.text = time.Paused ? "已暂停" : TimeService.SpeedLabels[time.SpeedIndex];
            _pauseLabel.text = time.Paused ? "继续" : "暂停";
            _scaleLabel.text = "比例：" + (ScaleService.Mode == ScaleMode.Exploration ? "探索" : "真实");

            for (int i = 0; i < 6; i++)
            {
                var visual = _speedButtons[i].GetComponent<SolarUiButton>();
                bool active = !time.Paused && time.SpeedIndex == i;
                if (!visual.Hovered)
                {
                    visual.SetBaseColor(active
                        ? new Color(0.08f, 0.34f, 0.42f, 0.98f)
                        : new Color(0.1f, 0.18f, 0.26f, 0.95f));
                }
                var label = _speedButtons[i].GetComponentInChildren<TextMeshProUGUI>();
                if (label != null) label.color = active ? UIFactory.Accent : UIFactory.TextMain;
            }

            if (PlayerInput.Instance != null && PlayerInput.Instance.SecondaryRightPressed)
                Close();
        }
    }
}
