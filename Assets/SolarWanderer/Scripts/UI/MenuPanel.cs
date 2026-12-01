using TMPro;
using UnityEngine;

namespace SolarWanderer
{
    /// <summary>暂停菜单：继续、回到地球轨道、重置视角、比例切换、引导重播。</summary>
    public class MenuPanel : MonoBehaviour
    {
        public static MenuPanel Instance { get; private set; }

        public bool IsOpen => _open;

        Canvas _canvas;
        CanvasGroup _group;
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
            _canvas = UIFactory.CreateCanvas("MenuPanel", null, new Vector2(640, 440), 0.001f, 60);
            var root = _canvas.transform;
            _group = _canvas.gameObject.AddComponent<CanvasGroup>();

            UIFactory.Image(root, UIFactory.RingSprite, UIFactory.AccentDim, new Vector2(640, 440), Vector2.zero);
            UIFactory.Image(root, UIFactory.RoundedSprite, UIFactory.PanelBg, new Vector2(630, 430), Vector2.zero);

            UIFactory.Text(root, "暂停菜单", 34, UIFactory.TextMain, TextAlignmentOptions.Center, new Vector2(520, 40), new Vector2(0, 168));
            UIFactory.Image(root, UIFactory.WhiteSprite, new Color(0.35f, 0.92f, 1f, 0.22f), new Vector2(540, 2), new Vector2(0, 142));

            UIFactory.Button(root, "继续", new Vector2(230, 58), new Vector2(-140, 84), Close, 22f,
                new Color(0.07f, 0.28f, 0.36f, 0.98f));
            UIFactory.Button(root, "回到地球轨道", new Vector2(230, 58), new Vector2(140, 84), () =>
            {
                var earth = SolarSystemController.Instance?.Get("earth");
                if (earth != null)
                {
                    ShipController.Instance?.TeleportTo(earth, 20f);
                    TargetingSystem.Instance?.SetLocked(earth);
                    Close();
                }
            }, 21f);

            UIFactory.Button(root, "重置视角", new Vector2(230, 58), new Vector2(-140, 12), () =>
            {
                ShipController.Instance?.ResetView();
                Close();
            }, 21f);

            UIFactory.Button(root, "切换比例", new Vector2(230, 58), new Vector2(140, 12), () =>
            {
                ScaleService.ToggleMode();
                GameEvents.RaiseScaleModeChanged();
                GameEvents.ShowToast("已切换为 " + ScaleService.Label, 2f);
            }, 21f);

            UIFactory.Button(root, "重新播放引导", new Vector2(230, 58), new Vector2(-140, -60), () =>
            {
                TutorialDirector.Instance?.Restart();
                Close();
            }, 21f);

            UIFactory.Button(root, "关闭菜单", new Vector2(230, 58), new Vector2(140, -60), Close, 21f);

            UIFactory.Text(root,
                "左摇杆 移动 · 右摇杆 转向 · 右扳机 冲刺 · 左扳机 刹车\n" +
                "左握把 微调 · 右握把 锁定 · A 信息 · B 关闭 · Menu 时间面板\n" +
                "<size=86%><color=#5f7c92>行星贴图：Solar System Scope (CC BY 4.0) / NASA</color></size>",
                16, UIFactory.TextDim, TextAlignmentOptions.Center, new Vector2(560, 62), new Vector2(0, -150));
        }

        void SetVisible(bool visible)
        {
            _open = visible;
            UiState.MenuOpen = visible;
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
            WristPanel.Instance?.Close();
            InfoPanelController.Instance?.Close();
            SetVisible(true);
            PlaceNow();
            AudioDirector.PlayClickStatic();
        }

        void PlaceNow()
        {
            var head = PlayerRig.Head;
            if (head == null) return;
            Vector3 pos = head.position + head.forward * 1.25f;
            _canvas.transform.position = pos;
            Vector3 toHead = head.position - pos;
            if (toHead.sqrMagnitude > 0.001f)
                _canvas.transform.rotation = Quaternion.LookRotation(-toHead.normalized, Vector3.up);
        }

        public void Close()
        {
            if (!_open) return;
            SetVisible(false);
        }

        void Update()
        {
            if (!_open) return;
            var head = PlayerRig.Head;
            if (head == null) return;
            Vector3 desired = head.position + head.forward * 1.25f;
            _canvas.transform.position = Vector3.Lerp(_canvas.transform.position, desired, 1f - Mathf.Exp(-10f * Time.deltaTime));
            Vector3 toHead = head.position - _canvas.transform.position;
            if (toHead.sqrMagnitude > 0.001f)
                _canvas.transform.rotation = Quaternion.LookRotation(-toHead.normalized, Vector3.up);

            if (PlayerInput.Instance != null &&
                (PlayerInput.Instance.MenuLeftPressed || PlayerInput.Instance.SecondaryRightPressed))
                Close();
        }
    }
}
