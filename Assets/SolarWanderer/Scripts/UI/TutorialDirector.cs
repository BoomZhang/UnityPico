using UnityEngine;

namespace SolarWanderer
{
    /// <summary>新手引导：手腕提示 + 世界内浮标式分步教学，可跳过、可重播。</summary>
    public class TutorialDirector : MonoBehaviour
    {
        public static TutorialDirector Instance { get; private set; }

        public int Step { get; private set; }
        public string CurrentHint { get; private set; } = "";

        float _stepTime;
        Vector3 _stepStartPos;
        float _lookAccum;
        bool _infoOpened;
        bool _warpedMars;
        bool _done;
        float _bHold;
        float _doneTimer;

        static readonly string[] Hints =
        {
            "① 环顾四周：转动头部，看看地球与月球。",
            "② 推动左摇杆，让飞船移动起来。",
            "③ 推动右摇杆，调整飞船的朝向。",
            "④ 注视月球，按住右握把锁定目标。",
            "⑤ 按住右扳机，向锁定目标冲刺接近。",
            "⑥ 按 A 打开天体信息面板。",
            "⑦ 按 B 关闭面板——信息随时可以再看。",
            "⑧ 按右手 Menu 打开时间面板，试试「1 天/秒」。",
            "⑨ 锁定火星，在信息面板中点击「跃迁」（或按 R）。",
            "自由探索太阳系：锁定任意天体，靠近它，解锁知识卡。"
        };

        void Awake()
        {
            Instance = this;
            Restart();
        }

        void OnDestroy()
        {
            GameEvents.WarpArrived -= OnWarpArrived;
            if (Instance == this) Instance = null;
        }

        void OnEnable()
        {
            GameEvents.WarpArrived += OnWarpArrived;
        }

        void OnDisable()
        {
            GameEvents.WarpArrived -= OnWarpArrived;
        }

        void OnWarpArrived(CelestialBody body)
        {
            if (body != null && body.Def.Id == "mars") _warpedMars = true;
        }

        public void Restart()
        {
            Step = 0;
            _stepTime = 0f;
            _lookAccum = 0f;
            _infoOpened = false;
            _warpedMars = false;
            _done = false;
            _doneTimer = 0f;
            _bHold = 0f;
            _stepStartPos = PlayerRig.Head != null ? PlayerRig.Head.position : Vector3.zero;
            CurrentHint = Hints[0];
        }

        public void Skip()
        {
            Step = Hints.Length - 1;
            _done = true;
            _doneTimer = 8f;
            CurrentHint = Hints[Step];
            GameEvents.ShowToast("已跳过新手引导，进入自由探索", 2.5f);
        }

        void Update()
        {
            var input = PlayerInput.Instance;
            var ship = ShipController.Instance;
            var targeting = TargetingSystem.Instance;
            var time = TimeService.Instance;
            if (input == null || ship == null) return;

            _stepTime += Time.deltaTime;
            _lookAccum += input.Look.magnitude > 0.35f ? Time.deltaTime : 0f;

            if (input.SecondaryRightHeld) _bHold += Time.deltaTime;
            else _bHold = 0f;
            if (_bHold > 1.2f && Step < Hints.Length - 1)
            {
                Skip();
                return;
            }

            if (_done)
            {
                _doneTimer -= Time.deltaTime;
                CurrentHint = _doneTimer > 0f ? Hints[Hints.Length - 1] : "";
                return;
            }

            CurrentHint = Hints[Step];
            bool advance = false;

            switch (Step)
            {
                case 0:
                    advance = _stepTime > 7f;
                    break;
                case 1:
                    if (_stepTime < 0.2f) _stepStartPos = PlayerRig.Head != null ? PlayerRig.Head.position : ship.transform.position;
                    advance = Vector3.Distance(_stepStartPos, PlayerRig.Head != null ? PlayerRig.Head.position : ship.transform.position) > 12f;
                    break;
                case 2:
                    advance = _lookAccum > 0.9f;
                    break;
                case 3:
                    advance = targeting != null && targeting.Locked != null;
                    break;
                case 4:
                    advance = targeting != null && targeting.Locked != null &&
                              targeting.Locked.DistanceInRadii(PlayerRig.Head.position) < 12f;
                    break;
                case 5:
                    if (UiState.InfoOpen) { _infoOpened = true; advance = true; }
                    break;
                case 6:
                    advance = _infoOpened && !UiState.InfoOpen && _stepTime > 0.5f;
                    break;
                case 7:
                    advance = UiState.WristOpen || (time != null && time.SpeedIndex >= 3);
                    break;
                case 8:
                    advance = _warpedMars;
                    break;
            }

            if (advance)
            {
                Step = Mathf.Min(Step + 1, Hints.Length - 1);
                _stepTime = 0f;
                _lookAccum = 0f;
                if (Step >= Hints.Length - 1)
                {
                    _done = true;
                    _doneTimer = 10f;
                    GameEvents.ShowToast("引导完成：太阳系已向你开放", 3f);
                }
                else
                {
                    GameEvents.ShowToast("下一步已更新", 1f);
                }
                _stepStartPos = PlayerRig.Head != null ? PlayerRig.Head.position : ship.transform.position;
            }
        }
    }

    /// <summary>全局快捷键路由：A/B/X/Y/Menu 与面板开关。</summary>
    public class GameHotkeys : MonoBehaviour
    {
        void Update()
        {
            var input = PlayerInput.Instance;
            if (input == null) return;

            if (input.MenuRightPressed) WristPanel.Instance?.Toggle();
            if (input.MenuLeftPressed) MenuPanel.Instance?.Toggle();

            if (input.PrimaryLeftPressed) TimeService.Instance?.StepSpeed(-1);
            if (input.SecondaryLeftPressed) TimeService.Instance?.StepSpeed(1);

            if (input.LeftStickClickPressed) ShipController.Instance?.ToggleVerticalMode();

            if (input.PrimaryRightPressed)
            {
                if (UiState.MenuOpen || UiState.WristOpen) return;
                if (UiState.InfoOpen)
                {
                    InfoPanelController.Instance?.Close();
                    return;
                }
                var body = TargetingSystem.Instance?.Locked ?? TargetingSystem.Instance?.Hovered;
                if (body != null) InfoPanelController.Instance?.Open(body);
            }
        }
    }
}
