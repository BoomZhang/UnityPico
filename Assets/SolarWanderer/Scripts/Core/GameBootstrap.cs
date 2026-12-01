using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit;

namespace SolarWanderer
{
    /// <summary>场景入口：装配太阳系、飞船、交互、UI、座舱与音频。</summary>
    public class GameBootstrap : MonoBehaviour
    {
        public static GameBootstrap Instance { get; private set; }

        void Awake()
        {
            Instance = this;
            Build();
        }

        void OnDestroy()
        {
            ScaleService.Changed -= OnScaleChanged;
            if (Instance == this) Instance = null;
        }

        public void Build()
        {
            Application.targetFrameRate = 90;
            QualitySettings.vSyncCount = 0;

            UIFactory.Initialize();
            PlayerRig.Resolve();

            SetupCamera();
            SetupLighting();

            if (TimeService.Instance == null)
                new GameObject("TimeService").AddComponent<TimeService>();

            var solar = new GameObject("Solar System Controller").AddComponent<SolarSystemController>();
            new GameObject("Asteroid Belt").AddComponent<AsteroidBelt>();

            SetupPlayerRig(solar);
            SetupUi();

            CockpitBuilder.Build(PlayerRig.Root);
            new GameObject("Console Navigator").AddComponent<ConsoleNavigator>();

            new GameObject("Audio Director").AddComponent<AudioDirector>();
            new GameObject("Tutorial").AddComponent<TutorialDirector>();
            new GameObject("UI Raycaster").AddComponent<SolarUiRaycaster>();
            new GameObject("Hotkeys").AddComponent<GameHotkeys>();

            ScaleService.Changed += OnScaleChanged;
            GameEvents.ShowToast("欢迎登舰：太阳系漫游者", 3.5f);
        }

        void OnScaleChanged()
        {
            GameEvents.ShowToast("已切换为 " + ScaleService.Label + "：为便于观察，天体大小已放大", 3f);
            if (ShipController.Instance != null) ShipController.Instance.StopMovement();
        }

        void SetupCamera()
        {
            var cam = PlayerRig.Camera;
            if (cam != null)
            {
                cam.nearClipPlane = 0.05f;
                cam.farClipPlane = 260000f;
                cam.clearFlags = CameraClearFlags.Skybox;
                cam.allowHDR = true;
                cam.allowMSAA = true;
            }
        }

        void SetupLighting()
        {
            RenderSettings.skybox = SolarMaterials.CreateStarfieldMaterial();
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.02f, 0.026f, 0.04f);
            RenderSettings.fog = false;

            Light sunLight = null;
            var lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
            foreach (var l in lights)
            {
                if (l.type == LightType.Directional)
                {
                    sunLight = l;
                    break;
                }
            }
            if (sunLight == null)
            {
                var go = new GameObject("Solar Sun Light");
                sunLight = go.AddComponent<Light>();
                sunLight.type = LightType.Directional;
            }
            sunLight.color = new Color(1f, 0.96f, 0.9f);
            sunLight.intensity = 1.25f;
            sunLight.shadows = LightShadows.None;
            RenderSettings.sun = sunLight;

            var solar = Object.FindFirstObjectByType<SolarSystemController>();
            if (solar != null) solar.SunLight = sunLight;
        }

        void SetupPlayerRig(SolarSystemController solar)
        {
            var origin = PlayerRig.Origin;
            if (origin != null)
            {
                var cc = origin.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;

                var locomotion = origin.transform.Find("Locomotion");
                if (locomotion != null) locomotion.gameObject.SetActive(false);

                // 关闭 XR 自带的手柄射线/戳点可视化，避免遮挡视野（交互由自定义射线系统处理）
                foreach (var t in origin.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "LineVisual" || t.name == "Poke Point" || t.name == "Poke Point Affordances")
                        t.gameObject.SetActive(false);
                }
            }

            var root = PlayerRig.Root;
            if (root == null) return;

            if (root.GetComponent<PlayerInput>() == null) root.gameObject.AddComponent<PlayerInput>();
            if (root.GetComponent<ShipController>() == null) root.gameObject.AddComponent<ShipController>();
            if (root.GetComponent<TargetingSystem>() == null) root.gameObject.AddComponent<TargetingSystem>();

            solar.SunLight = RenderSettings.sun;
        }

        void SetupUi()
        {
            new GameObject("HUD").AddComponent<HudController>();
            new GameObject("Info Panel").AddComponent<InfoPanelController>();
            new GameObject("Wrist Panel").AddComponent<WristPanel>();
            new GameObject("Menu Panel").AddComponent<MenuPanel>();
        }
    }
}
