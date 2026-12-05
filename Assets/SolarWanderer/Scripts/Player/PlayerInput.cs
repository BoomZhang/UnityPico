using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit;
using Unity.XR.CoreUtils;
using UnityEngine.InputSystem;

namespace SolarWanderer
{
    /// <summary>缓存 XR 原点、头显与手柄，提供统一的玩家参考。</summary>
    public static class PlayerRig
    {
        public static XROrigin Origin;
        public static Transform Root;
        public static Transform Head;
        public static Transform LeftHand;
        public static Transform RightHand;
        public static Camera Camera;
        public static bool DesktopMode;

        public static void Resolve()
        {
            Origin = Object.FindFirstObjectByType<XROrigin>();
            if (Origin != null)
            {
                Root = Origin.transform;
                Camera = Origin.Camera;
                Head = Camera != null ? Camera.transform : null;
            }
            if (Camera == null) Camera = Camera.main;
            if (Head == null && Camera != null) Head = Camera.transform;

            LeftHand = FindDeep("Left Controller");
            RightHand = FindDeep("Right Controller");

            DesktopMode = !XRSettings.isDeviceActive;
            if (DesktopMode && Camera != null)
            {
                var offset = Camera.transform.parent;
                if (offset != null)
                {
                    var lp = offset.localPosition;
                    if (lp.y < 0.5f) offset.localPosition = new Vector3(0f, 1.65f, -0.15f);
                }
            }
        }

