using UnityEngine;

namespace SolarWanderer
{
    public enum BodySurfaceType
    {
        Rocky,
        CloudShrouded,
        GasGiant,
        IceGiant,
        Star,
        SmallRock,
        IcyMoon
    }

    /// <summary>独立于 BodyDefinition 天文数据的视觉参数。</summary>
    [System.Serializable]
    public class BodyVisualProfile
    {
        public string BodyId;
        public BodySurfaceType SurfaceType;
        public string AlbedoKey;
        public string NormalKey;
        public string RoughnessKey;
        public string DetailNormalKey;
        public float NormalStrength = 1f;
        public float DetailStrength;
        public float DetailTiling = 24f;
        public float DetailStartRadii = 5f;
        public float DetailEndRadii = 22f;
        public float AtmosphereStrength;
        public float CloudRotationSpeed = 0.6f;
        public int PreferredTextureSize = 2048;
        public int MinimumLod;
        public int MaximumLod = 4;
        public bool AllowParallax;
        public bool AllowSurfaceStorms;
        public bool DisableTerrainNormals;
    }

    public static class SolarMaterials
    {
        static readonly System.Collections.Generic.Dictionary<string, BodyVisualProfile> Profiles =
            new System.Collections.Generic.Dictionary<string, BodyVisualProfile>();

        public static BodyVisualProfile GetVisualProfile(BodyDefinition def)
        {
            if (def == null) return null;
            if (Profiles.TryGetValue(def.Id, out var cached)) return cached;

            var p = new BodyVisualProfile
            {
                BodyId = def.Id,
                AlbedoKey = def.Id,
                NormalKey = def.Id,
                PreferredTextureSize = def.Type == BodyType.Moon ? 1024 : 2048
            };

            switch (def.Id)
            {
                case "sun":
                    p.SurfaceType = BodySurfaceType.Star;
                    p.NormalStrength = 0f;
                    p.DisableTerrainNormals = true;
                    break;
                case "earth":
                    p.SurfaceType = BodySurfaceType.Rocky;
                    p.NormalStrength = 0.85f;
                    p.DetailNormalKey = "rock_detail";
                    p.DetailStrength = 0.18f;
                    p.DetailTiling = 36f;
                    break;
                case "moon":
                    p.SurfaceType = BodySurfaceType.Rocky;
                    p.NormalStrength = 0.8f;
                    p.DetailNormalKey = "rock_detail";
                    p.DetailStrength = 0.28f;
                    p.DetailTiling = 42f;
                    break;
                case "mars":
                    p.SurfaceType = BodySurfaceType.Rocky;
                    p.NormalStrength = 0.7f;
                    p.DetailNormalKey = "rock_detail";
                    p.DetailStrength = 0.2f;
                    p.DetailTiling = 32f;
                    break;
                case "mercury":
                    p.SurfaceType = BodySurfaceType.Rocky;
                    p.NormalStrength = 0.9f;
                    p.DetailNormalKey = "rock_detail";
                    p.DetailStrength = 0.25f;
                    p.DetailTiling = 38f;
                    break;
                case "venus":
                    p.SurfaceType = BodySurfaceType.CloudShrouded;
                    p.NormalStrength = 0f;
                    p.DisableTerrainNormals = true;
                    break;
                case "jupiter":
                case "saturn":
                    p.SurfaceType = BodySurfaceType.GasGiant;
                    p.NormalStrength = 0f;
                    p.DisableTerrainNormals = true;
                    p.AllowSurfaceStorms = true;
                    p.PreferredTextureSize = 2048;
                    break;
                case "uranus":
                case "neptune":
                    p.SurfaceType = BodySurfaceType.IceGiant;
                    p.NormalStrength = 0f;
                    p.DisableTerrainNormals = true;
                    p.AllowSurfaceStorms = def.Id == "neptune";
                    break;
                case "io":
                    p.SurfaceType = BodySurfaceType.Rocky; // 硫磺火山地貌
                    p.NormalStrength = 0.35f;
                    p.PreferredTextureSize = 1024;
                    break;
                case "europa":
                    p.SurfaceType = BodySurfaceType.IcyMoon;
                    p.NormalStrength = 0.45f;
                    p.DetailNormalKey = "ice_detail";
                    p.DetailStrength = 0.12f;
                    p.DetailTiling = 28f;
                    p.PreferredTextureSize = 1024;
                    break;
                case "titan":
                    p.SurfaceType = BodySurfaceType.CloudShrouded;
                    p.NormalStrength = 0f;
                    p.DisableTerrainNormals = true;
                    p.PreferredTextureSize = 1024;
                    break;
                case "triton":
                case "pluto":
                case "ganymede":
                case "callisto":
                case "titania":
                case "oberon":
                    p.SurfaceType = BodySurfaceType.IcyMoon;
                    p.NormalStrength = 0.35f;
                    p.PreferredTextureSize = 1024;
                    break;
                case "phobos":
                case "deimos":
                    p.SurfaceType = BodySurfaceType.SmallRock;
                    p.NormalStrength = 0.65f;
                    p.PreferredTextureSize = 512;
                    break;
                default:
                    p.SurfaceType = def.Type == BodyType.Moon ? BodySurfaceType.SmallRock : BodySurfaceType.Rocky;
                    break;
            }

            Profiles[def.Id] = p;
            return p;
        }

