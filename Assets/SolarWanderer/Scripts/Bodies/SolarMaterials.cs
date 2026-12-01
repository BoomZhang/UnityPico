using UnityEngine;

namespace SolarWanderer
{
    public static class SolarMaterials
    {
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
            var mat = new Material(Find("Solar/PlanetSurface")) { name = def.Id + "_surface" };
            var albedo = LoadTex(def.TextureKey, "albedo");
            if (albedo != null) mat.SetTexture("_BaseMap", albedo);
            var normal = LoadTex(def.TextureKey, "normal");
            if (normal != null)
            {
                mat.SetTexture("_BumpMap", normal);
                mat.SetFloat("_BumpScale", 1.0f);
            }
            mat.SetColor("_Tint", def.Type == BodyType.Moon || def.Type == BodyType.Dwarf ? def.Tint : Color.white);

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
                    mat.SetFloat("_UseAlphaAsMask", 1f);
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
