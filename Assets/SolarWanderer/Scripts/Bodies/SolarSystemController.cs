using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SolarWanderer
{
    /// <summary>
    /// 太阳系运行时构建与每帧更新：真实开普勒轨道、自转、潮汐锁定、视觉缩放。
    /// </summary>
    public class SolarSystemController : MonoBehaviour
    {
        public static SolarSystemController Instance { get; private set; }

        public Transform SystemRoot;
        public List<CelestialBody> Bodies { get; } = new List<CelestialBody>();
        public Dictionary<string, CelestialBody> Map { get; } = new Dictionary<string, CelestialBody>();
        public Light SunLight;

        public CelestialBody Sun => Map.TryGetValue("sun", out var b) ? b : null;

        Transform _corona;
        Material _ringMaterial;
        Vector3 _originOffset;

        void Awake()
        {
            Instance = this;
            SystemRoot = new GameObject("Solar System").transform;
            SystemRoot.SetParent(transform, false);
            BuildAll();
            ScaleService.Changed += OnScaleChanged;
            GameEvents.WarpArrived += OnWarpArrived;
            Update();
        }

        void OnDestroy()
        {
            ScaleService.Changed -= OnScaleChanged;
            GameEvents.WarpArrived -= OnWarpArrived;
            if (Instance == this) Instance = null;
        }

        void BuildAll()
        {
            foreach (var def in SolarSystemDatabase.All)
            {
                if (def.Type == BodyType.Moon) continue;
                CreateBody(def);
            }
            foreach (var def in SolarSystemDatabase.All)
            {
                if (def.Type != BodyType.Moon) continue;
                CreateBody(def);
            }

            foreach (var body in Bodies)
            {
                if (body.Def.ParentId != null && Map.TryGetValue(body.Def.ParentId, out var parent))
                    body.Parent = parent;
            }
        }

        void CreateBody(BodyDefinition def)
        {
            var go = new GameObject(def.NameEn);
            go.transform.SetParent(SystemRoot, false);

            var body = go.AddComponent<CelestialBody>();

            var tilt = new GameObject("Tilt").transform;
            tilt.SetParent(go.transform, false);

            var visualGo = new GameObject("Surface");
            visualGo.transform.SetParent(tilt, false);
            var mf = visualGo.AddComponent<MeshFilter>();
            var mr = visualGo.AddComponent<MeshRenderer>();
            mf.sharedMesh = MeshFactory.UnitSphereMid;

            Material surfaceMat = def.Type == BodyType.Star
                ? SolarMaterials.CreateSunMaterial()
                : SolarMaterials.CreatePlanetMaterial(def);
            mr.sharedMaterial = surfaceMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            body.TiltRoot = tilt;
            body.VisualRoot = visualGo.transform;
            body.BodyRenderer = mr;
            body.BodyMeshFilter = mf;
            body.VisualProfile = SolarMaterials.GetVisualProfile(def);
            body.Def = def;

            // 云层（地球）
            if (def.Id == "earth")
            {
                var cloudGo = new GameObject("Clouds");
                cloudGo.transform.SetParent(tilt, false);
                var cmf = cloudGo.AddComponent<MeshFilter>();
                var cmr = cloudGo.AddComponent<MeshRenderer>();
                cmf.sharedMesh = MeshFactory.UnitSphereMid;
                cmr.sharedMaterial = SolarMaterials.CreateCloudMaterial();
                cmr.shadowCastingMode = ShadowCastingMode.Off;
                cmr.receiveShadows = false;
                cloudGo.transform.localScale = Vector3.one * 1.012f;
                body.CloudLayer = cloudGo.transform;
            }

            // 大气层
            float atmoScale = 1f;
            float atmoIntensity = 0f;
            Color atmoColor = def.Tint;
            switch (def.Id)
            {
                case "earth": atmoScale = 1.028f; atmoIntensity = 0.5f; atmoColor = new Color(0.32f, 0.6f, 1f); break;
                case "venus": atmoScale = 1.045f; atmoIntensity = 0.32f; atmoColor = new Color(1f, 0.9f, 0.65f); break;
                case "mars": atmoScale = 1.018f; atmoIntensity = 0.1f; atmoColor = new Color(1f, 0.62f, 0.42f); break;
                case "jupiter": atmoScale = 1.02f; atmoIntensity = 0.16f; atmoColor = new Color(1f, 0.88f, 0.68f); break;
                case "saturn": atmoScale = 1.02f; atmoIntensity = 0.14f; atmoColor = new Color(1f, 0.93f, 0.76f); break;
                case "uranus": atmoScale = 1.025f; atmoIntensity = 0.26f; atmoColor = new Color(0.55f, 0.92f, 1f); break;
                case "neptune": atmoScale = 1.025f; atmoIntensity = 0.3f; atmoColor = new Color(0.4f, 0.6f, 1f); break;
                case "titan": atmoScale = 1.03f; atmoIntensity = 0.25f; atmoColor = new Color(0.95f, 0.7f, 0.4f); break;
                case "pluto": atmoScale = 1.015f; atmoIntensity = 0.12f; atmoColor = new Color(0.8f, 0.85f, 1f); break;
                case "sun": atmoScale = 1f; atmoIntensity = 0f; break;
                default: atmoScale = 1.015f; atmoIntensity = 0.08f; atmoColor = def.Tint; break;
            }
            if (atmoIntensity > 0.001f)
            {
                var atmoGo = new GameObject("Atmosphere");
                atmoGo.transform.SetParent(tilt, false);
                var amf = atmoGo.AddComponent<MeshFilter>();
                var amr = atmoGo.AddComponent<MeshRenderer>();
                amf.sharedMesh = MeshFactory.UnitSphereLow;
                amr.sharedMaterial = SolarMaterials.CreateAtmosphereMaterial(atmoColor, atmoIntensity, 3.1f);
                amr.shadowCastingMode = ShadowCastingMode.Off;
                amr.receiveShadows = false;
                atmoGo.transform.localScale = Vector3.one * atmoScale;
                body.Atmosphere = atmoGo.transform;
            }

            // 土星环
            if (def.HasRings)
            {
                var ringGo = new GameObject("Rings");
                ringGo.transform.SetParent(tilt, false);
                var rmf = ringGo.AddComponent<MeshFilter>();
                var rmr = ringGo.AddComponent<MeshRenderer>();
                rmf.sharedMesh = MeshFactory.GetSaturnRing(0);
                _ringMaterial = SolarMaterials.CreateRingMaterial();
                rmr.sharedMaterial = _ringMaterial;
                rmr.shadowCastingMode = ShadowCastingMode.Off;
                rmr.receiveShadows = false;
                body.RingRoot = ringGo.transform;
            }

            // 太阳日冕
            if (def.Type == BodyType.Star)
            {
                var coronaGo = new GameObject("Corona");
                coronaGo.transform.SetParent(go.transform, false);
                var cmf = coronaGo.AddComponent<MeshFilter>();
                var cmr = coronaGo.AddComponent<MeshRenderer>();
                cmf.sharedMesh = MeshFactory.Quad;
                cmr.sharedMaterial = SolarMaterials.CreateCoronaMaterial();
                cmr.shadowCastingMode = ShadowCastingMode.Off;
                cmr.receiveShadows = false;
                _corona = coronaGo.transform;
            }

            // 高亮描边（悬停 + 锁定）
            body.HoverOutline = CreateOutlineSphere(tilt, "HoverOutline", 1.015f, def, 0.2f);
            body.LockOutline = CreateOutlineSphere(tilt, "LockOutline", 1.03f, def, 0.45f);
            body.HoverOutline.SetActive(false);
            body.LockOutline.SetActive(false);

            // 远景光晕（仅行星，卫星不生成，避免近距覆盖母星）
            if (def.Type == BodyType.Planet || def.Type == BodyType.Dwarf)
            {
                var glowGo = new GameObject(def.Id + "_glow");
                glowGo.transform.SetParent(SystemRoot, false);
                var gmf = glowGo.AddComponent<MeshFilter>();
                var gmr = glowGo.AddComponent<MeshRenderer>();
                gmf.sharedMesh = MeshFactory.Quad;
                gmr.sharedMaterial = SolarMaterials.CreateGlowMaterial();
                gmr.shadowCastingMode = ShadowCastingMode.Off;
                gmr.receiveShadows = false;
                var glow = glowGo.AddComponent<BodyGlow>();
                glow.Body = body;
            }

            body.Initialize(def);
            Bodies.Add(body);
            Map[def.Id] = body;
        }

        GameObject CreateOutlineSphere(Transform parent, string name, float scale, BodyDefinition def, float strength)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            mf.sharedMesh = MeshFactory.UnitSphereLow;
            Color color = def.Type == BodyType.Star ? new Color(1f, 0.78f, 0.32f) :
                def.Type == BodyType.Moon ? new Color(0.92f, 0.96f, 1f) : new Color(0.35f, 0.95f, 1f);
            mr.sharedMaterial = SolarMaterials.CreateOutlineMaterial(color, strength);
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.transform.localScale = Vector3.one * scale;
            return go;
        }

        void OnScaleChanged()
        {
            foreach (var body in Bodies)
                body.ApplyScale();
            RefreshAllLods();
        }

        void OnWarpArrived(CelestialBody target)
        {
            RefreshAllLods();
            if (target != null) target.RefreshLod(true);
        }

        /// <summary>导航传送与自动抵达也立即刷新，不依赖下一次定时评估。</summary>
        public void RefreshAllLods()
        {
            var cam = Camera.main != null ? Camera.main : PlayerRig.Camera;
            Vector3 pos = cam != null ? cam.transform.position : transform.position;
            foreach (var body in Bodies)
                body.EvaluateLod(pos, 0f, true);
        }

        /// <summary>浮动原点：整体平移星系，保持所有天体相对位置与轨道不变。</summary>
        public void ShiftOrigin(Vector3 delta)
        {
            if (delta.sqrMagnitude < 0.000001f) return;
            _originOffset += delta;
            // 子天体随 SystemRoot 自动平移；Update 中的绝对轨道坐标也会叠加同一偏移。
            SystemRoot.position += delta;
        }

        void Update()
        {
            var time = TimeService.Instance;
            if (time == null) return;
            double jd = time.JulianDate;

            // 行星优先
            foreach (var body in Bodies)
            {
                if (body.Def.Type == BodyType.Moon || body.Def.Type == BodyType.Star) continue;
                var au = KeplerOrbit.PlanetPositionAU(body.Def, jd);
                body.transform.position = ScaleService.AuPositionToScene(au) + _originOffset;
            }

            foreach (var body in Bodies)
            {
                if (body.Def.Type != BodyType.Moon) continue;
                if (body.Parent == null) continue;
                Vector3 offset = KeplerOrbit.MoonOffsetScene(body.Def, jd);
                body.transform.position = body.Parent.transform.position + offset;
            }

            foreach (var body in Bodies)
            {
                bool tidal = body.Def.Type == BodyType.Moon && body.Parent != null;
                body.UpdateRotation(jd, tidal, tidal ? body.Parent.transform.position : Vector3.zero);
            }

            // 太阳光照方向与全局着色器参数
            var cam = Camera.main != null ? Camera.main : PlayerRig.Camera;
            if (cam != null)
            {
                float lodDt = Time.unscaledDeltaTime;
                foreach (var body in Bodies)
                    body.EvaluateLod(cam.transform.position, lodDt);

                Vector3 sunPos = Sun != null ? Sun.transform.position : Vector3.zero;
                Shader.SetGlobalVector("_SolarSunPos", sunPos);
                Shader.SetGlobalVector("_SolarSunColor", new Color(1f, 0.97f, 0.92f));
                Shader.SetGlobalFloat("_SolarSunIntensity", 1.45f);

                if (SunLight != null)
                {
                    Vector3 dir = cam.transform.position - sunPos;
                    if (dir.sqrMagnitude > 0.01f)
                        SunLight.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
                }

                if (_corona != null && Sun != null)
                {
                    _corona.position = Sun.transform.position;
                    Vector3 toCam = cam.transform.position - _corona.position;
                    if (toCam.sqrMagnitude > 0.01f)
                        _corona.rotation = Quaternion.LookRotation(-toCam.normalized, cam.transform.up);
                    float size = Sun.VisualRadius * 7.2f;
                    _corona.localScale = Vector3.one * size;
                }

                if (_ringMaterial != null && Map.TryGetValue("saturn", out var saturn))
                {
                    _ringMaterial.SetFloat("_PlanetRadiusWS", saturn.VisualRadius);
                    _ringMaterial.SetVector("_PlanetCenterWS", saturn.transform.position);
                }

                // 近距离时关闭大气壳，避免整屏泛光；表面菲涅尔边缘仍然保留大气感
                Vector3 camPos0 = cam.transform.position;
                foreach (var body in Bodies)
                {
                    if (body.Atmosphere == null) continue;
                    bool showAtmo = Vector3.Distance(camPos0, body.transform.position) > body.VisualRadius * 6.5f;
                    if (body.Atmosphere.gameObject.activeSelf != showAtmo)
                        body.Atmosphere.gameObject.SetActive(showAtmo);
                }

            }
        }

        public CelestialBody FindNearest(Vector3 position, out float distance)
        {
            CelestialBody best = null;
            distance = float.MaxValue;
            foreach (var body in Bodies)
            {
                float d = Vector3.Distance(position, body.transform.position);
                if (d < distance) { distance = d; best = body; }
            }
            return best;
        }

        public CelestialBody Get(string id)
        {
            return Map.TryGetValue(id, out var b) ? b : null;
        }

    }
}
