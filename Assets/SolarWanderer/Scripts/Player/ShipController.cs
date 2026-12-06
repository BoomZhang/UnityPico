using System;
using UnityEngine;
using UnityEngine.XR;

namespace SolarWanderer
{
    public enum FlightState
    {
        FreeFlight,
        Locked,
        Warping,
        AutoPilot,
        AutoOrbit
    }

    /// <summary>
    /// 飞船飞行控制：自由飞行 / 锁定对齐 / 冲刺 / 微调 / 自动刹车 /
    /// 接近辅助 / 软碰撞 / 跃迁 / 自动环绕。
    /// </summary>
    [DefaultExecutionOrder(20)]
    public class ShipController : MonoBehaviour
    {
        public static ShipController Instance { get; private set; }

        public FlightState State { get; private set; } = FlightState.FreeFlight;
        public float SpeedMs => _velocity.magnitude;
        public float Throttle { get; private set; }
        public bool AssistActive { get; private set; }
        public bool VerticalMode { get; private set; }
        public float WarpCharge01 => Mathf.Clamp01(_warpTimer / WarpChargeTime);
        public bool IsWarping => State == FlightState.Warping;
        public bool IsAutoOrbiting => State == FlightState.AutoOrbit;
        public bool IsAutoPiloting => State == FlightState.AutoPilot;
        public bool IsOverviewFlight => State == FlightState.AutoPilot && _autoToOverview;
        public CelestialBody AutoTarget => _autoTarget;
        public float AutoPilotProgress01 { get; private set; }
        public CelestialBody LockedBody => TargetingSystem.Instance != null ? TargetingSystem.Instance.Locked : null;
        public event Action<FlightState> StateChanged;

        /// <summary>模拟器下头显位置被锁定到座位；此时渲染位姿与 Update 阶段的追踪位姿不同。</summary>
        public bool SeatLocked => _emulatorHeadDrive && _headDriveReady;
        public Vector3 SeatWorldPosition => transform.TransformPoint(_seatRootLocal);

        const float WarpChargeTime = 1.5f;
        const float WarpCooldown = 2f;
        const float WarpOffsetR = 20f;

        Vector3 _velocity;
        float _warpTimer;
        float _warpCooldown;
        CelestialBody _warpTarget;
        float _manualLookTimer;
        float _aHoldTimer;
        float _collisionCooldown;
        float _sunWarnTimer;
        Vector3 _lastSafePos;
        bool _started;

        // 模拟器兼容：键盘导航只移动虚拟头显，这里把头显位移转成整船位移并锁定座位
        bool _emulatorHeadDrive;
        bool _headDriveReady;
        float _headDriveWarmup = 1.5f;
        Vector3 _seatRootLocal;
        Vector3 _lastHeadLocal;
        bool _skipHeadDelta;

        // 自动环绕 / 自动导航
        CelestialBody _autoTarget;
        float _orbitRadius;
        float _orbitAngle;
        float _orbitHeight;
        float _orbitSpeed = 5f;
        float _autoStartDistance;
        bool _autoToOverview;
        Vector3 _overviewDest;
        Vector3 _overviewLook;

        static readonly Vector2[] SpeedBands =
        {
            new Vector2(5000f, 800f),
            new Vector2(1000f, 300f),
            new Vector2(200f, 100f),
            new Vector2(50f, 30f),
            new Vector2(10f, 10f),
            new Vector2(0f, 3f)
        };

        void Awake()
        {
            Instance = this;
            PlayerRig.Resolve();
        }

        void OnDestroy()
        {
            ScaleService.Changed -= OnScaleChanged;
            if (Instance == this) Instance = null;
        }

        void OnEnable()
        {
            ScaleService.Changed += OnScaleChanged;
            Application.onBeforeRender += LockSeatBeforeRender;
        }

        void OnDisable()
        {
            ScaleService.Changed -= OnScaleChanged;
            Application.onBeforeRender -= LockSeatBeforeRender;
        }

        void OnScaleChanged()
        {
            if (_autoTarget == null || State != FlightState.AutoOrbit) return;
            _orbitRadius = OrbitRadiusFor(_autoTarget);
            Vector3 center = _autoTarget.transform.position;
            Vector3 observer = PlayerRig.Head != null ? PlayerRig.Head.position : transform.position;
            Vector3 offset = observer - center;
            Vector3 flat = new Vector3(offset.x, 0f, offset.z);
            if (flat.sqrMagnitude < 0.0001f) flat = Vector3.back;
            observer = center + flat.normalized * _orbitRadius + Vector3.up * _orbitHeight;
            Quaternion rotation = Quaternion.LookRotation(center - observer, Vector3.up);
            PlaceObserver(observer, rotation);
        }