        static Transform FindDeep(string name)
        {
            var all = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None);
            foreach (var t in all)
                if (t.name == name) return t;
            foreach (var t in all)
                if (t.name.Contains(name)) return t;
            return null;
        }
    }

    /// <summary>统一输入路由：PICO 6DoF 手柄 + 键盘（桌面调试）双通道。</summary>
    public class PlayerInput : MonoBehaviour
    {
        public static PlayerInput Instance { get; private set; }

        public Vector2 Move { get; private set; }
        public Vector2 Look { get; private set; }
        public float SprintValue { get; private set; }
        public bool SprintHeld => SprintValue > 0.5f;
        public bool BrakeHeld { get; private set; }
        public bool FineTuneHeld { get; private set; }
        public bool PrimaryRightHeld { get; private set; }
        public bool SecondaryRightHeld { get; private set; }
        /// <summary>右扳机只用于点击座舱屏幕按钮，不再触发冲刺，避免模拟器点击时飞船前冲。</summary>
        public bool TriggerPressed { get; private set; }
        /// <summary>由 UI 射线器设置：指针按下或点击命中按钮时屏蔽飞行输入。</summary>
        public bool FlightSuppressed { get; set; }

        public bool LockPressed { get; private set; }
        public bool PrimaryRightPressed { get; private set; }
        public bool SecondaryRightPressed { get; private set; }
        public bool LeftStickClickPressed { get; private set; }
        public bool MenuRightPressed { get; private set; }
        public bool MenuLeftPressed { get; private set; }
        public bool WarpPressed { get; private set; }
        public bool PrimaryLeftPressed { get; private set; }
        public bool SecondaryLeftPressed { get; private set; }
        public bool ResetViewPressed { get; private set; }
        public Vector2 DesktopLookDelta { get; private set; }

        InputActionBinding _move, _look, _sprint, _brake, _fine, _lock, _trigger;
        InputActionBinding _a, _b, _menuR, _menuL, _warp, _x, _y, _stickClick;
        bool _disposed;

        class InputActionBinding
        {
            public UnityEngine.InputSystem.InputAction Action;
            public InputActionBinding(string name, string xrPath, string keyboardPath = null, bool analog = false)
            {
                Action = new UnityEngine.InputSystem.InputAction(name, analog ? UnityEngine.InputSystem.InputActionType.Value : UnityEngine.InputSystem.InputActionType.Button);
                if (!string.IsNullOrEmpty(xrPath)) Action.AddBinding(xrPath);
                if (!string.IsNullOrEmpty(keyboardPath)) Action.AddBinding(keyboardPath);
                Action.Enable();
            }
        }

        void Awake()
        {
            Instance = this;
            PlayerRig.Resolve();

            _move = new InputActionBinding("Move", "<XRController>{LeftHand}/primary2DAxis", null, true);
            _move.Action.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            _look = new InputActionBinding("Look", "<XRController>{RightHand}/primary2DAxis", null, true);
            _look.Action.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
            _sprint = new InputActionBinding("Sprint", null, "<Keyboard>/leftShift", true);
            _trigger = new InputActionBinding("UiTrigger", "<XRController>{RightHand}/trigger", null, true);
            _brake = new InputActionBinding("Brake", "<XRController>{LeftHand}/trigger", "<Keyboard>/space");
            _fine = new InputActionBinding("FineTune", "<XRController>{LeftHand}/gripButton", "<Keyboard>/leftCtrl");
            _lock = new InputActionBinding("Lock", "<XRController>{RightHand}/gripButton", "<Keyboard>/f");
            _a = new InputActionBinding("A", "<XRController>{RightHand}/primaryButton", "<Keyboard>/e");
            _b = new InputActionBinding("B", "<XRController>{RightHand}/secondaryButton", "<Keyboard>/q");
            _menuR = new InputActionBinding("MenuRight", "<XRController>{RightHand}/menuButton", "<Keyboard>/tab");
            _menuL = new InputActionBinding("MenuLeft", "<XRController>{LeftHand}/menuButton", "<Keyboard>/escape");
            _warp = new InputActionBinding("Warp", "<XRController>{RightHand}/primary2DAxisClick", "<Keyboard>/r");
            _x = new InputActionBinding("X", "<XRController>{LeftHand}/primaryButton", "<Keyboard>/z");
            _y = new InputActionBinding("Y", "<XRController>{LeftHand}/secondaryButton", "<Keyboard>/x");
            _stickClick = new InputActionBinding("LeftStickClick", "<XRController>{LeftHand}/primary2DAxisClick", "<Keyboard>/v");
        }

        void OnDestroy()
        {
            _disposed = true;
            foreach (var b in new[] { _move, _look, _sprint, _brake, _fine, _lock, _trigger, _a, _b, _menuR, _menuL, _warp, _x, _y, _stickClick })
                b?.Action?.Dispose();
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            if (_disposed || _move == null || _move.Action == null) return;
            Move = _move.Action.ReadValue<Vector2>();
            Look = _look.Action.ReadValue<Vector2>();
            SprintValue = _sprint.Action.ReadValue<float>();
            TriggerPressed = _trigger.Action.WasPressedThisFrame();
            BrakeHeld = _brake.Action.IsPressed();
            FineTuneHeld = _fine.Action.IsPressed();
            PrimaryRightHeld = _a.Action.IsPressed();
            SecondaryRightHeld = _b.Action.IsPressed();

            LockPressed = _lock.Action.WasPressedThisFrame();
            PrimaryRightPressed = _a.Action.WasPressedThisFrame();
            SecondaryRightPressed = _b.Action.WasPressedThisFrame();
            LeftStickClickPressed = _stickClick.Action.WasPressedThisFrame();
            MenuRightPressed = _menuR.Action.WasPressedThisFrame();
            MenuLeftPressed = _menuL.Action.WasPressedThisFrame();
            WarpPressed = _warp.Action.WasPressedThisFrame();
            PrimaryLeftPressed = _x.Action.WasPressedThisFrame();
            SecondaryLeftPressed = _y.Action.WasPressedThisFrame();

            DesktopLookDelta = Vector2.zero;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (PlayerRig.DesktopMode && mouse != null && mouse.rightButton.isPressed)
                DesktopLookDelta = mouse.delta.ReadValue() * 0.08f;
        }

        public bool AnyFlightInput =>
            Move.sqrMagnitude > 0.02f || SprintHeld || BrakeHeld || FineTuneHeld ||
            new Vector2(Look.x, Look.y).sqrMagnitude > 0.02f || DesktopLookDelta.sqrMagnitude > 0.5f;
    }
}
