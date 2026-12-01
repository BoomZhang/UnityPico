using System;
using UnityEngine;

namespace SolarWanderer
{
    /// <summary>
    /// 锁定系统：手柄/手势射线优先，其次头部视线锥；支持停留防抖、X-Ray 描边、
    /// 自动扫描、接近时时间倍率限制。
    /// </summary>
    public class TargetingSystem : MonoBehaviour
    {
        public static TargetingSystem Instance { get; private set; }

        public CelestialBody Locked { get; private set; }
        public CelestialBody Hovered { get; private set; }
        public float ScanProgress01 { get; private set; }
        public bool IsScanning => Locked != null && !Locked.Scanned && ScanProgress01 > 0.001f;

        CelestialBody _pending;
        float _dwell;
        float _lockCooldown;
        float _limitCooldown;
        bool _rayCandidate;

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public event Action<CelestialBody> LockChanged;

        void Update()
        {
            var input = PlayerInput.Instance;
            var solar = SolarSystemController.Instance;
            if (input == null || solar == null) return;

            float dt = Time.deltaTime;
            _lockCooldown = Mathf.Max(0f, _lockCooldown - dt);
            _limitCooldown -= dt;

            if (PlayerRig.DesktopMode && PlayerRig.Camera != null)
            {
                EvaluateCandidate(PlayerRig.Camera.transform.position, PlayerRig.Camera.transform.forward, false);
            }
            else if (PlayerRig.RightHand != null && PlayerRig.RightHand.gameObject.activeInHierarchy)
            {
                EvaluateCandidate(PlayerRig.RightHand.position, PlayerRig.RightHand.forward, true);
            }
            else if (PlayerRig.Head != null)
            {
                EvaluateCandidate(PlayerRig.Head.position, PlayerRig.Head.forward, false);
            }

            if (input.LockPressed && _lockCooldown <= 0f)
            {
                _lockCooldown = 0.3f;
                if (Locked != null)
                {
                    SetLocked(null);
                }
                else if (Hovered != null)
                {
                    SetLocked(Hovered);
                    if (ShipController.Instance != null) ShipController.Instance.Haptic(0.35f, 0.06f);
                }
            }

            if (input.WarpPressed && Locked != null && ShipController.Instance != null)
                ShipController.Instance.StartWarp(Locked);

            UpdateScan(dt);
            UpdateProximityRules();
        }

        void EvaluateCandidate(Vector3 origin, Vector3 dir, bool ray)
        {
            var solar = SolarSystemController.Instance;
            if (solar == null) return;

            CelestialBody best = null;
            float bestScore = float.MaxValue;
            _rayCandidate = ray;

            foreach (var body in solar.Bodies)
            {
                Vector3 to = body.transform.position - origin;
                float dist = to.magnitude;
                if (dist < body.VisualRadius * 0.8f) continue;
                float angle = Vector3.Angle(dir, to);
                float apparent = Mathf.Atan2(body.VisualRadius, dist) * Mathf.Rad2Deg;
                float threshold = ray
                    ? Mathf.Max(0.8f, apparent * 1.2f)
                    : Mathf.Clamp(apparent * 1.35f + 1.6f, 2f, 9f);

                if (angle <= threshold)
                {
                    float score = angle + dist * 1e-7f;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        best = body;
                    }
                }
            }

            if (best != _pending)
            {
                _pending = best;
                _dwell = 0f;
            }
            else
            {
                _dwell += Time.deltaTime;
            }

            float required = ray ? 0.15f : 0.8f;
            if (_dwell >= required && best != Hovered)
            {
                if (Hovered != null) Hovered.SetHovered(false);
                Hovered = best;
                if (Hovered != null) Hovered.SetHovered(true);
            }
            else if (best == null && Hovered != null && _dwell > required)
            {
                Hovered.SetHovered(false);
                Hovered = null;
            }
        }

        public void SetLocked(CelestialBody body)
        {
            if (Locked == body) return;
            if (Locked != null) Locked.SetLocked(false);
            Locked = body;
            if (Locked != null)
            {
                Locked.SetLocked(true);
                Locked.Visited = true;
                GameEvents.RaiseBodyVisited(Locked);
                AudioDirector.PlayLockStatic();
            }
            LockChanged?.Invoke(Locked);
            GameEvents.RaiseLockChanged(Locked);
            ScanProgress01 = Locked != null && Locked.Scanned ? 1f : 0f;
        }

        void UpdateScan(float dt)
        {
            if (Locked == null)
            {
                ScanProgress01 = 0f;
                return;
            }

            var head = PlayerRig.Head != null ? PlayerRig.Head.position : transform.position;
            float radii = Locked.DistanceInRadii(head);

            if (Locked.Scanned)
            {
                ScanProgress01 = 1f;
                return;
            }

            if (radii <= 20f)
            {
                ScanProgress01 += dt / 2f;
                if (ScanProgress01 >= 1f)
                {
                    ScanProgress01 = 1f;
                    Locked.Scanned = true;
                    GameEvents.RaiseScanCompleted(Locked);
                    GameEvents.ShowToast("扫描完成：" + Locked.Def.NameCn + " 详细数据已解锁", 2.6f);
                    AudioDirector.PlayScanStatic();
                    if (ShipController.Instance != null) ShipController.Instance.Haptic(0.25f, 0.08f);
                }
            }
            else
            {
                ScanProgress01 = Mathf.Max(0f, ScanProgress01 - dt * 0.5f);
            }

            if (Locked.Visited && radii > 50f)
            {
                // 远离目标后保持已完成状态
            }
        }

        void UpdateProximityRules()
        {
            var time = TimeService.Instance;
            if (time == null || _limitCooldown > 0f) return;
            var head = PlayerRig.Head != null ? PlayerRig.Head.position : transform.position;

            if (Locked != null)
            {
                float radii = Locked.DistanceInRadii(head);
                if (radii < 10f && time.SpeedIndex > 2)
                {
                    if (time.LimitSpeed(2, "已进入环绕层")) _limitCooldown = 3f;
                }
                else if (radii < 50f && time.SpeedIndex > 3)
                {
                    if (time.LimitSpeed(3, "接近 " + Locked.Def.NameCn)) _limitCooldown = 3f;
                }
            }
        }
    }
}
