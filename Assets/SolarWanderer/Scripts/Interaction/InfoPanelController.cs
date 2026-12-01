using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SolarWanderer
{
    /// <summary>天体信息面板：L1/L2/L3 分层信息、跟随目标、可钉住、可跃迁。</summary>
    public class InfoPanelController : MonoBehaviour
    {
        public static InfoPanelController Instance { get; private set; }

        public CelestialBody Target { get; private set; }
        public bool IsOpen => _open;

        Canvas _canvas;
        CanvasGroup _group;
        TextMeshProUGUI _title, _subtitle, _stats, _atmo, _facts, _scanText;
        Button _warpButton, _pinButton, _closeButton;
        TextMeshProUGUI _warpLabel, _pinLabel;
        bool _open;
        bool _pinned;
        float _refreshTimer;
        float _fade = 0f;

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
            _canvas = UIFactory.CreateCanvas("InfoPanel", null, new Vector2(700, 560), 0.001f, 40);
            _canvas.worldCamera = PlayerRig.Camera;
            var root = _canvas.transform;
            _group = _canvas.gameObject.AddComponent<CanvasGroup>();

            UIFactory.Image(root, UIFactory.RingSprite, UIFactory.AccentDim, new Vector2(700, 560), Vector2.zero);
            UIFactory.Image(root, UIFactory.RoundedSprite, UIFactory.PanelBg, new Vector2(688, 548), Vector2.zero);

            _title = UIFactory.Text(root, "", 38, UIFactory.TextMain, TextAlignmentOptions.Left, new Vector2(620, 46), new Vector2(0, 236));
            _subtitle = UIFactory.Text(root, "", 20, UIFactory.TextDim, TextAlignmentOptions.Left, new Vector2(620, 28), new Vector2(0, 198));
            UIFactory.Image(root, UIFactory.WhiteSprite, new Color(0.35f, 0.92f, 1f, 0.25f), new Vector2(620, 2), new Vector2(0, 176));

            _stats = UIFactory.Text(root, "", 21, UIFactory.TextMain, TextAlignmentOptions.TopLeft, new Vector2(620, 124), new Vector2(0, 112));
            _atmo = UIFactory.Text(root, "", 20, UIFactory.TextDim, TextAlignmentOptions.TopLeft, new Vector2(620, 26), new Vector2(0, 42));
            _scanText = UIFactory.Text(root, "", 18, UIFactory.Accent, TextAlignmentOptions.Left, new Vector2(300, 24), new Vector2(-160, 12));
            _facts = UIFactory.Text(root, "", 20, new Color(0.82f, 0.9f, 0.98f), TextAlignmentOptions.TopLeft, new Vector2(620, 150), new Vector2(0, -84));

            _warpButton = UIFactory.Button(root, "跃迁", new Vector2(190, 54), new Vector2(-228, -232),
                () => { if (Target != null && ShipController.Instance != null) ShipController.Instance.StartWarp(Target); },
                23f, new Color(0.07f, 0.28f, 0.36f, 0.98f));
            _warpLabel = _warpButton.GetComponentInChildren<TextMeshProUGUI>();

            _pinButton = UIFactory.Button(root, "钉住", new Vector2(150, 54), new Vector2(-20, -232), TogglePin, 22f);
            _pinLabel = _pinButton.GetComponentInChildren<TextMeshProUGUI>();

            _closeButton = UIFactory.Button(root, "关闭 (B)", new Vector2(160, 54), new Vector2(204, -232), Close, 22f);
        }

        void TogglePin()
        {
            _pinned = !_pinned;
            if (_pinLabel != null) _pinLabel.text = _pinned ? "跟随" : "钉住";
            GameEvents.ShowToast(_pinned ? "面板已钉住" : "面板跟随目标", 1.4f);
        }

        public void Toggle(CelestialBody body)
        {
            if (body == null) return;
            if (_open && Target == body) Close();
            else Open(body);
        }

        public void Open(CelestialBody body)
        {
            if (body == null) return;
            Target = body;
            _open = true;
            _pinned = false;
            if (_pinLabel != null) _pinLabel.text = "钉住";
            UiState.InfoOpen = true;
            UiState.Refresh();
            SetVisible(true);
            PlaceNow();
            _fade = 1f;
            RefreshContent();
            GameEvents.ShowToast("A 查看信息，B 关闭", 1.6f);
        }

        void PlaceNow()
        {
            var head = PlayerRig.Head;
            if (head == null || Target == null) return;
            Vector3 dir = (Target.transform.position - head.position).normalized;
            Vector3 rotated = Quaternion.AngleAxis(17f, Vector3.up) * dir;
            _canvas.transform.position = head.position + rotated * 1.5f + Vector3.down * 0.04f;
            Vector3 toHead = head.position - _canvas.transform.position;
            if (toHead.sqrMagnitude > 0.001f)
                _canvas.transform.rotation = Quaternion.LookRotation(-toHead.normalized, Vector3.up);
        }

        public void Close()
        {
            if (!_open) return;
            _open = false;
            UiState.InfoOpen = false;
            UiState.Refresh();
            SetVisible(false);
        }

        void SetVisible(bool visible)
        {
            if (_group != null)
            {
                _group.alpha = visible ? 1f : 0f;
                _group.blocksRaycasts = visible;
                _group.interactable = visible;
            }
            _canvas.gameObject.SetActive(visible);
        }

        void Update()
        {
            if (!_open) return;
            if (Target == null) { Close(); return; }

            var head = PlayerRig.Head;
            if (head == null) return;

            if (!_pinned)
            {
                Vector3 dir = (Target.transform.position - head.position).normalized;
                Vector3 rotated = Quaternion.AngleAxis(17f, Vector3.up) * dir;
                Vector3 desired = head.position + rotated * 1.5f + Vector3.down * 0.04f;
                _canvas.transform.position = Vector3.Lerp(_canvas.transform.position, desired, 1f - Mathf.Exp(-7f * Time.deltaTime));
            }
            Vector3 toHead = head.position - _canvas.transform.position;
            if (toHead.sqrMagnitude > 0.001f)
                _canvas.transform.rotation = Quaternion.LookRotation(-toHead.normalized, Vector3.up);

            Vector3 toTarget = (Target.transform.position - head.position).normalized;
            float facing = Vector3.Dot(head.forward, toTarget);
            float wanted = facing > -0.35f ? 1f : 0f;
            _fade = Mathf.MoveTowards(_fade, wanted, Time.deltaTime * 4f);
            _group.alpha = _fade;
            _group.blocksRaycasts = _fade > 0.6f;
            _group.interactable = _fade > 0.6f;

            _refreshTimer -= Time.deltaTime;
            if (_refreshTimer <= 0f)
            {
                _refreshTimer = 0.2f;
                RefreshContent();
            }

            if (PlayerInput.Instance != null && PlayerInput.Instance.SecondaryRightPressed && _fade > 0.5f)
                Close();
        }

        void RefreshContent()
        {
            if (Target == null) return;
            var def = Target.Def;
            var head = PlayerRig.Head != null ? PlayerRig.Head.position : transform.position;
            float radii = Target.DistanceInRadii(head);
            bool l2 = Target.Scanned || radii <= 20f;
            bool l3 = Target.Scanned || radii <= 10f;

            _title.text = def.NameCn + "  <size=52%><color=#7fa8c4>" + def.NameEn + "</color></size>";
            _subtitle.text = TypeName(def) + "   ·   " + Target.DistanceLabel(head) +
                             (Target.Scanned ? "   ·   <color=#63e6c0>已扫描</color>" : "");

            var sb = new StringBuilder();
            sb.Append(Row("直径", (def.RadiusKm * 2.0).ToString("N0") + " km", "自转", RotationText(def)));
            sb.Append(Row(def.Type == BodyType.Moon ? "轨道半径" : "距日距离",
                def.Type == BodyType.Moon ? def.MoonOrbitKm.ToString("N0") + " km" : def.A.ToString("0.000") + " AU",
                "公转周期", PeriodText(def.OrbitalPeriodDays)));
            if (l2)
            {
                sb.Append(Row("质量", MassText(def.MassKg), "表面重力", def.GravityMs2.ToString("0.00") + " m/s²"));
                sb.Append(Row("轴倾角", def.AxialTiltDeg.ToString("0.0") + "°", "卫星数", def.MoonCount.ToString()));
                sb.Append(Row("表面温度", def.Temperature, "类型", TypeName(def)));
            }
            else
            {
                sb.Append("<color=#8fb8d4>接近至 20R 或完成扫描，解锁质量、重力与大气数据。</color>\n");
                sb.Append(Row("轴倾角", def.AxialTiltDeg.ToString("0.0") + "°", "卫星数", def.MoonCount.ToString()));
            }
            _stats.text = sb.ToString();
            _atmo.text = l2
                ? "<color=#7fd4ff>大气</color>  " + def.Atmosphere
                : "<color=#7fd4ff>大气</color>  <color=#5f7c92>尚未解锁</color>";

            if (l3)
            {
                var facts = new StringBuilder();
                facts.Append("<color=#7fd4ff>知识卡</color>\n");
                foreach (var f in def.Facts)
                    facts.Append("• ").Append(f).Append('\n');
                _facts.text = facts.ToString();
            }
            else
            {
                _facts.text = "<color=#5f7c92>接近至 10R 解锁 " + (def.Facts != null ? def.Facts.Length : 0) + " 条知识卡。</color>";
            }

            if (Target.Scanned)
                _scanText.text = "<color=#63e6c0>扫描完成  100%</color>";
            else if (IsScanningRadius(radii))
                _scanText.text = "自动扫描  " + (ScanPct() * 100f).ToString("0") + "%";
            else
                _scanText.text = "<color=#5f7c92>扫描范围：20R 以内</color>";

            bool canWarp = Vector3.Distance(head, Target.transform.position) > 1200f;
            if (_warpLabel != null)
            {
                _warpLabel.text = canWarp ? "跃迁" : "距离过近";
                _warpLabel.color = canWarp ? UIFactory.TextMain : UIFactory.TextDim;
            }
            if (_warpButton != null) _warpButton.interactable = canWarp;
        }

        bool IsScanningRadius(float radii) => radii <= 20f;
        float ScanPct() => TargetingSystem.Instance != null ? TargetingSystem.Instance.ScanProgress01 : 0f;

        static string Row(string k1, string v1, string k2, string v2)
        {
            return "<color=#7fd4ff>" + k1 + "</color>  " + v1 + "        <color=#7fd4ff>" + k2 + "</color>  " + v2 + "\n";
        }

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