        public static Texture2D LoadBodyTexture(BodyVisualProfile profile, BodyDefinition def, string suffix)
        {
            string key = profile != null && !string.IsNullOrEmpty(profile.AlbedoKey)
                ? profile.AlbedoKey
                : def.TextureKey;
            var tex = LoadTex(key, suffix);
            if (tex == null && key != def.TextureKey) tex = LoadTex(def.TextureKey, suffix);
            if (tex == null && def.TextureKey != "moon") tex = LoadTex("moon", suffix);
            return tex;
        }
        public static Texture2D LoadTex(string key, string suffix)
        {
            var tex = Resources.Load<Texture2D>("Generated/" + key + "_" + suffix);
            return tex;
        }

        public static Shader Find(string name)
        {
            var s = Shader.Find(name);
            if (s == null) Debug.LogError("[SolarWanderer] 缺少 Shader: " + name);
            return s;
        }

        public static Material CreatePlanetMaterial(BodyDefinition def)
        {
            var profile = GetVisualProfile(def);
            var mat = new Material(Find("Solar/PlanetSurface")) { name = def.Id + "_surface" };
            var albedo = LoadBodyTexture(profile, def, "albedo");
            if (albedo != null) mat.SetTexture("_BaseMap", albedo);
            var normalKey = string.IsNullOrEmpty(profile.NormalKey) ? def.Id : profile.NormalKey;
            var normal = profile.DisableTerrainNormals ? null : LoadTex(normalKey, "normal");
            if (normal == null && normalKey == def.TextureKey)
                normal = LoadTex(def.TextureKey, "normal");
            if (normal != null)
            {
                mat.SetTexture("_BumpMap", normal);
                mat.SetFloat("_BumpScale", profile.NormalStrength);
            }
            else
            {
                mat.SetFloat("_BumpScale", 0f);
                mat.SetFloat("_NormalLodFade", 0f);
            }

            var roughness = LoadTex(def.Id, "roughness");
            if (roughness != null)
            {
                mat.SetTexture("_RoughnessMap", roughness);
                mat.SetFloat("_UseRoughnessMap", 1f);
            }

            if (!string.IsNullOrEmpty(profile.DetailNormalKey))
            {
                var detail = LoadTex(profile.DetailNormalKey, "normal");
                if (detail != null) mat.SetTexture("_DetailNormalMap", detail);
            }
            mat.SetFloat("_DetailTiling", profile.DetailTiling);
            mat.SetFloat("_DetailStrength", profile.DetailStrength);
            mat.SetFloat("_DetailFadeDistance", profile.DetailEndRadii);
            mat.SetFloat("_NormalLodFade", 1f);
            mat.SetFloat("_SurfaceType", (int)profile.SurfaceType);
            mat.SetColor("_Tint", def.Type == BodyType.Moon || def.Type == BodyType.Dwarf ? def.Tint : Color.white);
            // 只有导入流程明确写入海陆 Mask 时才使用 alpha；当前 generated 反照率不包含该约定。
            mat.SetFloat("_UseAlphaAsMask", 0f);

            float atmo = 0f;
            Color atmoColor = def.Tint;
            float night = 0f;
            float spec = 0f;
            float smooth = 0.05f;
            float terminator = 0.06f;

            switch (def.Id)
            {
                case "earth":
                    atmo = 0.65f; atmoColor = new Color(0.32f, 0.62f, 1f); night = 1.4f;
                    spec = 0.2f; smooth = 0.55f; terminator = 0.07f;
                    mat.SetFloat("_Shininess", 96f);
                    var nightTex = LoadTex("earth", "night");
                    if (nightTex != null) mat.SetTexture("_NightMap", nightTex);
                    break;
                case "mars":
                    atmo = 0.16f; atmoColor = new Color(0.95f, 0.6f, 0.45f); terminator = 0.12f;
                    break;
                case "venus":
                    atmo = 0.36f; atmoColor = new Color(0.98f, 0.9f, 0.66f); terminator = 0.16f;
                    break;
                case "mercury":
                    atmo = 0.02f; terminator = 0.035f;
                    break;
                case "moon":
                    atmo = 0.015f; atmoColor = new Color(0.8f, 0.85f, 0.95f); terminator = 0.03f;
                    break;
                case "jupiter":
                    atmo = 0.26f; atmoColor = new Color(0.95f, 0.82f, 0.6f); terminator = 0.09f;
                    break;
                case "saturn":
                    atmo = 0.22f; atmoColor = new Color(0.97f, 0.88f, 0.68f); terminator = 0.09f;
                    break;
                case "uranus":
                    atmo = 0.3f; atmoColor = new Color(0.55f, 0.9f, 1f); terminator = 0.08f;
                    break;
                case "neptune":
                    atmo = 0.34f; atmoColor = new Color(0.35f, 0.55f, 1f); terminator = 0.08f;
                    break;
                case "pluto":
                    atmo = 0.06f; terminator = 0.05f;
                    break;
                default:
                    atmo = 0.03f; terminator = 0.04f;
                    break;
            }

            mat.SetFloat("_AtmoStrength", atmo);
            mat.SetColor("_AtmoColor", atmoColor);
            mat.SetFloat("_NightIntensity", night);
            mat.SetFloat("_SpecStrength", spec);
            mat.SetFloat("_Smoothness", smooth);
            mat.SetFloat("_Terminator", terminator);
            mat.SetFloat("_Ambient", 0.014f);
            mat.SetFloat("_AtmoStrength", Mathf.Max(atmo, profile.AtmosphereStrength));
            return mat;
        }

