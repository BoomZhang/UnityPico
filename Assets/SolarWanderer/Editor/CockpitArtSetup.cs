using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace SolarWanderer.EditorTools
{
    /// <summary>Idempotent import/material setup for the refined cockpit.</summary>
    public static class CockpitArtSetup
    {
        const string ModelPath = "Assets/SolarWanderer/Resources/Models/Cockpit_Refined.fbx";
        const string TexturePath = "Assets/SolarWanderer/Textures/Cockpit";
        const string MaterialPath = "Assets/SolarWanderer/Resources/Cockpit";
        const string RendererPath = "Assets/Settings/Mobile_Renderer.asset";
        const string PipelinePath = "Assets/Settings/Mobile_RPAsset.asset";

        [MenuItem("SolarWanderer/Art/Setup Refined Cockpit")]
        public static void Setup()
        {
            Directory.CreateDirectory(MaterialPath);
            ConfigureTextures();
            ConfigureModel();
            CreateMaterials();
            ConfigureAmbientOcclusion();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[SolarWanderer] Refined cockpit art setup complete.");
        }

        static void ConfigureTextures()
        {
            ConfigureTexture("CockpitMetal_Normal.png", true, false, 4);
            ConfigureTexture("CockpitFabric_Normal.png", true, false, 4);
            ConfigureTexture("CockpitPanel_Normal.png", true, false, 4);
            ConfigureTexture("CockpitMetal_MetallicSmoothness.png", false, false, 4);
        }

        static void ConfigureTexture(string file, bool normal, bool srgb, int aniso)
        {
            string path = TexturePath + "/" + file;
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                Debug.LogWarning("[SolarWanderer] Missing cockpit texture: " + path);
                return;
            }
            importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = srgb;
            importer.alphaIsTransparency = false;
            importer.mipmapEnabled = true;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.anisoLevel = aniso;
            importer.maxTextureSize = 1024;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
        }

        static void ConfigureModel()
        {
            var importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogWarning("[SolarWanderer] Refined cockpit FBX not found: " + ModelPath);
                return;
            }
            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.CalculateMikk;
            importer.isReadable = true;
            importer.addCollider = false;
            importer.importAnimation = false;
            importer.SaveAndReimport();
        }

        static void CreateMaterials()
        {
            var metalNormal = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath + "/CockpitMetal_Normal.png");
            var metalMask = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath + "/CockpitMetal_MetallicSmoothness.png");
            var fabricNormal = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath + "/CockpitFabric_Normal.png");
            var panelNormal = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath + "/CockpitPanel_Normal.png");

            CreateLit("Metal", new Color(0.13f, 0.16f, 0.20f), 0.68f, 0.72f,
                metalNormal, metalMask, 0.12f, new Vector2(3f, 3f));
            CreateLit("Dark", new Color(0.042f, 0.057f, 0.075f), 0.22f, 0.42f,
                panelNormal, null, 0.10f, new Vector2(3f, 3f));
            CreateLit("Trim", new Color(0.25f, 0.31f, 0.37f), 0.76f, 0.66f,
                metalNormal, metalMask, 0.10f, new Vector2(2f, 2f));
            CreateLit("Fabric", new Color(0.075f, 0.09f, 0.11f), 0f, 0.20f,
                fabricNormal, null, 0.22f, new Vector2(7f, 7f));
            CreateLit("Panel", new Color(0.11f, 0.14f, 0.17f), 0.48f, 0.40f,
                panelNormal, null, 0.10f, new Vector2(3f, 3f));
            CreateLit("Rubber", new Color(0.020f, 0.027f, 0.035f), 0f, 0.28f,
                panelNormal, null, 0.08f, new Vector2(3f, 3f));
            CreateLit("Seat", new Color(0.12f, 0.145f, 0.17f), 0f, 0.18f,
                fabricNormal, null, 0.24f, new Vector2(7f, 7f));
            CreateLit("Stitch", new Color(0.18f, 0.24f, 0.28f), 0f, 0.32f,
                null, null, 0f, Vector2.one);
            CreateLit("Markings", new Color(0.32f, 0.40f, 0.45f), 0.15f, 0.42f,
                null, null, 0f, Vector2.one);
            CreateEmissive("Cyan", new Color(0.02f, 0.085f, 0.11f), new Color(0.12f, 0.76f, 1f), 1.8f);
            CreateEmissive("Gold", new Color(0.10f, 0.062f, 0.02f), new Color(1f, 0.56f, 0.17f), 1.35f);
            CreateEmissive("Screen", new Color(0.005f, 0.014f, 0.026f), new Color(0.035f, 0.17f, 0.30f), 0.7f);
        }

        static void CreateLit(string key, Color color, float metallic, float smoothness,
            Texture normal, Texture mask, float normalScale, Vector2 tiling)
        {
            string path = MaterialPath + "/Cockpit_" + key + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = Shader.Find("Universal Render Pipeline/Lit");
            mat.name = "Cockpit_" + key;
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetTexture("_BumpMap", normal);
            mat.SetFloat("_BumpScale", normalScale);
            mat.SetTexture("_MetallicGlossMap", mask);
            mat.SetTextureScale("_BaseMap", tiling);
            mat.SetTextureScale("_BumpMap", tiling);
            if (mask != null) mat.SetTextureScale("_MetallicGlossMap", tiling);
            if (normal != null) mat.EnableKeyword("_NORMALMAP");
            else mat.DisableKeyword("_NORMALMAP");
            if (mask != null) mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            else mat.DisableKeyword("_METALLICSPECGLOSSMAP");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(mat);
        }

        static void CreateEmissive(string key, Color baseColor, Color emission, float intensity)
        {
            string path = MaterialPath + "/Cockpit_" + key + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = Shader.Find("Universal Render Pipeline/Lit");
            mat.SetColor("_BaseColor", baseColor);
            mat.SetFloat("_Metallic", 0.15f);
            mat.SetFloat("_Smoothness", 0.32f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission * intensity);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(mat);
        }

        static void ConfigureAmbientOcclusion()
        {
            var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (rendererData == null) return;

            var ao = rendererData.rendererFeatures.OfType<ScreenSpaceAmbientOcclusion>().FirstOrDefault();
            if (ao == null)
            {
                ao = ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>();
                ao.name = "Cockpit Low Cost AO";
                AssetDatabase.AddObjectToAsset(ao, rendererData);
                rendererData.rendererFeatures.Add(ao);
                ao.Create();
            }

            var serialized = new SerializedObject(ao);
            var settings = serialized.FindProperty("m_Settings");
            if (settings != null)
            {
                SetEnum(settings, "AOMethod", 1); // Interleaved gradient: no blue-noise dependency.
                SetBool(settings, "Downsample", true);
                SetBool(settings, "AfterOpaque", false);
                SetEnum(settings, "Source", 0); // Depth only.
                SetFloat(settings, "Intensity", 0.62f);
                SetFloat(settings, "DirectLightingStrength", 0.32f);
                SetFloat(settings, "Radius", 0.085f);
                SetEnum(settings, "Samples", 2); // Low / four samples.
                SetEnum(settings, "BlurQuality", 2); // Low / Kawase.
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            ao.SetActive(true);
            EditorUtility.SetDirty(ao);
            EditorUtility.SetDirty(rendererData);

            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            if (pipeline != null)
            {
                var pipelineSerialized = new SerializedObject(pipeline);
                var depth = pipelineSerialized.FindProperty("m_RequireDepthTexture");
                if (depth != null) depth.boolValue = true;
                pipelineSerialized.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(pipeline);
            }
        }

        static void SetFloat(SerializedProperty root, string name, float value)
        {
            var p = root.FindPropertyRelative(name);
            if (p != null) p.floatValue = value;
        }

        static void SetBool(SerializedProperty root, string name, bool value)
        {
            var p = root.FindPropertyRelative(name);
            if (p != null) p.boolValue = value;
        }

        static void SetEnum(SerializedProperty root, string name, int value)
        {
            var p = root.FindPropertyRelative(name);
            if (p != null) p.enumValueIndex = value;
        }
    }
}