        void Start()
        {
            SpawnNearEarth();
            _lastSafePos = transform.position;
            _emulatorHeadDrive = DetectEmulatorHeadDrive();
            _started = true;
            Debug.Log("[SolarWanderer] deviceModel=" + SystemInfo.deviceModel +
                      " deviceName=" + SystemInfo.deviceName +
                      " emulatorHeadDrive=" + _emulatorHeadDrive);
        }

        static bool DetectEmulatorHeadDrive()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            string model = (SystemInfo.deviceModel ?? string.Empty).ToLowerInvariant();
            string name = (SystemInfo.deviceName ?? string.Empty).ToLowerInvariant();
            if (model.Contains("swan") || name.Contains("emulator")) return true;
            try
            {
                using (var props = new AndroidJavaClass("android.os.SystemProperties"))
                    return props.CallStatic<string>("get", "ro.kernel.qemu") == "1";
            }
            catch { }
#endif
            return false;
        }

        /// <summary>
        /// 模拟器键盘导航会平移虚拟头显而不是飞船。把头显的平移量转移给飞船根节点，
        /// 并把头显锁回座位，避免相机穿出座舱产生近裁剪碎片，同时让“前进”表现为飞船移动。
        /// </summary>
        void LateUpdate()
        {
            if (!_emulatorHeadDrive) return;
            var head = PlayerRig.Head;
            if (head == null || head.parent == null) return;

            if (!_headDriveReady)
            {
                _headDriveWarmup -= Time.deltaTime;
                Vector3 headRoot = transform.InverseTransformPoint(head.position);
                if (headRoot.sqrMagnitude > 0.01f)
                {
                    // 座舱座位固定在船体中线上，只保留眼高，避免沿用小屋场景的横向站位
                    _seatRootLocal = new Vector3(0f, Mathf.Clamp(headRoot.y, 1.4f, 1.8f), 0f);
                }
                _lastHeadLocal = head.localPosition;
                if (_headDriveWarmup <= 0f && _seatRootLocal.sqrMagnitude > 0.01f)
                {
                    _headDriveReady = true;
                    Debug.Log("[SolarWanderer] emulator seat locked at " + _seatRootLocal);
                }
                return;
            }

            Vector3 current = head.localPosition;
            Vector3 delta = _skipHeadDelta ? Vector3.zero : current - _lastHeadLocal;
            _lastHeadLocal = current;
            _skipHeadDelta = false;

            Vector3 flat = new Vector3(delta.x, 0f, delta.z);
            if (flat.sqrMagnitude > 0.000004f && flat.sqrMagnitude < 6.25f)
                transform.position += head.parent.TransformVector(flat * 6f);

            // 以船体空间中的座位点锁定相机，避免父级偏移导致相机被抬起或移出座舱
            head.position = transform.TransformPoint(_seatRootLocal);
        }

        void LockSeatBeforeRender()
        {
            if (!_emulatorHeadDrive || !_headDriveReady) return;
            var head = PlayerRig.Head;
            if (head != null) head.position = transform.TransformPoint(_seatRootLocal);
        }

