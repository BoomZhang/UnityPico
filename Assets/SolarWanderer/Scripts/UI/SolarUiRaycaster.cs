using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

namespace SolarWanderer
{
    public static class UiState
    {
        public static bool InfoOpen;
        public static bool WristOpen;
        public static bool MenuOpen;

        public static bool AnyOpen => InfoOpen || WristOpen || MenuOpen;

        public static void Refresh()
        {
            if (PlayerInput.Instance != null)
                PlayerInput.Instance.FlightBlocked = AnyOpen;
        }

        public static void CloseAll()
        {
            InfoPanelController.Instance?.Close();
            WristPanel.Instance?.Close();
            MenuPanel.Instance?.Close();
        }
    }

    /// <summary>
    /// 世界空间 UI 射线：统一处理手柄激光与桌面鼠标点击，避免依赖额外的 UI 输入模块。
    /// </summary>
    public class SolarUiRaycaster : MonoBehaviour
    {
        public static SolarUiRaycaster Instance { get; private set; }

        SolarUiButton _hovered;
        bool _prevTrigger;

        void Awake()
        {
            Instance = this;
        }

        void Update()
        {
            var input = PlayerInput.Instance;
            if (input == null) return;

            bool haveRay = false;
            Vector3 origin = Vector3.zero;
            Vector3 dir = Vector3.forward;

            if (PlayerRig.DesktopMode)
            {
                var cam = PlayerRig.Camera;
                var mouse = Mouse.current;
                if (cam != null && mouse != null)
                {
                    Ray ray = cam.ScreenPointToRay(mouse.position.ReadValue());
                    origin = ray.origin;
                    dir = ray.direction;
                    haveRay = true;
                }
            }
            else if (PlayerRig.RightHand != null && PlayerRig.RightHand.gameObject.activeInHierarchy)
            {
                origin = PlayerRig.RightHand.position;
                dir = PlayerRig.RightHand.forward;
                haveRay = true;
            }
            else if (PlayerRig.Camera != null)
            {
                origin = PlayerRig.Camera.transform.position;
                dir = PlayerRig.Camera.transform.forward;
                haveRay = true;
            }

            SolarUiButton best = null;
            float bestDistance = float.MaxValue;

            if (haveRay)
            {
                for (int i = 0; i < SolarUiButton.All.Count; i++)
                {
                    var button = SolarUiButton.All[i];
                    if (button == null || !button.isActiveAndEnabled) continue;
                    var group = button.GetComponentInParent<CanvasGroup>();
                    if (group != null && (group.alpha < 0.3f || !group.blocksRaycasts)) continue;

                    var rt = (RectTransform)button.transform;
                    Vector3 normal = rt.forward;
                    float denom = Vector3.Dot(dir, normal);
                    if (Mathf.Abs(denom) < 0.0001f) continue;
                    float t = Vector3.Dot(rt.position - origin, normal) / denom;
                    if (t < 0.05f || t > 8f || t >= bestDistance) continue;
                    Vector3 hit = origin + dir * t;
                    Vector3 local = rt.InverseTransformPoint(hit);
                    Rect rect = rt.rect;
                    if (Mathf.Abs(local.x) <= rect.width * 0.5f && Mathf.Abs(local.y) <= rect.height * 0.5f)
                    {
                        best = button;
                        bestDistance = t;
                    }
                }
            }

            if (best != _hovered)
            {
                if (_hovered != null) _hovered.SetHovered(false);
                _hovered = best;
                if (_hovered != null) _hovered.SetHovered(true);
            }

            bool trigger = input.SprintValue > 0.6f;
            bool triggerDown = trigger && !_prevTrigger;
            _prevTrigger = trigger;

            bool mouseClick = PlayerRig.DesktopMode && Mouse.current != null &&
                              Mouse.current.leftButton.wasPressedThisFrame;

            if (_hovered != null && (triggerDown || mouseClick))
            {
                var btn = _hovered.GetComponent<Button>();
                if (btn != null && btn.interactable)
                {
                    AudioDirector.PlayClickStatic();
                    btn.onClick.Invoke();
                }
            }
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }
    }
}
