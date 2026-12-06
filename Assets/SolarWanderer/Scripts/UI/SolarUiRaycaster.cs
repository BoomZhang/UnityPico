using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SolarWanderer
{
    /// <summary>
    /// 座舱屏幕交互。模拟器与头显都不提供指针位置，因此所有操作都以"准星对准目标"为前提：
    /// · 视线驻留：准星停在按钮或悬浮球上约 0.9 秒自动触发，每次注视只触发一次
    /// · 右扳机 / 回车：立即触发准星对着的目标；准星没对准按钮时退化为手柄激光目标
    /// 右扳机只用于点击屏幕，不会让飞船飞行。
    /// </summary>
    [DefaultExecutionOrder(10)]
    public class SolarUiRaycaster : MonoBehaviour
    {
        public static SolarUiRaycaster Instance { get; private set; }

        const float DwellSeconds = 0.9f;
        const float ClickCooldown = 0.5f;
        const float DwellCooldown = 2f;
        const float HitPadding = 8f;
        const float MinDistance = 0.05f;
        const float MaxDistance = 6f;

        SolarUiButton _gazeHover, _laserHover;
        bool _orbHovered;
        bool _orbArmed;
        float _orbAway;
        float _elapsed;
        float _dwell;
        float _cooldown;
        bool _dwellConsumed;

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            var input = PlayerInput.Instance;
            if (input == null) return;

            var cam = PlayerRig.Camera;
            var keyboard = Keyboard.current;

            // 模拟器下头显在 LateUpdate 才被锁回座位，Update 阶段的相机位姿与渲染位姿不同，
            // 直接用相机会让射线起点偏离约 2 米、永远命中不到按钮，这里按座位修正。
            Vector3 seatDelta = Vector3.zero;
            var ship = ShipController.Instance;
            if (cam != null && ship != null && ship.SeatLocked)
                seatDelta = ship.SeatWorldPosition - cam.transform.position;

            // 视线：主交互方式
            SolarUiButton gaze = null;
            float gazeDistance = float.MaxValue;
            if (cam != null)
                FindBest(cam.transform.position + seatDelta, cam.transform.forward, ref gaze, ref gazeDistance);

            // 手柄激光：视线没对准任何按钮时才参与，且只作为点击目标（不会自动触发）
            SolarUiButton laser = null;
            float laserDistance = float.MaxValue;
            if (gaze == null && PlayerRig.RightHand != null && PlayerRig.RightHand.gameObject.activeInHierarchy)
                FindBest(PlayerRig.RightHand.position + seatDelta, PlayerRig.RightHand.forward, ref laser, ref laserDistance);

            // 全景悬浮球：视线没对准按钮时才参与；
            // 需要准星连续离开球 0.5 秒且启动满 3 秒后才生效，
            // 避免启动时准星恰好停在球上（或座位锁定未完成）直接切到全景
            var orb = PanoramaOrb.Instance;
            bool orbHit = gaze == null && orb != null && cam != null &&
                          orb.Hit(cam.transform.position + seatDelta, cam.transform.forward);
            _elapsed += Time.deltaTime;
            _orbAway = orbHit ? 0f : _orbAway + Time.deltaTime;
            if (_orbAway > 0.5f && _elapsed > 3f) _orbArmed = true;
            bool orbActive = orbHit && _orbArmed;

            bool hoverChanged = gaze != _gazeHover || orbActive != _orbHovered;
            UpdateHover(ref _gazeHover, gaze);
            UpdateHover(ref _laserHover, laser);
            _orbHovered = orbActive;
            if (orb != null) orb.SetHovered(orbActive);
            if (hoverChanged)
            {
                _dwell = 0f;
                _dwellConsumed = false;
            }

            _cooldown = Mathf.Max(0f, _cooldown - Time.deltaTime);

            // 点击：准星目标优先，其次手柄激光，最后悬浮球
            SolarUiButton target = gaze != null ? gaze : laser;
            bool enterDown = keyboard != null && keyboard.enterKey.wasPressedThisFrame;
            bool pressed = input.TriggerPressed || enterDown;
            bool clicked = false;
            if (pressed && _cooldown <= 0f)
            {
                if (target != null)
                {
                    Activate(target, ClickCooldown);
                    clicked = true;
                }
                else if (orbActive)
                {
                    TogglePanorama();
                    clicked = true;
                }
            }

            // 注视屏幕/球体时屏蔽飞船飞行与锁定辅助转头，避免 UI 被自动视角移走。
            input.FlightSuppressed = gaze != null || laser != null || orbActive || pressed || clicked;

            if (gaze == null && !orbActive)
            {
                _dwell = 0f;
                return;
            }
            if (_dwellConsumed || _cooldown > 0f)
            {
                if (gaze != null) gaze.SetProgress(0f);
                if (orb != null) orb.SetProgress(0f);
                return;
            }

            _dwell += Time.deltaTime;
            float progress = Mathf.Clamp01(_dwell / DwellSeconds);
            if (gaze != null) gaze.SetProgress(progress);
            else orb.SetProgress(progress);

            if (_dwell < DwellSeconds) return;

            _dwellConsumed = true;
            if (gaze != null) Activate(gaze, DwellCooldown);
            else TogglePanorama();
        }
        void UpdateHover(ref SolarUiButton current, SolarUiButton next)
        {
            if (current == next) return;
            if (current != null)
            {
                current.SetHovered(false);
                current.SetProgress(0f);
            }
            current = next;
            if (current != null) current.SetHovered(true);
        }

        void TogglePanorama()
        {
            _cooldown = DwellCooldown;
            _dwellConsumed = true;
            if (PanoramaOrb.Instance != null) PanoramaOrb.Instance.SetProgress(0f);
            AudioDirector.PlayClickStatic();
            CockpitConsole.Instance?.TogglePanorama();
        }

        void Activate(SolarUiButton target, float cooldown)
        {
            if (target == null || !target.Enabled) return;
            var btn = target.GetComponent<Button>();
            if (btn == null) return;

            _cooldown = cooldown;
            _dwellConsumed = true;
            target.SetProgress(0f);
            AudioDirector.PlayClickStatic();
            btn.onClick.Invoke();
        }

        void FindBest(Vector3 origin, Vector3 dir, ref SolarUiButton best, ref float bestDistance)
        {
            for (int i = 0; i < SolarUiButton.All.Count; i++)
            {
                var button = SolarUiButton.All[i];
                if (button == null || !button.isActiveAndEnabled || !button.Enabled) continue;

                var rt = (RectTransform)button.transform;
                Vector3 normal = rt.forward;
                float denom = Vector3.Dot(dir, normal);
                // 屏幕正面朝向 -forward，射线必须从正面射入
                if (denom < 0.0001f) continue;
                float t = Vector3.Dot(rt.position - origin, normal) / denom;
                if (t < MinDistance || t > MaxDistance || t >= bestDistance) continue;

                Vector3 local = rt.InverseTransformPoint(origin + dir * t);
                Rect rect = rt.rect;
                if (Mathf.Abs(local.x) > rect.width * 0.5f + HitPadding ||
                    Mathf.Abs(local.y) > rect.height * 0.5f + HitPadding) continue;

                best = button;
                bestDistance = t;
            }
        }
    }
}
