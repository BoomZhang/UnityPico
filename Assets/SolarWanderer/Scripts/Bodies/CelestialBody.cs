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
        public CelestialBody Parent;

        public float VisualRadius { get; private set; }
        public bool IsLocked { get; private set; }
        public bool IsHovered { get; private set; }
        public bool Scanned { get; set; }
        public bool Visited { get; set; }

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
        }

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
