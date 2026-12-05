using UnityEngine;

namespace SolarWanderer
{
    /// <summary>
    /// 主屏下方的悬浮陨石球：始终可见，准星对准约 1 秒（或对准后按右扳机 / 回车）切换全景模式。
    /// 使用行星着色器 + 月面贴图与法线，太阳方向光照出明暗交界，边缘辉光指示悬停与全景状态。
    /// </summary>
    public class PanoramaOrb : MonoBehaviour
    {
        public static PanoramaOrb Instance { get; private set; }

        static readonly Color RockTint = new Color(0.42f, 0.38f, 0.34f);
        static readonly Color IdleRim = new Color(0.25f, 0.85f, 1f);
        static readonly Color PanoramaRim = new Color(1f, 0.78f, 0.36f);

        Material _material;
        Vector3 _basePosition;
        float _baseScale;
        float _hover;
        float _progress;
        float _spin;
        bool _hovered;
        bool _panorama;

        void Awake()
        {
            Instance = this;
            _basePosition = transform.localPosition;
            _baseScale = transform.localScale.x;

            _material = new Material(SolarMaterials.Find("Solar/PlanetSurface")) { name = "PanoramaOrb" };
            var albedo = SolarMaterials.LoadTex("moon", "albedo");
            if (albedo != null) _material.SetTexture("_BaseMap", albedo);
            var normal = SolarMaterials.LoadTex("moon", "normal");
            if (normal != null)
            {
                _material.SetTexture("_BumpMap", normal);
                _material.SetFloat("_BumpScale", 2.6f);
            }
            _material.SetFloat("_Smoothness", 0.08f);
            _material.SetFloat("_Shininess", 10f);
            _material.SetFloat("_SpecStrength", 0.2f);
            _material.SetFloat("_Terminator", 0.14f);
            _material.SetFloat("_Ambient", 0.06f);
            _material.SetColor("_Tint", RockTint);
            _material.SetColor("_AtmoColor", IdleRim);
            GetComponent<MeshRenderer>().sharedMaterial = _material;
            Apply();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            // 缓慢自转 + 轻微上下浮动，保持"悬浮陨石"的观感
            _spin += Time.deltaTime * 9f;
            transform.localRotation = Quaternion.Euler(16f, _spin, 0f);
            transform.localPosition = _basePosition + new Vector3(0f, Mathf.Sin(Time.time * 1.6f) * 0.006f, 0f);
            Apply();
        }

        public void SetHovered(bool hovered)
        {
            _hovered = hovered;
            if (!hovered) _progress = 0f;
        }

        public void SetProgress(float progress)
        {
            _progress = progress;
        }

        public void SetPanorama(bool panorama)
        {
            _panorama = panorama;
        }

        /// <summary>射线与球体求交，命中返回 true。</summary>
        public bool Hit(Vector3 origin, Vector3 dir)
        {
            Vector3 center = transform.position;
            float radius = _baseScale * 1.25f;
            Vector3 oc = origin - center;
            float b = Vector3.Dot(oc, dir);
            float c = oc.sqrMagnitude - radius * radius;
            float disc = b * b - c;
            if (disc < 0f) return false;
            float t = -b - Mathf.Sqrt(disc);
            return t > 0.05f && t < 6f;
        }

        void Apply()
        {
            _hover = Mathf.MoveTowards(_hover, _hovered ? 1f : 0f, Time.deltaTime * 8f);
            float k = Mathf.Max(_hover, _progress);
            transform.localScale = Vector3.one * (_baseScale * (1f + _hover * 0.06f + _progress * 0.2f));

            if (_material == null) return;
            _material.SetColor("_Tint", RockTint * (1f + k * 0.9f));
            _material.SetColor("_AtmoColor", _panorama ? PanoramaRim : IdleRim);
            _material.SetFloat("_AtmoStrength", 0.35f + k * 2.4f);
        }
    }
}