        public void SpawnNearEarth()
        {
            var solar = SolarSystemController.Instance;
            if (solar == null) return;
            var earth = solar.Get("earth");
            if (earth == null) return;

            Vector3 earthPos = earth.transform.position;
            Vector3 sunward = (Vector3.zero - earthPos).normalized;
            Vector3 start = earthPos + sunward * (earth.VisualRadius * 20f);
            transform.position = start;
            Vector3 look = earthPos - start;
            if (look.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.LookRotation(look.normalized, Vector3.up);
            _velocity = Vector3.zero;
            _lastSafePos = start;
        }

        // 小卫星真实半径只有几毫米到几厘米；5R 相机会进入天体或近裁剪面。
        // 传送/环绕使用最小观察距离，不妨碍 LOD 继续按真实视觉半径计算角直径。
        public static float ObserverDistanceFor(CelestialBody body, float radii)
        {
            if (body == null) return 0.35f;
            return Mathf.Max(body.VisualRadius * radii, body.VisualRadius < 0.25f ? 0.12f : 0f);
        }

        /// <summary>把观察者（头显）放到指定世界坐标，并让飞船根节点补偿座位高度。</summary>
        void PlaceObserver(Vector3 observerPosition, Quaternion rotation)
        {
            Vector3 headLocal = PlayerRig.Head != null
                ? transform.InverseTransformPoint(PlayerRig.Head.position)
                : new Vector3(0f, 1.65f, 0f);
            transform.rotation = rotation;
            transform.position = observerPosition - rotation * headLocal;
            if (_emulatorHeadDrive)
                _lastHeadLocal = PlayerRig.Head != null ? PlayerRig.Head.localPosition : _lastHeadLocal;
            UpdateCameraClipForTarget();
        }

        void UpdateCameraClipForTarget()
        {
            var cam = PlayerRig.Camera;
            if (cam == null) return;
            bool microTarget = LockedBody != null && LockedBody.VisualRadius < 0.025f &&
                               Vector3.Distance(cam.transform.position, LockedBody.transform.position) < 2f;
            cam.nearClipPlane = microTarget ? 0.025f : 0.05f;
        }

        public void TeleportTo(CelestialBody body, float radii = 20f)
        {
            if (body == null) return;
            Vector3 target = PlayerRig.Head != null ? PlayerRig.Head.position : transform.position;
            Vector3 dir = (target - body.transform.position);
            if (dir.sqrMagnitude < 0.001f) dir = Vector3.up;
            dir.Normalize();
            Vector3 pos = body.transform.position + dir * ObserverDistanceFor(body, radii);
            Vector3 look = body.transform.position - pos;
            Quaternion rotation = look.sqrMagnitude > 0.001f
                ? Quaternion.LookRotation(look.normalized, Vector3.up)
                : transform.rotation;
            PlaceObserver(pos, rotation);
            _autoTarget = null;
            _warpTarget = null;
            _velocity = Vector3.zero;
            _lastSafePos = transform.position;
            _warpTimer = 0f;
            _autoToOverview = false;
            AutoPilotProgress01 = 0f;
            SetState(LockedBody != null ? FlightState.Locked : FlightState.FreeFlight);
            SolarSystemController.Instance?.RefreshAllLods();
        }

        public void NotifyOriginShifted(Vector3 delta)
        {
            _lastSafePos += delta;
            _overviewDest += delta;
            _overviewLook += delta;
        }

        void RebaseOriginIfNeeded()
        {
            if (transform.position.sqrMagnitude < 4000f * 4000f) return;
            Vector3 oldPosition = transform.position;
            Vector3 delta = -oldPosition;

            var solar = SolarSystemController.Instance;
            if (solar == null) return;
            solar.ShiftOrigin(delta);
            FindAnyObjectByType<AsteroidBelt>()?.ShiftOrigin(delta);

            transform.position = Vector3.zero;
            NotifyOriginShifted(delta);
            _lastHeadLocal = PlayerRig.Head != null ? PlayerRig.Head.localPosition : _lastHeadLocal;
            _skipHeadDelta = true;
            solar.RefreshAllLods();
            Debug.Log("[SolarWanderer] floating origin rebased, oldPos=" + oldPosition);
        }

        void Update()
        {
            RebaseOriginIfNeeded();
            var input = PlayerInput.Instance;
            if (!_started || input == null) return;

            float dt = Time.deltaTime;
            _warpCooldown = Mathf.Max(0f, _warpCooldown - dt);
            _collisionCooldown = Mathf.Max(0f, _collisionCooldown - dt);

            if (input.LockPressed) _manualLookTimer = 0f;

            if (State == FlightState.Warping)
            {
                UpdateWarp(input, dt);
                return;
            }

            if (State == FlightState.AutoPilot)
            {
                UpdateAutoPilot(input, dt);
                return;
            }

            UpdateAutoOrbitToggle(input, dt);

            if (State == FlightState.AutoOrbit)
            {
                UpdateAutoOrbit(input, dt);
                return;
            }

            // 点击屏幕按钮时只做操作，不让飞船响应飞行输入
            if (input.FlightSuppressed)
            {
                Throttle = 0f;
                _velocity = Vector3.MoveTowards(_velocity, Vector3.zero, 40f * dt);
            }
            else
            {
                HandleRotation(input, dt);
                HandleMovement(input, dt);

                Vector3 prev = PlayerRig.Head != null ? PlayerRig.Head.position : transform.position;
                Vector3 next = prev + _velocity * dt;
                if (ResolveCollisions(prev, next, out Vector3 corrected))
                    next = corrected;
                MoveObserver(next - prev);
            }

            if (_velocity.sqrMagnitude < 4f || IsFarFromAllBodies(transform.position))
                _lastSafePos = transform.position;

            HandleSunDanger();
            RefreshState();
        }

        void HandleRotation(PlayerInput input, float dt)
        {
            Vector2 look = input.Look;
            Vector3 mouse = input.DesktopLookDelta;

            float yaw = look.x * 70f * dt + mouse.x;
            float pitch = -look.y * 50f * dt - mouse.y;
            if (Mathf.Abs(look.x) > 0.12f || Mathf.Abs(look.y) > 0.12f || mouse.sqrMagnitude > 0.01f)
                _manualLookTimer = 1.2f;
            _manualLookTimer -= dt;

            UpdateCameraClipForTarget();

            if (LockedBody != null && _manualLookTimer <= 0f && !(PlayerInput.Instance != null && PlayerInput.Instance.FlightSuppressed))
            {
                Vector3 basePos = PlayerRig.Head != null ? PlayerRig.Head.position : transform.position;
                Vector3 dir = LockedBody.transform.position - basePos;
                float angle = Vector3.Angle(transform.forward, dir);
                if (angle > 1.5f)
                {
                    Quaternion fromTo = Quaternion.FromToRotation(transform.forward, dir.normalized);
                    Quaternion delta = Quaternion.Slerp(Quaternion.identity, fromTo, 1f - Mathf.Exp(-2.6f * dt));
                    RotateAroundHead(delta);
                }
            }

            if (Mathf.Abs(yaw) > 0.00001f || Mathf.Abs(pitch) > 0.00001f)
            {
                Quaternion delta = Quaternion.AngleAxis(yaw, Vector3.up) *
                                   Quaternion.AngleAxis(pitch, transform.right);
                RotateAroundHead(delta);
            }
        }

        void RotateAroundHead(Quaternion delta)
        {
            Vector3 pivot = PlayerRig.Head != null ? PlayerRig.Head.position : transform.position;
            Quaternion rotation = delta * transform.rotation;
            Vector3 headLocal = PlayerRig.Head != null
                ? transform.InverseTransformPoint(pivot)
                : new Vector3(0f, 1.65f, 0f);
            // 先保存头显在船体中的位置，旋转后补偿根节点，使相机仍停留在原观察点。
            transform.rotation = rotation;
            transform.position = pivot - rotation * headLocal;
        }

        void MoveObserver(Vector3 worldDelta)
        {
            // 头显是飞船层级的子节点，平移根节点即可让观察者移动相同的世界位移。
            transform.position += worldDelta;
        }

        void HandleMovement(PlayerInput input, float dt)
        {
            Vector2 move = input.Move;
            if (move.sqrMagnitude > 0.02f) _manualLookTimer = 0.8f;
            Throttle = Mathf.Clamp01(move.magnitude);

            bool fine = input.FineTuneHeld;
            bool sprint = input.SprintHeld && !fine;
            float maxSpeed = fine ? 4f : sprint ? 800f : 50f;

            Vector3 dir;
            if (fine || !sprint)
            {
                if (VerticalMode)
                    dir = transform.up * move.y + transform.right * move.x;
                else
                    dir = transform.forward * move.y + transform.right * move.x;
            }
            else
            {
                dir = transform.forward;
            }

            Vector3 observer = PlayerRig.Head != null ? PlayerRig.Head.position : transform.position;
            if (sprint && LockedBody != null)
                dir = (LockedBody.transform.position - observer).normalized;

            float targetSpeed;
            if (fine)
                targetSpeed = Throttle * 4f;
            else if (sprint)
                targetSpeed = Mathf.Max(50f * Mathf.Pow(Throttle, 2.2f), 800f * Mathf.Clamp01(input.SprintValue));
            else
                targetSpeed = maxSpeed * Mathf.Pow(Throttle, 2.2f);

            AssistActive = false;
            float dist = NearestSurfaceDistance(observer, out CelestialBody nearest);
            if (dist < 6000f)
            {
                float cap = SpeedCapForSurfaceDistance(dist);
                if (targetSpeed > cap)
                {
                    targetSpeed = cap;
                    AssistActive = true;
                }
            }

            if (input.BrakeHeld) targetSpeed = 0f;

            Vector3 targetVel = dir.sqrMagnitude > 0.0001f ? dir.normalized * targetSpeed : Vector3.zero;
            float accel;
            if (input.BrakeHeld) accel = 400f;
            else if (targetSpeed < _velocity.magnitude) accel = 70f;
            else accel = sprint ? 120f : 30f;

            _velocity = Vector3.MoveTowards(_velocity, targetVel, accel * dt);
        }

        float SpeedCapForSurfaceDistance(float d)
        {
            foreach (var band in SpeedBands)
                if (d >= band.x) return band.y;
            return 3f;
        }

        void UpdateAutoOrbitToggle(PlayerInput input, float dt)
        {
            if (input.PrimaryRightHeld && LockedBody != null)
            {
                _aHoldTimer += dt;
                if (_aHoldTimer > 0.9f && _aHoldTimer < 999f)
                {
                    float radii = LockedBody.DistanceInRadii(PlayerRig.Head != null ? PlayerRig.Head.position : transform.position);
                    if (radii <= 3.2f && radii >= 1.2f)
                    {
                        StartAutoOrbit();
                        _aHoldTimer = 999f;
                    }
                    else if (radii > 3.2f)
                    {
                        GameEvents.ShowToast("进入 2R 以内才能开启自动环绕", 2f);
                        _aHoldTimer = 999f;
                    }
                }
            }
            else
            {
                _aHoldTimer = 0f;
            }
        }

        void StartAutoOrbit()
        {
            var target = LockedBody;
            if (target == null) return;
            Vector3 offset = (PlayerRig.Head != null ? PlayerRig.Head.position : transform.position) - target.transform.position;
            _autoTarget = target;
            _orbitRadius = offset.magnitude;
            _orbitAngle = Mathf.Atan2(offset.z, offset.x);
            _orbitHeight = offset.y;
            _orbitSpeed = 5.5f;
            _velocity = Vector3.zero;
            SetState(FlightState.AutoOrbit);
            GameEvents.ShowToast("自动环绕已开启：长按 A 或推动摇杆退出", 2.6f);
            Haptic(0.35f, 0.08f);
        }

        /// <summary>操作台选择目标：自动飞往天体，抵达后绕其飞行。</summary>
        public void NavigateTo(CelestialBody body)
        {
            if (body == null) return;

            if (State == FlightState.Warping)
            {
                _warpTarget = null;
                _warpTimer = 0f;
            }

            TargetingSystem.Instance?.SetLocked(body);
            TimeService.Instance?.LimitSpeed(2, "自动导航中");

            if (HudController.Instance != null)
                HudController.Instance.PlayWarpFade(() => ArriveAtBody(body));
            else
                ArriveAtBody(body);

            Haptic(0.3f, 0.08f);
        }

        /// <summary>瞬移到目标旁边并立即开始环绕（在淡入黑屏的中点执行）。</summary>
        void ArriveAtBody(CelestialBody body)
        {
            if (body == null) return;

            Vector3 flat = (PlayerRig.Head != null ? PlayerRig.Head.position : transform.position) - body.transform.position;
            flat.y = 0f;
            if (flat.sqrMagnitude < 0.01f) flat = Vector3.back;
            flat.Normalize();

            float radius = OrbitRadiusFor(body);
            float height = body.VisualRadius * 0.25f;
            Vector3 observer = body.transform.position + flat * radius + Vector3.up * height;
            Quaternion rotation = Quaternion.LookRotation(body.transform.position - observer, Vector3.up);
            PlaceObserver(observer, rotation);

            BeginAutoOrbit(body, radius);
            SolarSystemController.Instance?.RefreshAllLods();
            GameEvents.ShowToast("已切换至 " + body.Def.NameCn + "，自动环绕中", 2.4f);
            Haptic(0.4f, 0.1f);
        }

        /// <summary>飞往太阳系上方的全览视角，俯瞰整个太阳系。</summary>
        public void FlyToOverview()
        {
            var solar = SolarSystemController.Instance;
            Vector3 center = solar != null && solar.Sun != null
                ? solar.Sun.transform.position
                : Vector3.zero;

            if (State == FlightState.Warping)
            {
                _warpTarget = null;
                _warpTimer = 0f;
            }

            _autoTarget = null;
            _autoToOverview = true;
            _overviewLook = center;
            _overviewDest = center + new Vector3(0f, 125000f, -62000f);
            _autoStartDistance = Mathf.Max(Vector3.Distance(transform.position, _overviewDest), 1f);
            _velocity = Vector3.zero;
            AutoPilotProgress01 = 0f;

            TargetingSystem.Instance?.SetLocked(null);
            TimeService.Instance?.LimitSpeed(2, "全览视角");
            SetState(FlightState.AutoPilot);
            GameEvents.ShowToast("自动导航：太阳系全览视角", 2.6f);
            Haptic(0.3f, 0.08f);
        }

        void UpdateAutoPilot(PlayerInput input, float dt)
        {
            if (_autoToOverview)
            {
                UpdateOverviewFlight(input, dt);
                return;
            }

            var target = _autoTarget;
            if (target == null)
            {
                SetState(LockedBody != null ? FlightState.Locked : FlightState.FreeFlight);
                return;
            }

            if (input.BrakeHeld || input.SecondaryRightPressed || input.Move.sqrMagnitude > 0.2f)
            {
                _autoTarget = null;
                AutoPilotProgress01 = 0f;
                _velocity = Vector3.zero;
                SetState(LockedBody != null ? FlightState.Locked : FlightState.FreeFlight);
                GameEvents.ShowToast("自动导航已取消", 1.6f);
                return;
            }

            Vector3 center = target.transform.position;
            Vector3 observer = PlayerRig.Head != null ? PlayerRig.Head.position : transform.position;
            Vector3 to = center - observer;
            float dist = to.magnitude;
            float orbitR = _orbitRadius;

            if (dist <= orbitR + 2f)
            {
                BeginAutoOrbit(target, orbitR);
                GameEvents.ShowToast("已抵达 " + target.Def.NameCn + "，开始环绕", 2.8f);
                Haptic(0.5f, 0.12f);
                return;
            }

            Vector3 dir = to / dist;
            float remaining = dist - orbitR;
            _autoStartDistance = Mathf.Max(_autoStartDistance, remaining);

            float speed = Mathf.Min(remaining * 1.4f + 25f, Mathf.Sqrt(2f * 2600f * remaining));
            speed = Mathf.Clamp(speed, 20f, 42000f);
            float stepLen = Mathf.Min(speed * dt, remaining);
            MoveObserver(dir * stepLen);
            _velocity = dir * (stepLen / Mathf.Max(dt, 0.0001f));

            Quaternion fromTo = Quaternion.FromToRotation(transform.forward, dir);
            RotateAroundHead(Quaternion.Slerp(Quaternion.identity, fromTo, 1f - Mathf.Exp(-5f * dt)));

            AutoPilotProgress01 = Mathf.Clamp01(1f - remaining / Mathf.Max(_autoStartDistance, 1f));
            Throttle = 1f;
            AssistActive = false;
        }

        void UpdateOverviewFlight(PlayerInput input, float dt)
        {
            if (input.BrakeHeld || input.SecondaryRightPressed || input.Move.sqrMagnitude > 0.04f)
            {
                _autoToOverview = false;
                AutoPilotProgress01 = 0f;
                _velocity = Vector3.zero;
                SetState(LockedBody != null ? FlightState.Locked : FlightState.FreeFlight);
                GameEvents.ShowToast("已取消全览导航", 1.6f);
                return;
            }

            Vector3 observer = PlayerRig.Head != null ? PlayerRig.Head.position : transform.position;
            Vector3 to = _overviewDest - observer;
            float dist = to.magnitude;
            if (dist <= 5f)
            {
                Vector3 look = _overviewLook - _overviewDest;
                Quaternion rotation = look.sqrMagnitude > 0.001f
                    ? Quaternion.LookRotation(look.normalized, Vector3.up)
                    : transform.rotation;
                PlaceObserver(_overviewDest, rotation);
                _velocity = Vector3.zero;
                AutoPilotProgress01 = 1f;
                _autoToOverview = false;
                TargetingSystem.Instance?.SetLocked(null);
                SetState(FlightState.FreeFlight);
                GameEvents.ShowToast("已到达太阳系全览视角", 3f);
                Haptic(0.5f, 0.12f);
                return;
            }

            Vector3 dir = to / dist;
            float speed = Mathf.Min(dist * 1.4f + 25f, Mathf.Sqrt(2f * 4500f * dist));
            speed = Mathf.Clamp(speed, 20f, 60000f);
            float stepLen = Mathf.Min(speed * dt, dist);
            MoveObserver(dir * stepLen);
            _velocity = dir * (stepLen / Mathf.Max(dt, 0.0001f));

            Quaternion face = Quaternion.FromToRotation(transform.forward, dir);
            RotateAroundHead(Quaternion.Slerp(Quaternion.identity, face, 1f - Mathf.Exp(-5f * dt)));

            AutoPilotProgress01 = Mathf.Clamp01(1f - dist / Mathf.Max(_autoStartDistance, 1f));
            Throttle = 1f;
            AssistActive = false;
        }

        void BeginAutoOrbit(CelestialBody target, float radius)
        {
            if (target == null) return;
            Vector3 offset = (PlayerRig.Head != null ? PlayerRig.Head.position : transform.position) - target.transform.position;
            Vector3 flat = new Vector3(offset.x, 0f, offset.z);
            if (flat.sqrMagnitude < 0.0001f) flat = Vector3.back;

            _autoTarget = target;
            _autoToOverview = false;
            _orbitRadius = Mathf.Max(radius, target.VisualRadius * 1.5f);
            _orbitHeight = offset.y;
            _orbitAngle = Mathf.Atan2(flat.z, flat.x);
            _orbitSpeed = 5f;
            _velocity = Vector3.zero;
            AutoPilotProgress01 = 1f;

            Vector3 pos = target.transform.position + flat.normalized * _orbitRadius + Vector3.up * _orbitHeight;
            Vector3 look = target.transform.position - pos;
            Quaternion rotation = look.sqrMagnitude > 0.001f
                ? Quaternion.LookRotation(look.normalized, Vector3.up)
                : transform.rotation;
            PlaceObserver(pos, rotation);

            SetState(FlightState.AutoOrbit);
        }

        /// <summary>停止自动导航 / 自动环绕，交还驾驶权。</summary>
        public void StopAutoOrbit()
        {
            if (State != FlightState.AutoOrbit && State != FlightState.AutoPilot) return;
            _autoTarget = null;
            _autoToOverview = false;
            AutoPilotProgress01 = 0f;
            _velocity = Vector3.zero;
            SetState(LockedBody != null ? FlightState.Locked : FlightState.FreeFlight);
            GameEvents.ShowToast("已停止自动导航", 1.6f);
        }

        static float OrbitRadiusFor(CelestialBody body)
        {
            // 最小距离只用于避免近裁剪/座舱穿插，不能用固定米数；
            // 真实比例下固定 30 m 会把地球缩成点，也会让小卫星的环绕半径达到数千 R。
            float scale = body.Def.Type == BodyType.Moon ? 18f : 16f;
            float min = body.VisualRadius < 1f ? 0.35f : 2.2f;
            return Mathf.Clamp(ObserverDistanceFor(body, scale), min, 3000f);
        }

        void UpdateAutoOrbit(PlayerInput input, float dt)
        {
            var target = _autoTarget != null ? _autoTarget : LockedBody;
            if (target == null)
            {
                SetState(FlightState.FreeFlight);
                return;
            }

            if (input.PrimaryRightPressed || input.Move.sqrMagnitude > 0.04f ||
                input.Look.sqrMagnitude > 0.04f || input.BrakeHeld)
            {
                _autoTarget = null;
                SetState(LockedBody != null ? FlightState.Locked : FlightState.FreeFlight);
                GameEvents.ShowToast("已退出自动环绕", 1.4f);
                return;
            }

            Vector3 center = target.transform.position;
            _orbitAngle += _orbitSpeed * Mathf.Deg2Rad * dt;
            Vector3 pos = center + new Vector3(Mathf.Cos(_orbitAngle), 0f, Mathf.Sin(_orbitAngle)) * _orbitRadius;
            pos.y = center.y + _orbitHeight;
            _velocity = Vector3.zero;

            Vector3 dir = center - pos;
            if (dir.sqrMagnitude > 0.001f)
                PlaceObserver(pos, Quaternion.LookRotation(dir.normalized, Vector3.up));
        }

        public void StartWarp(CelestialBody target)
        {
            if (target == null) return;
            if (_warpCooldown > 0f) { GameEvents.ShowToast("跃迁冷却中", 1.5f); return; }
            if (State == FlightState.Warping) return;
            float dist = Vector3.Distance(transform.position, target.transform.position);
            if (dist < 1200f)
            {
                GameEvents.ShowToast("距离过近，无需跃迁", 2f);
                return;
            }
            _warpTarget = target;
            _warpTimer = 0f;
            _velocity = Vector3.zero;
            _autoTarget = null;
            _autoToOverview = false;
            AutoPilotProgress01 = 0f;
            SetState(FlightState.Warping);
            GameEvents.ShowToast("跃迁充能中…", 2f);
            Haptic(0.25f, 0.4f);
        }

        void UpdateWarp(PlayerInput input, float dt)
        {
            _warpTimer += dt;
            Throttle = 1f;
            AssistActive = false;

            if (input.SecondaryRightPressed || input.BrakeHeld)
            {
                _warpTarget = null;
                _warpTimer = 0f;
                SetState(LockedBody != null ? FlightState.Locked : FlightState.FreeFlight);
                GameEvents.ShowToast("跃迁已取消", 1.5f);
                return;
            }

            var target = _warpTarget;
            if (target == null)
            {
                SetState(FlightState.FreeFlight);
                return;
            }

            Vector3 observer = PlayerRig.Head != null ? PlayerRig.Head.position : transform.position;
            Vector3 dir = target.transform.position - observer;
            if (dir.sqrMagnitude > 0.001f)
            {
                Quaternion fromTo = Quaternion.FromToRotation(transform.forward, dir.normalized);
                RotateAroundHead(Quaternion.Slerp(Quaternion.identity, fromTo, 1f - Mathf.Exp(-6f * dt)));
            }

            if (_warpTimer >= WarpChargeTime)
            {
                Vector3 targetPos = target.transform.position;
                Vector3 fromDir = transform.position - targetPos;
                if (fromDir.sqrMagnitude < 0.001f) fromDir = Vector3.up;
                fromDir.Normalize();
                Vector3 arrive = targetPos + fromDir * ObserverDistanceFor(target, WarpOffsetR);
                Vector3 look = targetPos - arrive;
                Quaternion arrivalRotation = look.sqrMagnitude > 0.001f
                    ? Quaternion.LookRotation(look.normalized, Vector3.up)
                    : transform.rotation;
                PlaceObserver(arrive, arrivalRotation);
                _velocity = Vector3.zero;
                _lastSafePos = transform.position;
                _warpCooldown = WarpCooldown;
                _warpTimer = 0f;
                _warpTarget = null;
                SetState(LockedBody != null ? FlightState.Locked : FlightState.FreeFlight);
                GameEvents.RaiseWarpArrived(target);
                GameEvents.ShowToast("已到达 " + target.Def.NameCn + " 轨道（20R）", 3f);
                Haptic(0.6f, 0.2f);
            }
        }

        void RefreshState()
        {
            if (State == FlightState.Warping || State == FlightState.AutoOrbit) return;
            SetState(LockedBody != null ? FlightState.Locked : FlightState.FreeFlight);
        }

        void SetState(FlightState next)
        {
            if (State == next) return;
            State = next;
            StateChanged?.Invoke(next);
        }

        float NearestSurfaceDistance(Vector3 pos, out CelestialBody nearest)
        {
            nearest = null;
            float best = float.MaxValue;
            var solar = SolarSystemController.Instance;
            if (solar == null) return best;
            foreach (var b in solar.Bodies)
            {
                float d = Vector3.Distance(pos, b.transform.position) - b.VisualRadius;
                if (d < best) { best = d; nearest = b; }
            }
            return best;
        }

        bool ResolveCollisions(Vector3 prev, Vector3 next, out Vector3 corrected)
        {
            corrected = next;
            var solar = SolarSystemController.Instance;
            if (solar == null) return false;
            bool hit = false;

            foreach (var body in solar.Bodies)
            {
                float radius = body.VisualRadius * 1.04f;
                if (radius < 0.1f) continue;
                Vector3 center = body.transform.position;

                Vector3 seg = next - prev;
                float len = seg.magnitude;
                Vector3 dir = len > 0.0001f ? seg / len : Vector3.zero;
                Vector3 oc = prev - center;
                float b = Vector3.Dot(oc, dir);
                float c = oc.sqrMagnitude - radius * radius;
                float disc = b * b - c;

                if (disc >= 0f)
                {
                    float t = -b - Mathf.Sqrt(disc);
                    if (t >= 0f && t <= len)
                    {
                        Vector3 point = prev + dir * Mathf.Max(0f, t - 0.02f);
                        Vector3 outward = point - center;
                        corrected = center + outward.normalized * radius;
                        hit = true;
                    }
                }

                if ((corrected - center).sqrMagnitude < radius * radius)
                {
                    Vector3 outward = corrected - center;
                    if (outward.sqrMagnitude < 0.0001f) outward = Vector3.up;
                    corrected = center + outward.normalized * radius;
                    hit = true;
                }
            }

            if (hit && _collisionCooldown <= 0f)
            {
                _collisionCooldown = 0.8f;
                _velocity *= 0.05f;
                Haptic(0.7f, 0.12f);
                GameEvents.ShowToast("接近辅助：已自动停在安全距离", 2f);
            }

            return hit;
        }

        void HandleSunDanger()
        {
            var solar = SolarSystemController.Instance;
            if (solar == null || solar.Sun == null) return;
            float d = Vector3.Distance(transform.position, solar.Sun.transform.position);
            float r = solar.Sun.VisualRadius;
            _sunWarnTimer -= Time.deltaTime;

            if (d < r * 3f)
            {
                _velocity = Vector3.MoveTowards(_velocity, Vector3.zero, 120f * Time.deltaTime);
            }
            if (d < r * 1.6f)
            {
                Vector3 outward = (transform.position - solar.Sun.transform.position).normalized;
                transform.position = solar.Sun.transform.position + outward * (r * 1.6f);
                _velocity = Vector3.zero;
                if (_sunWarnTimer <= 0f)
                {
                    GameEvents.ShowToast("太阳热辐射过强，飞船已自动弹回", 2.5f);
                    _sunWarnTimer = 6f;
                    Haptic(0.8f, 0.2f);
                }
            }
            else if (d < r * 5f && _sunWarnTimer <= 0f)
            {
                GameEvents.ShowToast("警告：接近太阳禁区", 2.2f);
                _sunWarnTimer = 8f;
            }
        }

        bool IsFarFromAllBodies(Vector3 pos)
        {
            var solar = SolarSystemController.Instance;
            if (solar == null) return true;
            foreach (var b in solar.Bodies)
                if (Vector3.Distance(pos, b.transform.position) < b.VisualRadius * 30f) return false;
            return true;
        }

        public void ResetView()
        {
            Vector3 euler = transform.rotation.eulerAngles;
            transform.rotation = Quaternion.Euler(0f, euler.y, 0f);
            GameEvents.ShowToast("视角已重置", 1.5f);
        }

        public void ToggleVerticalMode()
        {
            VerticalMode = !VerticalMode;
            GameEvents.ShowToast(VerticalMode ? "垂直平移模式" : "水平平移模式", 1.4f);
        }

        public void Haptic(float amplitude, float duration)
        {
            var dev = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            if (dev.isValid) dev.SendHapticImpulse(0u, amplitude, duration);
        }

        public float NearestBodyDistance(out CelestialBody body)
        {
            float d = NearestSurfaceDistance(transform.position, out body);
            return d;
        }

        public void StopMovement()
        {
            _velocity = Vector3.zero;
        }
    }
}
