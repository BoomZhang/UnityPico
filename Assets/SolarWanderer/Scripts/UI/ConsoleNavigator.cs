using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SolarWanderer
{
    /// <summary>
    /// 座舱操作台上的天体导航终端：列出太阳系天体，选中后自动飞往并环绕，
    /// 同时可切换查看粗略 / 详细信息。
    /// </summary>
    public class ConsoleNavigator : MonoBehaviour
    {
        public static ConsoleNavigator Instance { get; private set; }

        const int MoonSlots = 4;
        static readonly Color ButtonColor = new Color(0.1f, 0.18f, 0.26f, 0.95f);
        static readonly Color ButtonActive = new Color(0.07f, 0.34f, 0.42f, 0.98f);
        static readonly Color ButtonDisabled = new Color(0.055f, 0.085f, 0.115f, 0.75f);

        Canvas _canvas;
        Canvas _launcherCanvas;
        RectTransform _launcherRect;
        TextMeshProUGUI _launcherLabel;
        TextMeshProUGUI _statusText;
        TextMeshProUGUI _infoText;
        TextMeshProUGUI _moonLabel;
        Button[] _bodyButtons;
        TextMeshProUGUI[] _bodyLabels;
        CelestialBody[] _bodyBodies;
        Button[] _moonButtons;
        TextMeshProUGUI[] _moonButtonLabels;
        CelestialBody[] _moonBodies;
        Button _overviewButton, _detailButton, _stopButton;
        Button _overviewViewButton, _panoramaButton;
        TextMeshProUGUI _overviewLabel, _detailLabel, _stopLabel, _panoramaLabel;
        Image _overviewUnderline, _detailUnderline;

        CelestialBody _selected;
        int _tab;
        float _refreshTimer;
        float _launcherTimer;
        Image _divider;
        bool _expanded;
        bool _panorama;

        public bool IsExpanded => _expanded;

        void Awake()
        {
            Instance = this;
            Build();
            RefreshContent();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Build()
        {
            _canvas = UIFactory.CreateCanvas("ConsoleNavigator", PlayerRig.Root, new Vector2(920, 520), 0.001f, 30);
            var rt = _canvas.GetComponent<RectTransform>();
            // 菜单作为操作台主显示屏：与台面 22° 斜面完全贴合，仅在面板前方留约 2cm 空隙
            // 台面中心 (0,1.08,1.29)，金属板正面约 1.266，面板取 1.245 避免穿插
            rt.localPosition = new Vector3(0f, 1.08f, 1.245f);
            rt.localRotation = Quaternion.Euler(22f, 0f, 0f);

            var root = _canvas.transform;

            // 金属外壳 / 玻璃面板 / 网格
            UIFactory.Image(root, UIFactory.RingSprite, new Color(0.35f, 0.92f, 1f, 0.14f), new Vector2(940, 540), Vector2.zero);
            UIFactory.Image(root, UIFactory.RoundedSprite, new Color(0.055f, 0.075f, 0.1f, 0.99f), new Vector2(930, 530), Vector2.zero);
            UIFactory.Image(root, UIFactory.RingSprite, new Color(0.42f, 0.62f, 0.78f, 0.28f), new Vector2(914, 514), Vector2.zero);
            UIFactory.Image(root, UIFactory.RoundedSprite, new Color(0.014f, 0.032f, 0.052f, 0.98f), new Vector2(894, 494), Vector2.zero);

            var grid = UIFactory.Image(root, UIFactory.GridSprite, new Color(0.35f, 0.7f, 0.9f, 0.09f), new Vector2(878, 478), Vector2.zero);
            grid.type = Image.Type.Tiled;

            // 顶部仪表带
            UIFactory.Image(root, UIFactory.RoundedSprite, new Color(0.028f, 0.062f, 0.09f, 0.95f), new Vector2(878, 48), new Vector2(0, 232));
            UIFactory.Image(root, UIFactory.WhiteSprite, new Color(0.35f, 0.92f, 1f, 0.5f), new Vector2(878, 1), new Vector2(0, 208));
            UIFactory.Image(root, UIFactory.WhiteSprite, new Color(1f, 0.78f, 0.36f, 0.55f), new Vector2(110, 1), new Vector2(-380, 208));

            AddCorner(root, new Vector2(-438, 248), 0f);
            AddCorner(root, new Vector2(438, 248), -90f);
            AddCorner(root, new Vector2(438, -248), 180f);
            AddCorner(root, new Vector2(-438, -248), 90f);

            UIFactory.Image(root, UIFactory.CircleRingSprite, new Color(0.35f, 0.92f, 1f, 0.65f), new Vector2(24, 24), new Vector2(-430, 238));
            UIFactory.Image(root, UIFactory.GlowDotSprite, new Color(0.35f, 0.92f, 1f, 0.95f), new Vector2(8, 8), new Vector2(-430, 238));

            UIFactory.Text(root, "天体导航", 28, UIFactory.TextMain, TextAlignmentOptions.Left,
                new Vector2(220, 34), new Vector2(-300, 238));
            var subtitle = UIFactory.Text(root, "CELESTIAL NAVIGATION  //  CONSOLE 01", 9,
                new Color(0.45f, 0.72f, 0.85f, 1f), TextAlignmentOptions.Left,
                new Vector2(320, 12), new Vector2(-300, 216));
            subtitle.characterSpacing = 1.4f;

            _statusText = UIFactory.Text(root, "", 16, UIFactory.TextDim, TextAlignmentOptions.Right,
                new Vector2(440, 24), new Vector2(70, 238));
            UIFactory.Button(root, "收起 (B)", new Vector2(82, 30), new Vector2(402, 238),
                Collapse, 14f, ButtonColor);

            BuildBodyButtons(root);
            BuildInfoArea(root);
            BuildMoonRow(root);

            _divider = UIFactory.Image(root, UIFactory.WhiteSprite, new Color(0.35f, 0.92f, 1f, 0.12f), new Vector2(2, 400), new Vector2(-18, -10));

            _canvas.gameObject.SetActive(false);
            BuildLauncher();
        }

        static void AddCorner(Transform root, Vector2 pos, float angle)
        {
            var corner = UIFactory.Image(root, UIFactory.CornerSprite, new Color(0.35f, 0.92f, 1f, 0.75f),
                new Vector2(52, 52), pos);
            corner.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        void BuildLauncher()
        {
            _launcherCanvas = UIFactory.CreateCanvas("ConsoleNavigatorLauncher", PlayerRig.Root, new Vector2(360, 92), 0.001f, 32);
            _launcherRect = _launcherCanvas.GetComponent<RectTransform>();
            _launcherRect.localPosition = new Vector3(0f, 1.08f, 1.25f);
            _launcherRect.localRotation = Quaternion.Euler(22f, 0f, 0f);

            var root = _launcherCanvas.transform;
            UIFactory.Image(root, UIFactory.RingSprite, new Color(0.35f, 0.92f, 1f, 0.28f), new Vector2(360, 92), Vector2.zero);
            UIFactory.Image(root, UIFactory.RoundedSprite, new Color(0.055f, 0.075f, 0.1f, 0.99f), new Vector2(350, 84), Vector2.zero);
            UIFactory.Image(root, UIFactory.RoundedSprite, new Color(0.012f, 0.03f, 0.05f, 0.98f), new Vector2(330, 66), Vector2.zero);
            UIFactory.Image(root, UIFactory.WhiteSprite, new Color(0.35f, 0.92f, 1f, 0.65f), new Vector2(3, 42), new Vector2(-158, 0));

            var launcherButton = UIFactory.Button(root, "天体导航", new Vector2(318, 58), Vector2.zero, Expand, 22f,
                new Color(0.035f, 0.11f, 0.16f, 0.96f));
            _launcherLabel = launcherButton.GetComponentInChildren<TextMeshProUGUI>();
            var launcherSub = UIFactory.Text(launcherButton.transform, "NAV CONSOLE 01", 9,
                new Color(0.45f, 0.72f, 0.85f, 0.85f), TextAlignmentOptions.Center,
                new Vector2(200, 12), new Vector2(0, -20));
            launcherSub.characterSpacing = 1.5f;
            UIFactory.Image(launcherButton.transform, UIFactory.GlowDotSprite,
                new Color(0.35f, 0.95f, 0.7f, 0.9f), new Vector2(7, 7), new Vector2(-148, 0));
        }

        void BuildBodyButtons(Transform root)
        {
            var solar = SolarSystemController.Instance;
            var entries = new List<CelestialBody>();
            if (solar != null)
            {
                foreach (var body in solar.Bodies)
                    if (body.Def.Type != BodyType.Moon) entries.Add(body);
            }

            _bodyButtons = new Button[entries.Count];
            _bodyLabels = new TextMeshProUGUI[entries.Count];
            _bodyBodies = entries.ToArray();

            for (int i = 0; i < entries.Count; i++)
            {
                int index = i;
                float x = i % 2 == 0 ? -345f : -130f;
                float y = 162f - (i / 2) * 54f;
                var button = UIFactory.Button(root, entries[i].Def.NameCn, new Vector2(195, 46),
                    new Vector2(x, y), () => Select(_bodyBodies[index]), 20f, ButtonColor);
                _bodyButtons[i] = button;
                _bodyLabels[i] = button.GetComponentInChildren<TextMeshProUGUI>();
                _bodyLabels[i].text = "<color=#5d8499>" + (i + 1).ToString("00") + "</color>  " + entries[i].Def.NameCn;
                UIFactory.Image(button.transform, UIFactory.WhiteSprite,
                    new Color(0.35f, 0.92f, 1f, 0.45f), new Vector2(2, 24), new Vector2(-95, 0));
            }

            UIFactory.Text(root, "VIEW / 视图", 10, new Color(0.45f, 0.72f, 0.85f, 0.85f),
                TextAlignmentOptions.Left, new Vector2(160, 14), new Vector2(-345, -102));
            _overviewViewButton = UIFactory.Button(root, "全览视角", new Vector2(195, 44),
                new Vector2(-345, -128), FlyOverview, 19f, ButtonColor);
            _panoramaButton = UIFactory.Button(root, "全景模式：关", new Vector2(195, 44),
                new Vector2(-130, -128), TogglePanorama, 18f, ButtonColor);
            _panoramaLabel = _panoramaButton.GetComponentInChildren<TextMeshProUGUI>();
        }

        void BuildInfoArea(Transform root)
        {
            UIFactory.Image(root, UIFactory.RoundedSprite, new Color(0.02f, 0.05f, 0.08f, 0.9f),
                new Vector2(380, 44), new Vector2(200, 168));
            var infoGrid = UIFactory.Image(root, UIFactory.GridSprite,
                new Color(0.35f, 0.7f, 0.9f, 0.08f), new Vector2(370, 320), new Vector2(200, -50));
            infoGrid.type = Image.Type.Tiled;

            _overviewButton = UIFactory.Button(root, "粗略信息", new Vector2(160, 38),
                new Vector2(112, 168), () => SetTab(0), 19f, ButtonActive);
            _detailButton = UIFactory.Button(root, "详细信息", new Vector2(160, 38),
                new Vector2(288, 168), () => SetTab(1), 19f, ButtonColor);
            _overviewLabel = _overviewButton.GetComponentInChildren<TextMeshProUGUI>();
            _detailLabel = _detailButton.GetComponentInChildren<TextMeshProUGUI>();
            _overviewUnderline = UIFactory.Image(root, UIFactory.WhiteSprite, UIFactory.Accent,
                new Vector2(110, 3), new Vector2(112, 145));
            _detailUnderline = UIFactory.Image(root, UIFactory.WhiteSprite, new Color(0.35f, 0.92f, 1f, 0.1f),
                new Vector2(110, 3), new Vector2(288, 145));

            _infoText = UIFactory.Text(root, "", 17, new Color(0.85f, 0.93f, 1f),
                TextAlignmentOptions.TopLeft, new Vector2(360, 320), new Vector2(195, -45));
            _infoText.overflowMode = TextOverflowModes.Ellipsis;
        }

        void BuildMoonRow(Transform root)
        {
            _moonLabel = UIFactory.Text(root, "", 16, UIFactory.TextDim, TextAlignmentOptions.Left,
                new Vector2(80, 26), new Vector2(-400, -222));

            _moonButtons = new Button[MoonSlots];
            _moonButtonLabels = new TextMeshProUGUI[MoonSlots];
            _moonBodies = new CelestialBody[MoonSlots];
            for (int i = 0; i < MoonSlots; i++)
            {
                int index = i;
                var button = UIFactory.Button(root, "", new Vector2(120, 40),
                    new Vector2(-300 + i * 128, -222), () =>
                    {
                        var moon = _moonBodies[index];
                        if (moon != null) Select(moon);
                    }, 16f, ButtonColor);
                _moonButtons[i] = button;
                _moonButtonLabels[i] = button.GetComponentInChildren<TextMeshProUGUI>();
                button.gameObject.SetActive(false);
            }

            _stopButton = UIFactory.Button(root, "停止环绕", new Vector2(140, 42),
                new Vector2(370, -222), () => ShipController.Instance?.StopAutoOrbit(), 18f, ButtonColor);
            _stopLabel = _stopButton.GetComponentInChildren<TextMeshProUGUI>();
        }

        void Expand()
        {
            if (_expanded) return;
            MenuPanel.Instance?.Close();
            WristPanel.Instance?.Close();
            InfoPanelController.Instance?.Close();
            _expanded = true;
            _launcherCanvas.gameObject.SetActive(false);
            _canvas.gameObject.SetActive(true);
            RefreshContent();
        }

        void Collapse()
        {
            if (!_expanded) return;
            _expanded = false;
            _canvas.gameObject.SetActive(false);
            if (!UiState.AnyOpen) _launcherCanvas.gameObject.SetActive(true);
        }

        void Select(CelestialBody body)
        {
            if (body == null) return;
            _selected = body;
            _tab = 0;
            MenuPanel.Instance?.Close();
            WristPanel.Instance?.Close();
            ShipController.Instance?.NavigateTo(body);
            Collapse();
            RefreshLauncher();
        }

        void SetTab(int tab)
        {
            if (tab == 1 && _selected == null)
            {
                GameEvents.ShowToast("请先选择一个天体", 1.6f);
                return;
            }
            _tab = tab;
            RefreshContent();
        }

        void FlyOverview()
        {
            _selected = null;
            _tab = 0;
            ShipController.Instance?.FlyToOverview();
            Collapse();
            RefreshLauncher();
        }

        void TogglePanorama()
        {
            _panorama = !_panorama;
            CockpitBuilder.SetVisible(!_panorama);
            RefreshPanoramaButton();
            GameEvents.ShowToast(_panorama ? "全景模式：座舱已隐藏" : "全景模式：座舱已显示", 2f);
            Collapse();
            RefreshLauncher();
        }

        void Update()
        {
            if (_expanded && UiState.AnyOpen)
            {
                Collapse();
                return;
            }

            if (_expanded && PlayerInput.Instance != null && PlayerInput.Instance.SecondaryRightPressed)
            {
                Collapse();
                return;
            }

            if (_launcherCanvas != null)
            {
                bool showLauncher = !_expanded && !UiState.AnyOpen;
                if (_launcherCanvas.gameObject.activeSelf != showLauncher)
                    _launcherCanvas.gameObject.SetActive(showLauncher);
            }

            if (!_expanded)
            {
                _launcherTimer -= Time.deltaTime;
                if (_launcherTimer <= 0f)
                {
                    _launcherTimer = 0.2f;
                    RefreshLauncher();
                }
                return;
            }

            _refreshTimer -= Time.deltaTime;
            if (_refreshTimer > 0f) return;
            _refreshTimer = 0.2f;
            RefreshContent();
        }

        void RefreshLauncher()
        {
            if (_launcherLabel == null) return;
            var ship = ShipController.Instance;
            if (ship != null && ship.IsOverviewFlight)
                _launcherLabel.text = "天体导航 · 全览视角";
            else if (ship != null && ship.IsAutoPiloting && ship.AutoTarget != null)
                _launcherLabel.text = "天体导航 · 前往" + ship.AutoTarget.Def.NameCn;
            else if (ship != null && ship.IsAutoOrbiting && ship.AutoTarget != null)
                _launcherLabel.text = "天体导航 · 环绕" + ship.AutoTarget.Def.NameCn;
            else if (_panorama)
                _launcherLabel.text = "天体导航 · 全景模式";
            else
                _launcherLabel.text = "天体导航";
        }

        void RefreshContent()
        {
            if (_canvas == null || !_expanded) return;
            var ship = ShipController.Instance;
            var head = PlayerRig.Head != null ? PlayerRig.Head.position : _canvas.transform.position;
            if (ship != null && ship.AutoTarget != null && _selected != ship.AutoTarget)
                _selected = ship.AutoTarget;

            bool detail = _tab == 1 && _selected != null;
            RefreshStatus(ship);
            RefreshBodyButtons(ship, detail);
            RefreshTabs();
            RefreshInfo(head, ship, detail);
            RefreshMoons(detail);
            RefreshStopButton(ship);
            RefreshPanoramaButton();
            if (_divider != null) _divider.gameObject.SetActive(!detail);
        }

        void RefreshStatus(ShipController ship)
        {
            string status;
            if (ship != null && ship.IsOverviewFlight)
                status = "自动导航：太阳系全览  " + (ship.AutoPilotProgress01 * 100f).ToString("0") + "%";
            else if (ship != null && ship.IsAutoPiloting && ship.AutoTarget != null)
                status = "自动导航：" + ship.AutoTarget.Def.NameCn + "  " + (ship.AutoPilotProgress01 * 100f).ToString("0") + "%";
            else if (ship != null && ship.IsAutoOrbiting && ship.AutoTarget != null)
                status = "<color=#63e6c0>环绕中：" + ship.AutoTarget.Def.NameCn + "</color>";
            else if (_selected != null)
                status = "已选：" + _selected.Def.NameCn;
            else
                status = "选择天体即可自动前往并环绕";
            _statusText.text = status;
        }

        void RefreshBodyButtons(ShipController ship, bool detail)
        {
            if (_bodyButtons == null) return;
            if (_overviewViewButton != null && _overviewViewButton.gameObject.activeSelf == detail)
                _overviewViewButton.gameObject.SetActive(!detail);
            if (_panoramaButton != null && _panoramaButton.gameObject.activeSelf == detail)
                _panoramaButton.gameObject.SetActive(!detail);

            CelestialBody current = ship != null && ship.AutoTarget != null ? ship.AutoTarget : _selected;
            for (int i = 0; i < _bodyButtons.Length; i++)
            {
                if (_bodyButtons[i].gameObject.activeSelf == detail)
                    _bodyButtons[i].gameObject.SetActive(!detail);
                bool active = _bodyBodies[i] == current;
                var visual = _bodyButtons[i].GetComponent<SolarUiButton>();
                if (visual != null && !visual.Hovered)
                    visual.SetBaseColor(active ? ButtonActive : ButtonColor);
                var label = _bodyLabels[i];
                if (label != null) label.color = active ? UIFactory.Accent : UIFactory.TextMain;
            }
        }

        void RefreshPanoramaButton()
        {
            if (_panoramaButton == null) return;
            _panoramaLabel.text = _panorama ? "全景模式：开" : "全景模式：关";
            _panoramaLabel.color = _panorama ? UIFactory.Accent : UIFactory.TextMain;
            var visual = _panoramaButton.GetComponent<SolarUiButton>();
            if (visual != null && !visual.Hovered)
                visual.SetBaseColor(_panorama ? ButtonActive : ButtonColor);
        }

        void RefreshTabs()
        {
            bool overview = _tab == 0;
            var overviewVisual = _overviewButton.GetComponent<SolarUiButton>();
            var detailVisual = _detailButton.GetComponent<SolarUiButton>();
            if (overviewVisual != null && !overviewVisual.Hovered)
                overviewVisual.SetBaseColor(overview ? ButtonActive : ButtonColor);
            if (detailVisual != null && !detailVisual.Hovered)
                detailVisual.SetBaseColor(overview ? ButtonColor : ButtonActive);
            _overviewLabel.color = overview ? UIFactory.Accent : UIFactory.TextMain;
            _detailLabel.color = overview ? UIFactory.TextMain : UIFactory.Accent;
            if (_overviewUnderline != null)
                _overviewUnderline.color = overview ? UIFactory.Accent : new Color(0.35f, 0.92f, 1f, 0.1f);
            if (_detailUnderline != null)
                _detailUnderline.color = overview ? new Color(0.35f, 0.92f, 1f, 0.1f) : UIFactory.Accent;
        }

        void RefreshInfo(Vector3 head, ShipController ship, bool detail)
        {
            var rt = _infoText.rectTransform;
            if (detail)
            {
                rt.sizeDelta = new Vector2(860, 330);
                rt.anchoredPosition = new Vector2(0f, -40f);
                _infoText.fontSize = 17f;
            }
            else
            {
                rt.sizeDelta = new Vector2(360, 320);
                rt.anchoredPosition = new Vector2(195f, -45f);
                _infoText.fontSize = 17f;
            }
            _infoText.text = _selected == null ? WelcomeText() : BuildInfoText(_selected, head, ship, detail);
        }

        string WelcomeText()
        {
            return "<size=135%><color=#eaf6ff>座舱天体导航</color></size>\n\n" +
                   "在左侧选择任意天体，飞船将自动飞往它，并在抵达后开启环绕飞行。\n\n" +
                   "抵达后可在上方切换「粗略信息 / 详细信息」，随时查看目标天体的资料。\n\n" +
                   "<color=#8fb8d4>摇杆、刹车或 B 键可随时接管飞船。</color>";
        }

        string BuildInfoText(CelestialBody body, Vector3 head, ShipController ship, bool detail)
        {
            var def = body.Def;
            var sb = new StringBuilder();

            sb.Append("<size=135%><color=#eaf6ff>").Append(def.NameCn).Append("</color>  <color=#7fa8c4>")
                .Append(def.NameEn).Append("</color></size>\n");
            sb.Append("<color=#7fd4ff>类型</color> ").Append(InfoPanelController.TypeName(def));
            if (body.Scanned) sb.Append("  <color=#63e6c0>已扫描</color>");
            sb.Append("    <color=#7fd4ff>状态</color> ").Append(NavStateText(body, ship));
            if (detail)
                sb.Append("    <color=#7fd4ff>距离</color> ").Append(body.DistanceLabel(head));
            sb.Append('\n');
            if (!detail)
                sb.Append("<color=#7fd4ff>距离</color> ").Append(body.DistanceLabel(head));
            sb.Append("\n\n");

            if (!detail)
            {
                sb.Append("<color=#7fd4ff>直径</color> ").Append((def.RadiusKm * 2.0).ToString("N0")).Append(" km\n");
                sb.Append("<color=#7fd4ff>自转</color> ").Append(RotationText(def)).Append('\n');
                sb.Append("<color=#7fd4ff>").Append(def.Type == BodyType.Moon ? "轨道半径" : "距日距离")
                    .Append("</color> ")
                    .Append(def.Type == BodyType.Moon ? def.MoonOrbitKm.ToString("N0") + " km" : def.A.ToString("0.000") + " AU")
                    .Append('\n');
                sb.Append("<color=#7fd4ff>公转周期</color> ").Append(PeriodText(def.OrbitalPeriodDays)).Append('\n');
                sb.Append("<color=#7fd4ff>轴倾角</color> ").Append(def.AxialTiltDeg.ToString("0.0")).Append("°    ");
                sb.Append("<color=#7fd4ff>").Append(def.Type == BodyType.Star ? "行星" : "卫星").Append("</color> ")
                    .Append(def.Type == BodyType.Star ? 8 : def.MoonCount).Append(" 颗\n\n");
                sb.Append("<size=92%><color=#9fc4dc>").Append(def.Intro).Append("</color></size>");
                return sb.ToString();
            }

            sb.Append(Row2("质量", MassText(def.MassKg), "表面重力", def.GravityMs2.ToString("0.00") + " m/s²"));
            sb.Append(Row2("表面温度", def.Temperature, "轴倾角", def.AxialTiltDeg.ToString("0.0") + "°"));
            sb.Append(Row2("自转", RotationText(def), "公转周期", PeriodText(def.OrbitalPeriodDays)));
            sb.Append("<color=#7fd4ff>大气</color> ").Append(def.Atmosphere);
            sb.Append("    <color=#7fd4ff>").Append(def.Type == BodyType.Star ? "行星" : "卫星").Append("</color> ")
                .Append(def.Type == BodyType.Star ? 8 : def.MoonCount).Append(" 颗\n\n");
            sb.Append("<color=#7fd4ff>知识卡</color>\n");
            if (def.Facts != null)
            {
                foreach (var fact in def.Facts)
                    sb.Append("<size=88%>• ").Append(fact).Append("</size>\n");
            }

            return sb.ToString();
        }

        static string Row2(string k1, string v1, string k2, string v2)
        {
            return "<color=#7fd4ff>" + k1 + "</color> " + v1 + "        <color=#7fd4ff>" + k2 + "</color> " + v2 + "\n";
        }

        string NavStateText(CelestialBody body, ShipController ship)
        {
            if (ship != null && ship.AutoTarget == body)
            {
                if (ship.IsAutoOrbiting) return "<color=#63e6c0>环绕中</color>";
                if (ship.IsAutoPiloting) return "导航中";
            }
            return "待命";
        }

        void RefreshMoons(bool detail)
        {
            var moons = new List<CelestialBody>();
            if (_selected != null && SolarSystemController.Instance != null)
            {
                foreach (var body in SolarSystemController.Instance.Bodies)
                    if (body.Parent == _selected) moons.Add(body);
            }

            _moonLabel.text = !detail && moons.Count > 0 ? "卫星" : "";
            for (int i = 0; i < MoonSlots; i++)
            {
                bool active = !detail && i < moons.Count;
                _moonBodies[i] = active ? moons[i] : null;
                _moonButtons[i].gameObject.SetActive(active);
                if (!active) continue;
                _moonButtonLabels[i].text = moons[i].Def.NameCn;
                _moonButtons[i].name = "Button_" + moons[i].Def.NameCn;
                var visual = _moonButtons[i].GetComponent<SolarUiButton>();
                bool selected = moons[i] == _selected;
                if (visual != null && !visual.Hovered)
                    visual.SetBaseColor(selected ? ButtonActive : ButtonColor);
            }
        }

        void RefreshStopButton(ShipController ship)
        {
            bool navigating = ship != null && (ship.IsAutoPiloting || ship.IsAutoOrbiting);
            _stopButton.interactable = navigating;
            var visual = _stopButton.GetComponent<SolarUiButton>();
            if (visual != null && !visual.Hovered)
                visual.SetBaseColor(navigating ? ButtonColor : ButtonDisabled);
            if (_stopLabel != null)
                _stopLabel.color = navigating ? UIFactory.TextMain : UIFactory.TextDim;
        }

        static string RotationText(BodyDefinition def)
        {
            double hours = def.RotationPeriodHours;
            bool retro = hours < 0;
            hours = System.Math.Abs(hours);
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
            int exp = (int)System.Math.Floor(System.Math.Log10(kg));
            double mant = kg / System.Math.Pow(10, exp);
            return mant.ToString("0.00") + " × 10<sup>" + exp + "</sup> kg";
        }
    }
}
