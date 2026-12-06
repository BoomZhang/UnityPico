using UnityEngine;

namespace SolarWanderer
{
    /// <summary>单个天体：负责变换、自转、潮汐锁定、高亮与距离显示。</summary>
    public class CelestialBody : MonoBehaviour
    {
        public BodyDefinition Def;
        public Transform TiltRoot;
        public Transform VisualRoot;
        public Transform CloudLayer;
        public Transform Atmosphere;
        public Transform RingRoot;
        public Transform Corona;
        public GameObject HoverOutline;
        public GameObject LockOutline;
        public Renderer BodyRenderer;
        public MeshFilter BodyMeshFilter;
        public CelestialBody Parent;
        public BodyVisualProfile VisualProfile { get; set; }

        public float VisualRadius { get; private set; }
        public bool IsLocked { get; private set; }
        public bool IsHovered { get; private set; }
        public bool Scanned { get; set; }
        public bool Visited { get; set; }
        public int CurrentLod { get; private set; } = -1;
        public float AngularDiameterDeg { get; private set; }
        public float LodUpdateInterval = 0.25f;

        // 视直径阈值（度）：L0/L1/L2/L3 的最低进入值。L4 接管极远目标。
        static readonly float[] LodAngularThresholds = { 12f, 5f, 2f, 0.7f };
        const float LodHysteresis = 1.15f;
        float _lodTimer;
        bool _lodInitialized;
        Material _surfaceMaterial;
        static readonly int BumpScaleId = Shader.PropertyToID("_BumpScale");
        static readonly int BumpMapId = Shader.PropertyToID("_BumpMap");
        static readonly int DetailStrengthId = Shader.PropertyToID("_DetailStrength");
        static readonly int NormalLodFadeId = Shader.PropertyToID("_NormalLodFade");
        static readonly int DetailFadeId = Shader.PropertyToID("_DetailFade");
        static readonly int DetailFadeDistanceId = Shader.PropertyToID("_DetailFadeDistance");
        public static int LodSwitchCount { get; private set; }

        static readonly Color PlanetHighlight = new Color(0.35f, 0.95f, 1f, 1f);
        static readonly Color MoonHighlight = new Color(0.95f, 0.97f, 1f, 1f);
        static readonly Color SunHighlight = new Color(1f, 0.8f, 0.35f, 1f);

        public void Initialize(BodyDefinition def)
        {
            Def = def;
            name = def.NameEn;
            VisualRadius = ScaleService.VisualRadius(def);
            ApplyScale();
        }

        public void ApplyScale()
        {
            VisualRadius = ScaleService.VisualRadius(Def);
            if (TiltRoot != null)
                TiltRoot.localScale = Vector3.one * VisualRadius;
            RefreshLod(true);
        }

        /// <summary>跃迁、传送、比例切换后立即重算，避免黑场结束后仍显示旧 LOD。</summary>
        public void RefreshLod(bool immediate = false)
        {
            if (immediate)
            {
                _lodTimer = 0f;
                _lodInitialized = false;
            }
        }

        public void EvaluateLod(Vector3 cameraPosition, float deltaTime, bool force = false)
        {
            if (BodyMeshFilter == null || VisualRadius <= 0f) return;

            _lodTimer -= Mathf.Max(0f, deltaTime);
            if (!force && _lodTimer > 0f) return;
            _lodTimer = Mathf.Clamp(LodUpdateInterval, 0.15f, 0.5f);

            float distance = Vector3.Distance(cameraPosition, transform.position);
            AngularDiameterDeg = 2f * Mathf.Atan2(VisualRadius, Mathf.Max(distance, 0.0001f)) * Mathf.Rad2Deg;

            int target = MeshFactory.SurfaceLodCount - 1;
            for (int i = 0; i < LodAngularThresholds.Length; i++)
            {
                if (AngularDiameterDeg >= LodAngularThresholds[i])
                {
                    target = i;
                    break;
                }
            }

            if (!force && _lodInitialized && CurrentLod >= 0 && target > CurrentLod)
            {
                // 每次只降一档；在当前档阈值附近增加 15% 迟滞，避免反复跳变。
                int thresholdIndex = CurrentLod;
                if (thresholdIndex < LodAngularThresholds.Length &&
                    AngularDiameterDeg >= LodAngularThresholds[thresholdIndex] / LodHysteresis)
                    target = CurrentLod;
                else
                    target = Mathf.Min(target, CurrentLod + 1);
            }
            else if (!force && _lodInitialized && target == CurrentLod - 1)
            {
                // 相邻升档采用 8% 提前量；跨多档时直接升档，避免远距离靠近后逐级等待。
                int nextIndex = target;
                if (nextIndex >= 0 && nextIndex < LodAngularThresholds.Length &&
                    AngularDiameterDeg < LodAngularThresholds[nextIndex] * 1.08f)
                    target = CurrentLod;
            }

            // 锁定目标至少保持中模；太阳和近景主天体仍可进入 High。
            if (IsLocked) target = Mathf.Min(target, 1);
            if (VisualProfile != null) target = Mathf.Clamp(target, VisualProfile.MinimumLod, VisualProfile.MaximumLod);

            if (!_lodInitialized || target != CurrentLod || force)
            {
                BodyMeshFilter.sharedMesh = MeshFactory.GetSmallBodySphereLod(Def.Id, target);
                CurrentLod = target;
                _lodInitialized = true;
                LodSwitchCount++;
            }

            UpdateSurfaceDistanceEffects(distance, target);
            UpdateAuxiliaryLod(target);
        }

