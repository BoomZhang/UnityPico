using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SolarWanderer
{
    /// <summary>座舱三块屏幕的安装位（根空间）。CockpitBuilder 用它生成屏幕外壳。</summary>
    public static class CockpitScreens
    {
        public const float Scale = 0.001f;

        // 主屏立在操作台弧面内侧：底边半径 1.15 m（操作台内侧面半径约 1.21 m），顶边低于视平线
        public static readonly Vector2 MainSize = new Vector2(920f, 480f);
        public static readonly Vector3 MainPos = new Vector3(0f, 1.15f, 1.13f);
        public static readonly Vector3 MainEuler = new Vector3(20f, 0f, 0f);

        // 侧屏贴在左右舱壁内侧（舱壁内表面 x = ±1.305）
        public static readonly Vector2 SideSize = new Vector2(720f, 600f);
        public static readonly Vector3 LeftPos = new Vector3(-1.27f, 1.60f, 0.72f);
        public static readonly Vector3 LeftEuler = new Vector3(0f, -90f, 0f);
        public static readonly Vector3 RightPos = new Vector3(1.27f, 1.60f, 0.72f);
        public static readonly Vector3 RightEuler = new Vector3(0f, 90f, 0f);

        // 全景悬浮球：位于主屏下方、靠近座位，不随座舱与面板隐藏
        public static readonly Vector3 OrbPos = new Vector3(0f, 1.016f, 0.678f);
        public const float OrbRadius = 0.06f;
    }

    /// <summary>
    /// 座舱屏幕系统：全部信息与操作都固定在舱内屏幕上。
    /// 中央主屏承载操作（天体导航 / 时间控制 / 系统设置），
    /// 左右侧屏常驻飞行状态与目标资料，视野中央不再出现任何文字面板。
    /// 主屏下方的悬浮球用于切换全景模式，始终可见。
    /// </summary>
    public class CockpitConsole : MonoBehaviour
    {
        public static CockpitConsole Instance { get; private set; }

        const int MoonSlots = 4;
        const int TabCount = 3;

        static readonly Color ButtonColor = new Color(0.1f, 0.18f, 0.26f, 0.95f);
        static readonly Color ButtonActive = new Color(0.07f, 0.34f, 0.42f, 0.98f);
        static readonly Color ButtonDisabled = new Color(0.055f, 0.085f, 0.115f, 0.75f);
        static readonly string[] TabNames = { "天体导航", "时间控制", "系统设置" };

        Canvas _main, _left, _right;
        GameObject[] _tabRoots;
        Button[] _tabButtons;
        TextMeshProUGUI[] _tabLabels;
        int _tab;

        // 主屏状态栏 / 底部提示
        TextMeshProUGUI _speedText, _stateText, _timeText, _hintText, _toastText;
        Image _progressFill;

        // 天体导航页
        Button[] _bodyButtons;
        TextMeshProUGUI[] _bodyLabels;
        CelestialBody[] _bodyBodies;
        Button[] _moonButtons;
        TextMeshProUGUI[] _moonButtonLabels;
        CelestialBody[] _moonBodies;
        TextMeshProUGUI _moonLabel;
        Button _warpButton, _lockButton, _overviewButton, _stopButton;
        TextMeshProUGUI _warpLabel, _lockLabel, _stopLabel;

        // 时间控制页
        TextMeshProUGUI _dateText, _speedLabel;
        Button[] _speedButtons;
        Button _pauseButton;
        TextMeshProUGUI _pauseLabel;

        // 系统设置页
        Button _scaleButton;
        TextMeshProUGUI _scaleLabel, _verticalLabel;

        // 左侧屏：飞行状态
        TextMeshProUGUI _lSpeed, _lSpeedSub, _lTime, _lDate, _lScale, _lState, _lHint, _lToast;
        Image _lThrottleFill, _lProgressFill;

        // 右侧屏：目标资料
        TextMeshProUGUI _rTitle, _rSubtitle, _rState, _rScan, _rStats, _rAtmo, _rFacts;

        CelestialBody _target;
        bool _panorama;
        float _refreshTimer;
        float _toastTimer;
        string _toastMessage = "";
        float _toastAlpha;

        void Awake()
        {
            Instance = this;
            GameEvents.Toast += OnToast;
            BuildMain();
            BuildLeft();
            BuildRight();
            BuildOrb();
            SetTab(0);
        }

        void OnDestroy()
        {
            GameEvents.Toast -= OnToast;
            if (Instance == this) Instance = null;
        }

        // ---------------------------------------------------------------- 构建

        void BuildMain()
        {
            _main = UIFactory.CreateCanvas("CockpitMainScreen", PlayerRig.Root,
                CockpitScreens.MainSize, CockpitScreens.Scale, 40);
            var rt = _main.GetComponent<RectTransform>();
            rt.localPosition = CockpitScreens.MainPos;
            rt.localRotation = Quaternion.Euler(CockpitScreens.MainEuler);

            var root = _main.transform;
            BuildFrame(root, CockpitScreens.MainSize);

            // 顶部状态栏
            UIFactory.Image(root, UIFactory.RoundedSprite, new Color(0.028f, 0.062f, 0.09f, 0.95f),
                new Vector2(878, 40), new Vector2(0, 204));
            _speedText = UIFactory.Text(root, "", 19, UIFactory.TextMain, TextAlignmentOptions.Left,
                new Vector2(220, 28), new Vector2(-320, 204));
            _stateText = UIFactory.Text(root, "", 17, UIFactory.Gold, TextAlignmentOptions.Center,
                new Vector2(400, 28), new Vector2(0, 204));
            _timeText = UIFactory.Text(root, "", 17, UIFactory.TextMain, TextAlignmentOptions.Right,
                new Vector2(220, 28), new Vector2(320, 204));
            UIFactory.Image(root, UIFactory.WhiteSprite, new Color(0.35f, 0.92f, 1f, 0.12f),
                new Vector2(878, 3), new Vector2(0, 182));
            _progressFill = UIFactory.Image(root, UIFactory.WhiteSprite, UIFactory.Accent,
                new Vector2(878, 3), new Vector2(0, 182));
            _progressFill.type = UnityEngine.UI.Image.Type.Filled;
            _progressFill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            _progressFill.fillAmount = 0f;

            // 分页标签
            _tabRoots = new GameObject[TabCount];
            _tabButtons = new Button[TabCount];
            _tabLabels = new TextMeshProUGUI[TabCount];
            for (int i = 0; i < TabCount; i++)
            {
                int index = i;
                float x = -290f + i * 290f;
                _tabButtons[i] = UIFactory.Button(root, TabNames[i], new Vector2(270, 34), new Vector2(x, 150),
                    () => SetTab(index), 18f, ButtonColor);
                _tabLabels[i] = _tabButtons[i].GetComponentInChildren<TextMeshProUGUI>();
                var tabRoot = new GameObject("Tab_" + TabNames[i], typeof(RectTransform));
                tabRoot.transform.SetParent(root, false);
                _tabRoots[i] = tabRoot;
            }

            BuildNavTab(_tabRoots[0].transform);
            BuildTimeTab(_tabRoots[1].transform);
            BuildSystemTab(_tabRoots[2].transform);

            // 底部提示行
            UIFactory.Image(root, UIFactory.WhiteSprite, new Color(0.35f, 0.92f, 1f, 0.12f),
                new Vector2(878, 1), new Vector2(0, -198));
            _hintText = UIFactory.Text(root, "", 16, new Color(1f, 0.95f, 0.85f, 1f), TextAlignmentOptions.Left,
                new Vector2(560, 24), new Vector2(-158, -214));
            _toastText = UIFactory.Text(root, "", 16, UIFactory.Gold, TextAlignmentOptions.Right,
                new Vector2(300, 24), new Vector2(288, -214));
            _toastText.alpha = 0f;
        }

        static void BuildFrame(Transform root, Vector2 size, string title = null, string subtitle = null)
        {
            UIFactory.Image(root, UIFactory.RingSprite, new Color(0.35f, 0.92f, 1f, 0.2f), size + new Vector2(20, 20), Vector2.zero);
            UIFactory.Image(root, UIFactory.RoundedSprite, new Color(0.055f, 0.075f, 0.1f, 0.99f), size + new Vector2(10, 10), Vector2.zero);
            UIFactory.Image(root, UIFactory.RoundedSprite, new Color(0.014f, 0.032f, 0.052f, 0.98f), size - new Vector2(26, 26), Vector2.zero);
            var grid = UIFactory.Image(root, UIFactory.GridSprite, new Color(0.35f, 0.7f, 0.9f, 0.09f), size - new Vector2(42, 42), Vector2.zero);
            grid.type = Image.Type.Tiled;

            if (string.IsNullOrEmpty(title)) return;
            float top = size.y * 0.5f - 30f;
            UIFactory.Text(root, title, 15, UIFactory.Accent, TextAlignmentOptions.Left,
                new Vector2(300, 20), new Vector2(-size.x * 0.5f + 160f, top));
            var sub = UIFactory.Text(root, subtitle, 9, new Color(0.45f, 0.72f, 0.85f, 1f), TextAlignmentOptions.Right,
                new Vector2(320, 14), new Vector2(size.x * 0.5f - 190f, top));
            sub.characterSpacing = 1.4f;
        }

        void BuildNavTab(Transform root)
        {
            var solar = SolarSystemController.Instance;
            var entries = new List<CelestialBody>();
            if (solar != null)
                foreach (var body in solar.Bodies)
                    if (body.Def.Type != BodyType.Moon) entries.Add(body);

            _bodyButtons = new Button[entries.Count];
            _bodyLabels = new TextMeshProUGUI[entries.Count];
            _bodyBodies = entries.ToArray();

            for (int i = 0; i < entries.Count; i++)
            {
                int index = i;
                float x = i % 2 == 0 ? -300f : -80f;
                float y = 108f - (i / 2) * 46f;
                var button = UIFactory.Button(root, entries[i].Def.NameCn, new Vector2(204, 40),
                    new Vector2(x, y), () => Select(_bodyBodies[index]), 19f, ButtonColor);
                _bodyButtons[i] = button;
                _bodyLabels[i] = button.GetComponentInChildren<TextMeshProUGUI>();
                _bodyLabels[i].text = "<color=#5d8499>" + (i + 1).ToString("00") + "</color>  " + entries[i].Def.NameCn;
            }

            _moonLabel = UIFactory.Text(root, "", 15, UIFactory.TextDim, TextAlignmentOptions.Left,
                new Vector2(80, 24), new Vector2(-400, -150));
            _moonButtons = new Button[MoonSlots];
            _moonButtonLabels = new TextMeshProUGUI[MoonSlots];
            _moonBodies = new CelestialBody[MoonSlots];
            for (int i = 0; i < MoonSlots; i++)
            {
                int index = i;
                var button = UIFactory.Button(root, "", new Vector2(120, 38),
                    new Vector2(-300 + i * 128, -150), () =>
                    {
                        var moon = _moonBodies[index];
                        if (moon != null) Select(moon);
                    }, 16f, ButtonColor);
                _moonButtons[i] = button;
                _moonButtonLabels[i] = button.GetComponentInChildren<TextMeshProUGUI>();
                button.gameObject.SetActive(false);
            }

            _warpButton = UIFactory.Button(root, "跃迁", new Vector2(300, 46), new Vector2(290, 108),
                () => { if (_target != null) ShipController.Instance?.StartWarp(_target); }, 21f, ButtonActive);
            _warpLabel = _warpButton.GetComponentInChildren<TextMeshProUGUI>();

            _lockButton = UIFactory.Button(root, "锁定目标", new Vector2(300, 46), new Vector2(290, 54),
                ToggleLock, 20f, ButtonColor);
            _lockLabel = _lockButton.GetComponentInChildren<TextMeshProUGUI>();

            _overviewButton = UIFactory.Button(root, "全览视角", new Vector2(300, 46), new Vector2(290, 0),
                FlyOverview, 20f, ButtonColor);
            _stopButton = UIFactory.Button(root, "停止环绕", new Vector2(300, 46), new Vector2(290, -54),
                () => ShipController.Instance?.StopAutoOrbit(), 20f, ButtonColor);
            _stopLabel = _stopButton.GetComponentInChildren<TextMeshProUGUI>();
            UIFactory.Text(root, "选择天体后飞船自动前往并环绕\n准星对准按钮约 1 秒自动点击", 14, UIFactory.TextDim,
                TextAlignmentOptions.Center, new Vector2(300, 44), new Vector2(290, -110));
        }

        void BuildTimeTab(Transform root)
        {
            _dateText = UIFactory.Text(root, "", 24, UIFactory.TextMain, TextAlignmentOptions.Center,
                new Vector2(600, 30), new Vector2(0, 110));
            _speedLabel = UIFactory.Text(root, "", 20, UIFactory.Accent, TextAlignmentOptions.Center,
                new Vector2(600, 26), new Vector2(0, 76));

            _speedButtons = new Button[TimeService.SpeedShortLabels.Length];
            for (int i = 0; i < _speedButtons.Length; i++)
            {
                int index = i;
                float x = (i % 3 - 1) * 216f;
                float y = i < 3 ? 26f : -24f;
                _speedButtons[i] = UIFactory.Button(root, TimeService.SpeedShortLabels[i], new Vector2(196, 44),
                    new Vector2(x, y), () => TimeService.Instance?.SetSpeedIndex(index), 20f, ButtonColor);
            }

            UIFactory.Button(root, "- 1 天", new Vector2(196, 44), new Vector2(-324, -88),
                () => TimeService.Instance?.ShiftDays(-1), 20f, ButtonColor);
            UIFactory.Button(root, "今天", new Vector2(196, 44), new Vector2(-108, -88),
                () => TimeService.Instance?.BackToToday(), 20f, ButtonColor);
            UIFactory.Button(root, "+ 1 天", new Vector2(196, 44), new Vector2(108, -88),
                () => TimeService.Instance?.ShiftDays(1), 20f, ButtonColor);
            _pauseButton = UIFactory.Button(root, "暂停", new Vector2(196, 44), new Vector2(324, -88),
                () => TimeService.Instance?.TogglePause(), 20f, ButtonColor);
            _pauseLabel = _pauseButton.GetComponentInChildren<TextMeshProUGUI>();

            UIFactory.Text(root, "时间倍率会在接近天体时自动降低", 14, UIFactory.TextDim,
                TextAlignmentOptions.Center, new Vector2(600, 24), new Vector2(0, -150));
        }

        void BuildSystemTab(Transform root)
        {
            UIFactory.Button(root, "回到地球轨道", new Vector2(400, 50), new Vector2(-210, 96), () =>
            {
                var earth = SolarSystemController.Instance?.Get("earth");
                if (earth == null) return;
                ShipController.Instance?.TeleportTo(earth, 20f);
                TargetingSystem.Instance?.SetLocked(earth);
            }, 20f, ButtonColor);

            UIFactory.Button(root, "重置视角", new Vector2(400, 50), new Vector2(210, 96),
                () => ShipController.Instance?.ResetView(), 20f, ButtonColor);

            _scaleButton = UIFactory.Button(root, "比例：探索", new Vector2(400, 50), new Vector2(-210, 36),
                () => { ScaleService.ToggleMode(); GameEvents.RaiseScaleModeChanged(); }, 20f, ButtonColor);
            _scaleLabel = _scaleButton.GetComponentInChildren<TextMeshProUGUI>();

            var vertical = UIFactory.Button(root, "平移：水平", new Vector2(400, 50), new Vector2(210, 36),
                () => ShipController.Instance?.ToggleVerticalMode(), 20f, ButtonColor);
            _verticalLabel = vertical.GetComponentInChildren<TextMeshProUGUI>();

            UIFactory.Button(root, "重新播放引导", new Vector2(400, 50), new Vector2(-210, -24),
                () => TutorialDirector.Instance?.Restart(), 20f, ButtonColor);
            UIFactory.Button(root, "跳过引导", new Vector2(400, 50), new Vector2(210, -24),
                () => TutorialDirector.Instance?.Skip(), 20f, ButtonColor);

            UIFactory.Text(root,
                "左摇杆 移动 · 右摇杆 转向 · 左扳机 刹车 · 左握把 微调\n" +
                "右握把 锁定 · 长按 A 环绕 · B 取消 · R 跃迁 · 左 Shift 冲刺\n" +
                "<size=86%><color=#5f7c92>行星贴图：Solar System Scope (CC BY 4.0) / NASA</color></size>",
                15, UIFactory.TextDim, TextAlignmentOptions.Center, new Vector2(820, 76), new Vector2(0, -130));
        }

        void BuildLeft()
        {
            _left = UIFactory.CreateCanvas("CockpitLeftScreen", PlayerRig.Root,
                CockpitScreens.SideSize, CockpitScreens.Scale, 38);
            var rt = _left.GetComponent<RectTransform>();
            rt.localPosition = CockpitScreens.LeftPos;
            rt.localRotation = Quaternion.Euler(CockpitScreens.LeftEuler);

            var root = _left.transform;
            BuildFrame(root, CockpitScreens.SideSize, "飞行状态", "FLIGHT STATUS");

            _lSpeed = UIFactory.Text(root, "", 50, UIFactory.TextMain, TextAlignmentOptions.Center,
                new Vector2(600, 60), new Vector2(0, 176));
            _lSpeedSub = UIFactory.Text(root, "", 19, UIFactory.TextDim, TextAlignmentOptions.Center,
                new Vector2(600, 26), new Vector2(0, 128));
            UIFactory.Image(root, UIFactory.RoundedSprite, new Color(0.1f, 0.2f, 0.28f, 0.7f),
                new Vector2(560, 12), new Vector2(0, 98));
            _lThrottleFill = UIFactory.Image(root, UIFactory.WhiteSprite, UIFactory.Accent,
                new Vector2(560, 12), new Vector2(0, 98));
            _lThrottleFill.type = UnityEngine.UI.Image.Type.Filled;
            _lThrottleFill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            _lThrottleFill.fillAmount = 0f;

            _lTime = UIFactory.Text(root, "", 26, UIFactory.TextMain, TextAlignmentOptions.Center,
                new Vector2(600, 34), new Vector2(0, 52));
            _lDate = UIFactory.Text(root, "", 19, UIFactory.TextDim, TextAlignmentOptions.Center,
                new Vector2(600, 26), new Vector2(0, 18));
            _lScale = UIFactory.Text(root, "", 19, new Color(0.55f, 0.8f, 0.95f, 0.95f), TextAlignmentOptions.Center,
                new Vector2(600, 26), new Vector2(0, -18));

            _lState = UIFactory.Text(root, "", 20, UIFactory.Gold, TextAlignmentOptions.Center,
                new Vector2(620, 28), new Vector2(0, -70));
            UIFactory.Image(root, UIFactory.RoundedSprite, new Color(0.1f, 0.2f, 0.28f, 0.7f),
                new Vector2(560, 10), new Vector2(0, -102));
            _lProgressFill = UIFactory.Image(root, UIFactory.WhiteSprite, UIFactory.Gold,
                new Vector2(560, 10), new Vector2(0, -102));
            _lProgressFill.type = UnityEngine.UI.Image.Type.Filled;
            _lProgressFill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            _lProgressFill.fillAmount = 0f;

            _lHint = UIFactory.Text(root, "", 19, new Color(1f, 0.95f, 0.85f, 1f), TextAlignmentOptions.Center,
                new Vector2(620, 72), new Vector2(0, -164));
            _lToast = UIFactory.Text(root, "", 20, UIFactory.Gold, TextAlignmentOptions.Center,
                new Vector2(620, 28), new Vector2(0, -238));
            _lToast.alpha = 0f;
        }

        void BuildRight()
        {
            _right = UIFactory.CreateCanvas("CockpitRightScreen", PlayerRig.Root,
                CockpitScreens.SideSize, CockpitScreens.Scale, 39);
            var rt = _right.GetComponent<RectTransform>();
            rt.localPosition = CockpitScreens.RightPos;
            rt.localRotation = Quaternion.Euler(CockpitScreens.RightEuler);

            var root = _right.transform;
            BuildFrame(root, CockpitScreens.SideSize, "目标资料", "TARGET DATA");

            _rTitle = UIFactory.Text(root, "", 38, UIFactory.TextMain, TextAlignmentOptions.Center,
                new Vector2(620, 46), new Vector2(0, 178));
            _rSubtitle = UIFactory.Text(root, "", 18, UIFactory.TextDim, TextAlignmentOptions.Center,
                new Vector2(620, 24), new Vector2(0, 138));
            _rState = UIFactory.Text(root, "", 18, UIFactory.Accent, TextAlignmentOptions.Center,
                new Vector2(620, 24), new Vector2(0, 108));
            _rScan = UIFactory.Text(root, "", 16, UIFactory.TextDim, TextAlignmentOptions.Center,
                new Vector2(620, 22), new Vector2(0, 80));
            _rStats = UIFactory.Text(root, "", 17, UIFactory.TextMain, TextAlignmentOptions.TopLeft,
                new Vector2(600, 130), new Vector2(0, 0));
            _rStats.lineSpacing = 8f;
            _rAtmo = UIFactory.Text(root, "", 16, UIFactory.TextDim, TextAlignmentOptions.Left,
                new Vector2(600, 22), new Vector2(0, -78));
            _rFacts = UIFactory.Text(root, "", 15, new Color(0.82f, 0.9f, 0.98f), TextAlignmentOptions.TopLeft,
                new Vector2(600, 110), new Vector2(0, -152));
            _rFacts.lineSpacing = 6f;

            UIFactory.Text(root, "主控台可切换 天体导航 / 时间控制 / 系统设置", 14, UIFactory.TextDim,
                TextAlignmentOptions.Center, new Vector2(620, 22), new Vector2(0, -240));
        }

        /// <summary>主屏下方的悬浮球：始终可见，用于切换全景模式。</summary>
        void BuildOrb()
        {
            var go = new GameObject("Panorama Orb", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(PlayerRig.Root, false);
            go.transform.localPosition = CockpitScreens.OrbPos;
            go.transform.localScale = Vector3.one * CockpitScreens.OrbRadius;
            go.GetComponent<MeshFilter>().sharedMesh = MeshFactory.UnitSphereTiny;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            go.AddComponent<PanoramaOrb>();
        }

        // ---------------------------------------------------------------- 交互

        public void SetTab(int tab)
        {
            _tab = Mathf.Clamp(tab, 0, TabCount - 1);
            for (int i = 0; i < TabCount; i++)
            {
                if (_tabRoots[i] != null) _tabRoots[i].SetActive(i == _tab);
                var visual = _tabButtons[i].GetComponent<SolarUiButton>();
                if (visual != null && !visual.Hovered)
                    visual.SetBaseColor(i == _tab ? ButtonActive : ButtonColor);
                if (_tabLabels[i] != null)
                    _tabLabels[i].color = i == _tab ? UIFactory.Accent : UIFactory.TextMain;
            }
            _refreshTimer = 0f;
        }

        public void NextTab() => SetTab((_tab + 1) % TabCount);
        public void PrevTab() => SetTab((_tab + TabCount - 1) % TabCount);

        void Select(CelestialBody body)
        {
            if (body == null) return;
            _target = body;
            ShipController.Instance?.NavigateTo(body);
        }

        void FlyOverview()
        {
            ShipController.Instance?.FlyToOverview();
        }

        public void TogglePanorama()
        {
            _panorama = !_panorama;
            CockpitBuilder.SetVisible(!_panorama);
            if (PanoramaOrb.Instance != null) PanoramaOrb.Instance.SetPanorama(_panorama);
            GameEvents.ShowToast(_panorama ? "全景模式：座舱已隐藏，再看一次陨石球恢复" : "全景模式：座舱已显示", 2.4f);
        }

        void ToggleLock()
        {
            var targeting = TargetingSystem.Instance;
            if (targeting == null) return;
            if (targeting.Locked != null) targeting.SetLocked(null);
            else if (_target != null) targeting.SetLocked(_target);
        }

        void OnToast(string message, float duration)
        {
            _toastMessage = message;
            _toastTimer = duration;
        }

        // ---------------------------------------------------------------- 刷新

        void Update()
        {
            // 全景模式下座舱与三块屏幕全部隐藏，只留下陨石球用于再次切换
            bool cockpitVisible = CockpitBuilder.Current == null || CockpitBuilder.Current.activeInHierarchy;
            if (_main.gameObject.activeSelf != cockpitVisible)
            {
                _main.gameObject.SetActive(cockpitVisible);
                _left.gameObject.SetActive(cockpitVisible);
                _right.gameObject.SetActive(cockpitVisible);
            }

            UpdateTarget();
            UpdateToast();

            _refreshTimer -= Time.deltaTime;
            if (_refreshTimer > 0f) return;
            _refreshTimer = 0.12f;

            var ship = ShipController.Instance;
            var head = PlayerRig.Head != null ? PlayerRig.Head.position : transform.position;

            RefreshStatusBar(ship);
            switch (_tab)
            {
                case 0: RefreshNavTab(ship, head); break;
                case 1: RefreshTimeTab(); break;
                case 2: RefreshSystemTab(); break;
            }
            RefreshLeftScreen(ship);
            RefreshRightScreen(head, ship);
        }

        void UpdateTarget()
        {
            var targeting = TargetingSystem.Instance;
            if (targeting != null)
            {
                if (targeting.Locked != null) _target = targeting.Locked;
                else if (targeting.Hovered != null) _target = targeting.Hovered;
            }
            var ship = ShipController.Instance;
            if (ship != null && ship.AutoTarget != null) _target = ship.AutoTarget;
        }

        void UpdateToast()
        {
            if (_toastTimer > 0f)
            {
                _toastTimer -= Time.deltaTime;
                _toastAlpha = Mathf.MoveTowards(_toastAlpha, 1f, Time.deltaTime * 6f);
            }
            else
            {
                _toastAlpha = Mathf.MoveTowards(_toastAlpha, 0f, Time.deltaTime * 2.5f);
            }
            _toastText.text = _toastMessage;
            _toastText.alpha = _toastAlpha;
            _lToast.text = _toastMessage;
            _lToast.alpha = _toastAlpha;
        }

        static string StateText(ShipController ship, out float progress)
        {
            progress = 0f;
            if (ship == null) return "自由飞行";
            if (ship.IsWarping)
            {
                progress = ship.WarpCharge01;
                return "跃迁充能  " + (progress * 100f).ToString("0") + "%";
            }
            if (ship.IsOverviewFlight)
            {
                progress = ship.AutoPilotProgress01;
                return "自动导航：太阳系全览  " + (progress * 100f).ToString("0") + "%";
            }
            if (ship.IsAutoPiloting)
            {
                progress = ship.AutoPilotProgress01;
                string dest = ship.AutoTarget != null ? ship.AutoTarget.Def.NameCn : "目标";
                return "自动导航：前往 " + dest + "  " + (progress * 100f).ToString("0") + "%";
            }
            if (ship.IsAutoOrbiting)
                return "环绕 " + (ship.AutoTarget != null ? ship.AutoTarget.Def.NameCn : "目标") + " 中";
            var targeting = TargetingSystem.Instance;
            if (targeting != null && targeting.Locked != null)
                return targeting.IsScanning
                    ? "扫描中  " + (targeting.ScanProgress01 * 100f).ToString("0") + "%"
                    : "目标已锁定";
            return "自由飞行";
        }

        void RefreshStatusBar(ShipController ship)
        {
            float speed = ship != null ? ship.SpeedMs : 0f;
            _speedText.text = (speed < 10f ? speed.ToString("0.0") : speed.ToString("0")) + " m/s";
            _stateText.text = StateText(ship, out float progress);
            _progressFill.fillAmount = progress;

            var time = TimeService.Instance;
            if (time != null)
                _timeText.text = (time.Paused ? "已暂停" : TimeService.SpeedLabels[time.SpeedIndex]) +
                                 "  " + time.FormatDate();

            _hintText.text = TutorialDirector.Instance != null ? TutorialDirector.Instance.CurrentHint : "";
        }

        void RefreshTargetActions(Vector3 head)
        {
            var ship = ShipController.Instance;
            if (_target == null)
            {
                _warpLabel.text = "跃迁";
                SetButtonEnabled(_warpButton, _warpLabel, false);
                _lockLabel.text = "锁定目标";
                SetButtonEnabled(_lockButton, _lockLabel, false);
                return;
            }

            bool canWarp = ship != null && Vector3.Distance(head, _target.transform.position) > 1200f;
            _warpLabel.text = canWarp ? "跃迁" : "距离过近";
            SetButtonEnabled(_warpButton, _warpLabel, canWarp);

            var targeting = TargetingSystem.Instance;
            bool locked = targeting != null && targeting.Locked == _target;
            _lockLabel.text = locked ? "取消锁定" : "锁定目标";
            SetButtonEnabled(_lockButton, _lockLabel, true);
        }

        void RefreshNavTab(ShipController ship, Vector3 head)
        {
            if (_bodyButtons == null) return;
            CelestialBody current = ship != null && ship.AutoTarget != null ? ship.AutoTarget : _target;
            for (int i = 0; i < _bodyButtons.Length; i++)
            {
                bool active = _bodyBodies[i] == current;
                var visual = _bodyButtons[i].GetComponent<SolarUiButton>();
                if (visual != null && !visual.Hovered)
                    visual.SetBaseColor(active ? ButtonActive : ButtonColor);
                if (_bodyLabels[i] != null)
                    _bodyLabels[i].color = active ? UIFactory.Accent : UIFactory.TextMain;
            }

            var moons = new List<CelestialBody>();
            if (_target != null && SolarSystemController.Instance != null)
                foreach (var body in SolarSystemController.Instance.Bodies)
                    if (body.Parent == _target) moons.Add(body);

            _moonLabel.text = moons.Count > 0 ? "卫星" : "";
            for (int i = 0; i < MoonSlots; i++)
            {
                bool active = i < moons.Count;
                _moonBodies[i] = active ? moons[i] : null;
                _moonButtons[i].gameObject.SetActive(active);
                if (!active) continue;
                _moonButtonLabels[i].text = moons[i].Def.NameCn;
                var visual = _moonButtons[i].GetComponent<SolarUiButton>();
                if (visual != null && !visual.Hovered)
                    visual.SetBaseColor(moons[i] == _target ? ButtonActive : ButtonColor);
            }

            RefreshTargetActions(head);
            bool navigating = ship != null && (ship.IsAutoPiloting || ship.IsAutoOrbiting);
            SetButtonEnabled(_stopButton, _stopLabel, navigating);
        }

        void RefreshTimeTab()
        {
            var time = TimeService.Instance;
            if (time == null) return;
            _dateText.text = time.FormatDate();
            _speedLabel.text = time.Paused ? "已暂停" : TimeService.SpeedLabels[time.SpeedIndex];
            _pauseLabel.text = time.Paused ? "继续" : "暂停";

            for (int i = 0; i < _speedButtons.Length; i++)
            {
                bool active = !time.Paused && time.SpeedIndex == i;
                var visual = _speedButtons[i].GetComponent<SolarUiButton>();
                if (visual != null && !visual.Hovered)
                    visual.SetBaseColor(active ? ButtonActive : ButtonColor);
                var label = _speedButtons[i].GetComponentInChildren<TextMeshProUGUI>();
                if (label != null) label.color = active ? UIFactory.Accent : UIFactory.TextMain;
            }
        }

        void RefreshSystemTab()
        {
            if (_scaleLabel != null)
                _scaleLabel.text = "比例：" + (ScaleService.Mode == ScaleMode.Exploration ? "探索" : "真实");
            var ship = ShipController.Instance;
            if (_verticalLabel != null && ship != null)
                _verticalLabel.text = ship.VerticalMode ? "平移：垂直" : "平移：水平";
        }

        void RefreshLeftScreen(ShipController ship)
        {
            float speed = ship != null ? ship.SpeedMs : 0f;
            _lSpeed.text = (speed < 10f ? speed.ToString("0.0") : speed.ToString("0")) + " m/s";
            _lSpeedSub.text = (speed / ScaleService.AuToScene).ToString("0.0000") + " AU/s   ·   " + SpeedBandName(speed);
            _lThrottleFill.fillAmount = Mathf.Lerp(_lThrottleFill.fillAmount,
                ship != null ? ship.Throttle : 0f, 0.35f);

            var time = TimeService.Instance;
            if (time != null)
            {
                _lTime.text = time.Paused ? "已暂停" : TimeService.SpeedLabels[time.SpeedIndex];
                _lDate.text = time.FormatDate();
            }
            _lScale.text = ScaleService.Label;
            _lState.text = StateText(ship, out float progress);
            _lProgressFill.fillAmount = progress;
            _lHint.text = TutorialDirector.Instance != null ? TutorialDirector.Instance.CurrentHint : "";
        }

        void RefreshRightScreen(Vector3 head, ShipController ship)
        {
            if (_target == null)
            {
                _rTitle.text = "未选定目标";
                _rSubtitle.text = "注视或锁定任意天体";
                _rState.text = "";
                _rScan.text = "";
                _rStats.text = "<color=#5f7c92>等待目标数据…</color>";
                _rAtmo.text = "";
                _rFacts.text = "";
                return;
            }

            var def = _target.Def;
            float radii = _target.DistanceInRadii(head);
            bool l2 = _target.Scanned || radii <= 20f;
            bool l3 = _target.Scanned || radii <= 10f;
            _rTitle.text = def.NameCn + "  <size=50%><color=#7fa8c4>" + def.NameEn + "</color></size>";
            _rSubtitle.text = TypeName(def) + "   ·   " + _target.DistanceLabel(head);

            if (ship != null && ship.AutoTarget == _target)
                _rState.text = ship.IsAutoOrbiting ? "<color=#63e6c0>环绕中</color>" : "导航中";
            else if (TargetingSystem.Instance != null && TargetingSystem.Instance.Locked == _target)
                _rState.text = "<color=#63e6c0>已锁定</color>";
            else
                _rState.text = "未锁定";

            var targeting = TargetingSystem.Instance;
            if (_target.Scanned) _rScan.text = "<color=#63e6c0>扫描完成  100%</color>";
            else if (radii <= 20f && targeting != null) _rScan.text = "自动扫描  " + (targeting.ScanProgress01 * 100f).ToString("0") + "%";
            else _rScan.text = "<color=#5f7c92>扫描范围：20R 以内</color>";

            var sb = new StringBuilder();
            sb.Append(Row("直径", (def.RadiusKm * 2.0).ToString("N0") + " km", "自转", RotationText(def)));
            sb.Append(Row(def.Type == BodyType.Moon ? "轨道半径" : "距日距离",
                def.Type == BodyType.Moon ? def.MoonOrbitKm.ToString("N0") + " km" : def.A.ToString("0.000") + " AU",
                "公转周期", PeriodText(def.OrbitalPeriodDays)));
            sb.Append(Row("轴倾角", def.AxialTiltDeg.ToString("0.0") + "°", "卫星数", def.MoonCount.ToString()));
            if (l2)
                sb.Append(Row("质量", MassText(def.MassKg), "表面重力", def.GravityMs2.ToString("0.00") + " m/s²"));
            else
                sb.Append("<color=#8fb8d4>接近至 20R 或完成扫描，解锁质量、重力与大气数据。</color>\n");
            _rStats.text = sb.ToString();

            _rAtmo.text = l2
                ? "<color=#7fd4ff>大气</color>  " + def.Atmosphere
                : "<color=#7fd4ff>大气</color>  <color=#5f7c92>尚未解锁</color>";

            if (l3)
            {
                var facts = new StringBuilder();
                facts.Append("<color=#7fd4ff>知识卡</color>\n");
                if (def.Facts != null)
                    foreach (var f in def.Facts) facts.Append("• ").Append(f).Append('\n');
                _rFacts.text = facts.ToString();
            }
            else
            {
                _rFacts.text = "<color=#5f7c92>接近至 10R 解锁 " +
                               (def.Facts != null ? def.Facts.Length : 0) + " 条知识卡。</color>";
            }
        }

        static void SetButtonEnabled(Button button, TextMeshProUGUI label, bool enabled)
        {
            if (button == null) return;
            var visual = button.GetComponent<SolarUiButton>();
            if (visual != null)
            {
                visual.Enabled = enabled;
                if (!visual.Hovered) visual.SetBaseColor(enabled ? ButtonColor : ButtonDisabled);
            }
            if (label != null) label.color = enabled ? UIFactory.TextMain : UIFactory.TextDim;
        }

        // ---------------------------------------------------------------- 文本

        public static string TypeName(BodyDefinition def)
        {
            if (def.Type == BodyType.Star) return "恒星";
            if (def.Type == BodyType.Moon) return "天然卫星";
            if (def.Type == BodyType.Dwarf) return "矮行星";
            switch (def.Id)
            {
                case "mercury":
                case "venus":
                case "earth":
                case "mars": return "类地行星";
                case "jupiter":
                case "saturn": return "气态巨行星";
                case "uranus":
                case "neptune": return "冰巨星";
            }
            return "行星";
        }

        static string Row(string k1, string v1, string k2, string v2)
        {
            return "<color=#7fd4ff>" + k1 + "</color>  " + v1 + "        <color=#7fd4ff>" + k2 + "</color>  " + v2 + "\n";
        }

        static string RotationText(BodyDefinition def)
        {
            double hours = def.RotationPeriodHours;
            bool retro = hours < 0;
            hours = Math.Abs(hours);
            string text = hours >= 48 ? (hours / 24.0).ToString("0.0") + " 天" : hours.ToString("0.0") + " 小时";
            if (retro) text += "（逆行）";
            return text;
        }

        static string PeriodText(double days)
        {
            if (days < 1) return (days * 24.0).ToString("0.0") + " 小时";
            if (days < 400) return days.ToString("0.0") + " 天";
            return (days / 365.25).ToString("0.00") + " 年";
        }

        static string MassText(double kg)
        {
            if (kg <= 0) return "—";
            int exp = (int)Math.Floor(Math.Log10(kg));
            double mant = kg / Math.Pow(10, exp);
            return mant.ToString("0.00") + " × 10<sup>" + exp + "</sup> kg";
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