        public static Material CreateCloudMaterial()
        {
            var mat = new Material(Find("Solar/PlanetClouds")) { name = "earth_clouds" };
            var tex = LoadTex("earth", "clouds");
            if (tex != null) mat.SetTexture("_CloudMap", tex);
            mat.SetColor("_Color", new Color(1f, 1f, 1f, 1f));
            mat.SetFloat("_Opacity", 0.92f);
            return mat;
        }

        public static Material CreateAtmosphereMaterial(Color color, float intensity, float power)
        {
            var mat = new Material(Find("Solar/Atmosphere")) { name = "atmosphere" };
            mat.SetColor("_Color", color);
            mat.SetFloat("_Intensity", intensity);
            mat.SetFloat("_Power", power);
            return mat;
        }

        public static Material CreateSunMaterial()
        {
            var mat = new Material(Find("Solar/SunSurface")) { name = "sun_surface" };
            var tex = LoadTex("sun", "albedo");
            if (tex != null) mat.SetTexture("_MainTex", tex);
            mat.SetColor("_Color", new Color(1f, 0.48f, 0.14f));
            mat.SetColor("_HotColor", new Color(1f, 0.9f, 0.68f));
            mat.SetFloat("_Intensity", 0.95f);
            return mat;
        }

        public static Material CreateCoronaMaterial()
        {
            var mat = new Material(Find("Solar/SunCorona")) { name = "sun_corona" };
            mat.SetColor("_Color", new Color(1f, 0.65f, 0.24f));
            mat.SetFloat("_Intensity", 0.65f);
            mat.SetFloat("_Falloff", 3.8f);
            return mat;
        }

        public static Material CreateRingMaterial()
        {
            var mat = new Material(Find("Solar/SaturnRing")) { name = "saturn_ring" };
            var tex = LoadTex("saturn", "ring");
            if (tex != null) mat.SetTexture("_RingTex", tex);
            mat.SetColor("_Color", new Color(0.96f, 0.89f, 0.74f));
            mat.SetFloat("_Opacity", 0.98f);
            return mat;
        }

        public static Material CreateGlowMaterial()
        {
            var mat = new Material(Find("Solar/BodyGlow")) { name = "body_glow" };
            mat.SetColor("_Color", Color.white);
            mat.SetFloat("_Intensity", 1.1f);
            return mat;
        }

        public static Material CreateOutlineMaterial(Color color, float strength)
        {
            var mat = new Material(Find("Solar/Outline")) { name = "outline" };
            mat.SetColor("_Color", color);
            mat.SetFloat("_Strength", strength);
            mat.SetFloat("_Power", 2.4f);
            return mat;
        }

        public static Material CreateOrbitMaterial()
        {
            var mat = new Material(Find("Solar/OrbitLine")) { name = "orbit_line" };
            mat.SetColor("_Color", new Color(0.55f, 0.78f, 1f, 0.5f));
            return mat;
        }

        public static Material CreateAsteroidMaterial()
        {
            var mat = new Material(Find("Universal Render Pipeline/Lit")) { name = "asteroid" };
            mat.SetColor("_BaseColor", new Color(0.36f, 0.33f, 0.3f));
            mat.SetFloat("_Smoothness", 0.05f);
            mat.SetFloat("_Metallic", 0f);
            return mat;
        }

        public static Material CreateStarfieldMaterial()
        {
            var mat = new Material(Find("Solar/Starfield")) { name = "starfield" };
            mat.SetColor("_TopColor", new Color(0.012f, 0.016f, 0.035f));
            mat.SetColor("_BottomColor", new Color(0.003f, 0.005f, 0.012f));
            mat.SetFloat("_StarBrightness", 1.15f);
            mat.SetFloat("_GalaxyBrightness", 0.11f);
            mat.SetColor("_GalaxyColor", new Color(0.62f, 0.68f, 0.9f));
            return mat;
        }
    }
}
