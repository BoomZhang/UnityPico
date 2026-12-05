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
            "⑤ 推动左摇杆（或 W）向前，接近锁定的目标。",
            "⑥ 目标信息会自动显示在座舱屏幕上，无需按键。",
            "⑦ 靠近目标或完成扫描，可解锁质量、大气与知识卡。",
            "⑧ 在主控台打开「时间控制」页，试试「1 天/秒」。",
            "⑨ 锁定火星，在「天体信息」页点击「跃迁」（或按 R）。",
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
                    advance = _stepTime > 1.2f && targeting != null && targeting.Locked != null;
                    break;
                case 6:
                    advance = (targeting != null && targeting.Locked != null && targeting.Locked.Scanned) ||
                              _stepTime > 8f;
                    break;
                case 7:
                    advance = time != null && time.SpeedIndex >= 3;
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

    /// <summary>全局快捷键路由：A/B/X/Y/Menu 与主控台分页切换。</summary>
    public class GameHotkeys : MonoBehaviour
    {
        void Update()
        {
            var input = PlayerInput.Instance;
            if (input == null) return;

            if (input.MenuRightPressed) CockpitConsole.Instance?.NextTab();
            if (input.MenuLeftPressed) CockpitConsole.Instance?.PrevTab();

            if (input.PrimaryLeftPressed) TimeService.Instance?.StepSpeed(-1);
            if (input.SecondaryLeftPressed) TimeService.Instance?.StepSpeed(1);

            if (input.LeftStickClickPressed) ShipController.Instance?.ToggleVerticalMode();

        }
    }
}