        void UpdateSurfaceDistanceEffects(float distance, int lod)
        {
            if (BodyRenderer == null || BodyRenderer.sharedMaterial == null) return;
            if (_surfaceMaterial == null) _surfaceMaterial = BodyRenderer.sharedMaterial;

            var profile = VisualProfile;
            float normalStrength = profile == null ? 1f : profile.NormalStrength;
            if (Def.Type == BodyType.Star || profile is { DisableTerrainNormals: true } ||
                _surfaceMaterial.GetTexture(BumpMapId) == null)
                normalStrength = 0f;

            // 远景淡出由亮度生成或高频平铺的法线，防止双目渲染闪烁。
            float distanceRadii = distance / Mathf.Max(VisualRadius, 0.0001f);
            float normalLodFade = Mathf.Lerp(1f, 0.25f, Mathf.InverseLerp(6f, 45f, distanceRadii));
            _surfaceMaterial.SetFloat(BumpScaleId, normalStrength);
            _surfaceMaterial.SetFloat(NormalLodFadeId, normalLodFade);

            float detail = profile == null ? 0f : profile.DetailStrength;
            float detailFade = 0f;
            if (profile != null && detail > 0f)
            {
                detailFade = 1f - Mathf.InverseLerp(profile.DetailStartRadii, profile.DetailEndRadii, distanceRadii);
                detailFade = Mathf.Clamp01(detailFade) * (lod <= 2 ? 1f : 0f);
            }
            _surfaceMaterial.SetFloat(DetailFadeId, detailFade);
            _surfaceMaterial.SetFloat(DetailStrengthId, detail);
            _surfaceMaterial.SetFloat(DetailFadeDistanceId, profile?.DetailEndRadii ?? 22f);
        }

        void UpdateAuxiliaryLod(int lod)
        {
            // 云与大气更新频率低，只在跨越中档阈值时替换网格。
            if (CloudLayer != null)
            {
                int cloudLod = Mathf.Min(lod + 1, 2);
                var filter = CloudLayer.GetComponent<MeshFilter>();
                if (filter != null && filter.sharedMesh != MeshFactory.GetSphereLod(cloudLod))
                    filter.sharedMesh = MeshFactory.GetSphereLod(cloudLod);
            }

            if (Atmosphere != null)
            {
                int atmosphereLod = lod <= 1 ? 2 : 3;
                var filter = Atmosphere.GetComponent<MeshFilter>();
                if (filter != null && filter.sharedMesh != MeshFactory.GetSphereLod(atmosphereLod))
                    filter.sharedMesh = MeshFactory.GetSphereLod(atmosphereLod);
            }

            if (RingRoot != null)
            {
                var filter = RingRoot.GetComponent<MeshFilter>();
                if (filter != null)
                {
                    int ringLod = AngularDiameterDeg > 8f ? 0 : AngularDiameterDeg > 1.5f ? 1 : 2;
                    if (filter.sharedMesh == null || _ringLod != ringLod)
                    {
                        filter.sharedMesh = MeshFactory.GetSaturnRing(ringLod);
                        _ringLod = ringLod;
                    }
                }
            }
        }

        int _ringLod = -1;

