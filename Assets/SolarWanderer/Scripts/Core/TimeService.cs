using System;
using UnityEngine;

namespace SolarWanderer
{
    public static class GameEvents
    {
        public static event Action<string, float> Toast;
        public static event Action<CelestialBody> LockChanged;
        public static event Action<CelestialBody> ScanCompleted;
        public static event Action<CelestialBody> WarpArrived;
        public static event Action<CelestialBody> BodyVisited;
        public static event Action ScaleModeChanged;

        public static void ShowToast(string message, float duration = 2.6f) => Toast?.Invoke(message, duration);
        public static void RaiseLockChanged(CelestialBody body) => LockChanged?.Invoke(body);
        public static void RaiseScanCompleted(CelestialBody body) => ScanCompleted?.Invoke(body);
        public static void RaiseWarpArrived(CelestialBody body) => WarpArrived?.Invoke(body);
        public static void RaiseBodyVisited(CelestialBody body) => BodyVisited?.Invoke(body);
        public static void RaiseScaleModeChanged() => ScaleModeChanged?.Invoke();
    }

    /// <summary>
    /// 模拟时间服务：儒略日驱动，6 档倍率，支持暂停与日期跳转。
    /// 倍率切换在 0.3 秒内平滑过渡，避免天体速度突变。
    /// </summary>
    public class TimeService : MonoBehaviour
    {
        public static TimeService Instance { get; private set; }

        public static readonly double[] SpeedPresets = { 1.0, 60.0, 3600.0, 86400.0, 2592000.0, 31536000.0 };
        public static readonly string[] SpeedLabels = { "实时", "60×", "1 小时/秒", "1 天/秒", "30 天/秒", "1 年/秒" };
        public static readonly string[] SpeedShortLabels = { "1×", "60×", "1h/s", "1d/s", "30d/s", "1y/s" };

        double _jd;
        double _displaySpeed;
        double _targetSpeed;
        int _speedIndex;
        bool _paused;

        public double JulianDate => _jd;
        public int SpeedIndex => _speedIndex;
        public bool Paused => _paused;
        public double SimSpeed => _displaySpeed;
        public DateTime CurrentDate => DateTime.FromOADate(_jd - 2415018.5);
        public bool IsHighSpeed => !_paused && _speedIndex >= 3;

        public event Action SpeedChanged;

        static readonly DateTime Epoch = new DateTime(2026, 11, 9, 0, 0, 0, DateTimeKind.Utc);

        void Awake()
        {
            Instance = this;
            _jd = ToJulian(DateTime.UtcNow);
            // 若系统时间异常，退回策划日期
            if (_jd < 2451545.0) _jd = ToJulian(Epoch);
            _displaySpeed = 0;
            _targetSpeed = 0;
            _paused = false;
            _speedIndex = 0;
        }

        void Update()
        {
            double target = _paused ? 0.0 : SpeedPresets[_speedIndex];
            // 0.3 秒平滑过渡（指数逼近，按对数尺度）
            double k = 1.0 - Math.Exp(-Time.unscaledDeltaTime / 0.09);
            if (_displaySpeed <= 0.001 || target <= 0.001)
                _displaySpeed = Mathf.Lerp((float)_displaySpeed, (float)target, (float)k);
            else
                _displaySpeed = Math.Exp(Math.Log(_displaySpeed) + (Math.Log(target) - Math.Log(_displaySpeed)) * k);

            _jd += Time.unscaledDeltaTime * _displaySpeed / 86400.0;
        }

        public void SetSpeedIndex(int index)
        {
            index = Mathf.Clamp(index, 0, SpeedPresets.Length - 1);
            if (_speedIndex == index && !_paused) return;
            _speedIndex = index;
            _paused = false;
            SpeedChanged?.Invoke();
        }

        public void StepSpeed(int dir)
        {
            SetSpeedIndex(_speedIndex + dir);
            GameEvents.ShowToast("时间倍率：" + SpeedLabels[_speedIndex], 1.4f);
        }

        public void TogglePause()
        {
            _paused = !_paused;
            SpeedChanged?.Invoke();
            GameEvents.ShowToast(_paused ? "时间已暂停" : "时间继续", 1.4f);
        }

        public void SetPaused(bool paused)
        {
            if (_paused == paused) return;
            _paused = paused;
            SpeedChanged?.Invoke();
        }

        public void ShiftDays(int days)
        {
            _jd += days;
            SpeedChanged?.Invoke();
            GameEvents.ShowToast("时间已" + (days > 0 ? "前进 " : "回退 ") + Mathf.Abs(days) + " 天", 1.6f);
        }

        public void JumpToDate(DateTime date)
        {
            _jd = ToJulian(date);
            SpeedChanged?.Invoke();
            GameEvents.ShowToast("时间已跳转到 " + date.ToString("yyyy-MM-dd"), 2f);
        }

        public void BackToToday()
        {
            _jd = ToJulian(DateTime.UtcNow);
            SpeedChanged?.Invoke();
            GameEvents.ShowToast("已回到今天", 2f);
        }

        /// <summary>接近天体时限制时间倍率，返回是否发生了变化。</summary>
        public bool LimitSpeed(int maxIndex, string reason)
        {
            if (_paused || _speedIndex <= maxIndex) return false;
            _speedIndex = maxIndex;
            SpeedChanged?.Invoke();
            GameEvents.ShowToast(reason + "，时间倍率已自动降至 " + SpeedLabels[maxIndex], 3f);
            return true;
        }

        public string FormatDate()
        {
            return CurrentDate.ToString("yyyy-MM-dd  HH:mm");
        }

        static double ToJulian(DateTime dt)
        {
            return dt.ToOADate() + 2415018.5;
        }
    }
}