        public void UpdateRotation(double jd, bool tidalLock, Vector3 tidalTarget)
        {
            if (TiltRoot == null) return;
            TiltRoot.localRotation = Quaternion.Euler(0f, 0f, (float)Def.AxialTiltDeg);

            if (tidalLock && VisualRoot != null)
            {
                Vector3 dir = tidalTarget - transform.position;
                if (dir.sqrMagnitude > 0.0001f)
                    VisualRoot.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            }
            else if (VisualRoot != null)
            {
                double days = jd - SolarSystemDatabase.J2000;
                double turns = days * 24.0 / Def.RotationPeriodHours;
                float angle = (float)((turns - System.Math.Floor(turns)) * 360.0);
                VisualRoot.localRotation = Quaternion.Euler(0f, angle, 0f);
            }

            if (CloudLayer != null)
                CloudLayer.localRotation = Quaternion.Euler(0f, Time.time * 0.6f, 0f);
        }

        public float DistanceTo(Vector3 p) => Vector3.Distance(p, transform.position);
        public float SurfaceDistance(Vector3 p) => DistanceTo(p) - VisualRadius;
        public float DistanceInRadii(Vector3 p) => DistanceTo(p) / Mathf.Max(0.0001f, VisualRadius);

        public string DistanceLabel(Vector3 from)
        {
            float d = DistanceTo(from);
            float radii = d / Mathf.Max(0.0001f, VisualRadius);
            if (d > ScaleService.AuToScene * 0.06f)
                return (d / ScaleService.AuToScene).ToString("0.00") + " AU";
            if (radii > 20f)
                return FormatMeters(d) + "  ·  " + radii.ToString("0") + " R";
            return radii.ToString("0.0") + " R  ·  " + FormatMeters(d);
        }

        public static string FormatMeters(float meters)
        {
            if (meters >= 1000f) return (meters / 1000f).ToString("0.0") + " km";
            return meters.ToString("0") + " m";
        }

        public void SetHovered(bool hovered)
        {
            IsHovered = hovered;
            if (HoverOutline != null) HoverOutline.SetActive(hovered && !IsLocked);
        }

        public void SetLocked(bool locked)
        {
            IsLocked = locked;
            if (LockOutline != null) LockOutline.SetActive(locked);
            if (HoverOutline != null) HoverOutline.SetActive(!locked && IsHovered);
            var cam = Camera.main != null ? Camera.main : PlayerRig.Camera;
            if (cam != null) EvaluateLod(cam.transform.position, 0f, true);
            else RefreshLod(true);
        }

        public Color HighlightColor =>
            Def.Type == BodyType.Star ? SunHighlight :
            Def.Type == BodyType.Moon ? MoonHighlight : PlanetHighlight;
    }

    /// <summary>远景光晕：让远处的天体在星空里仍然清晰可辨。</summary>
    public class BodyGlow : MonoBehaviour
    {
        public CelestialBody Body;
        public float MinAngularDiameterDeg = 0.85f;
        Renderer _renderer;
        MaterialPropertyBlock _block;
        static readonly int ColorId = Shader.PropertyToID("_Color");

        void Awake()
        {
            _renderer = GetComponent<Renderer>();
            _block = new MaterialPropertyBlock();
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null || Body == null || Body.Def == null || _renderer == null) return;

            Vector3 center = Body.transform.position;
            transform.position = center;
            Vector3 toCam = cam.transform.position - center;
            float dist = toCam.magnitude;
            if (dist < 0.001f) return;
            transform.rotation = Quaternion.LookRotation(-toCam.normalized, cam.transform.up);

            float angularSize = dist * Mathf.Tan(MinAngularDiameterDeg * 0.5f * Mathf.Deg2Rad) * 2f;
            float size = Mathf.Max(Body.VisualRadius * 2.6f, angularSize);
            transform.localScale = Vector3.one * size;

            float nearFade = Mathf.InverseLerp(Body.VisualRadius * 45f, Body.VisualRadius * 90f, dist);
            float farFade = 1f - Mathf.InverseLerp(ScaleService.AuToScene * 55f, ScaleService.AuToScene * 80f, dist);
            Color c = Body.Def.Tint;
            c.a = Mathf.Clamp01(nearFade * farFade * 0.6f);
            _renderer.GetPropertyBlock(_block);
            _block.SetColor(ColorId, c);
            _renderer.SetPropertyBlock(_block);
            _renderer.enabled = c.a > 0.01f;
        }
    }
}
