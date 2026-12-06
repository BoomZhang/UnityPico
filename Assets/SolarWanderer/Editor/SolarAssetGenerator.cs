using System.Collections.Generic;
using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using Object = UnityEngine.Object;

namespace SolarWanderer.EditorTools
{
    /// <summary>
    /// 一次性资源与场景装配：导入 TMP Essentials、生成中文动态字体、
    /// 配置行星贴图、从反照率生成法线贴图、注册 Shader、搭建场景。
    /// </summary>
    public static class SolarAssetGenerator
    {
        const string Root = "Assets/SolarWanderer";
        const string Generated = Root + "/Resources/Generated";
        const string FontPath = Root + "/Fonts/ArialUnicode.ttf";
        const string FontAssetPath = Root + "/Resources/Fonts/SolarFont.asset";

        static readonly string[] SolarShaders =
        {
            "Solar/PlanetSurface", "Solar/PlanetClouds", "Solar/Atmosphere", "Solar/SunSurface",
            "Solar/SunCorona", "Solar/BodyGlow", "Solar/Outline", "Solar/SaturnRing",
            "Solar/Starfield", "Solar/OrbitLine"
        };

        [MenuItem("Solar Wanderer/1. Import TMP Essentials", priority = 1)]
        public static void ImportTmpEssentials()
        {
            if (TmpExists())
            {
                Debug.Log("[SolarWanderer] TMP Essentials 已存在。");
                return;
            }

            string path = "Packages/com.unity.ugui/Package Resources/TMP Essential Resources.unitypackage";
            if (!File.Exists(path))
            {
                var guids = AssetDatabase.FindAssets("TMP Essential Resources");
                foreach (var g in guids)
                {
                    string p = AssetDatabase.GUIDToAssetPath(g);
                    if (p.EndsWith(".unitypackage")) { path = p; break; }
                }
            }
            AssetDatabase.ImportPackage(path, false);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Debug.Log("[SolarWanderer] TMP Essentials 导入完成。");
        }

        static bool TmpExists()
        {
            return AssetDatabase.LoadAssetAtPath<Object>("Assets/TextMesh Pro/Resources/TMP Settings.asset") != null;
        }

        [MenuItem("Solar Wanderer/2. Generate Assets", priority = 2)]
        public static void GenerateAll()
        {
            if (!TmpExists())
            {
                ImportTmpEssentials();
                Debug.Log("[SolarWanderer] 请再次运行 Generate Assets 完成字体生成。");
                return;
            }

            EnsureFolder(Root + "/Resources/Fonts");
            EnsureFolder(Root + "/Settings");
            ConfigureGeneratedTextures();
            GenerateNormalMaps();
            GenerateApproximateRoughnessMaps();
            ConfigureGeneratedTextures();
            CreateFontAsset();
            AddAlwaysIncludedShaders();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[SolarWanderer] 资源生成完成。");
        }

        static void EnsureFolder(string path)
        {
            if (!AssetDatabase.IsValidFolder(path))
            {
                string parent = Path.GetDirectoryName(path).Replace('\\', '/');
                string name = Path.GetFileName(path);
                if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
                AssetDatabase.CreateFolder(parent, name);
            }
        }

        [MenuItem("Solar Wanderer/Configure Optimized Texture Imports", priority = 21)]
        public static void ConfigureOptimizedTextureImports()
        {
            ConfigureGeneratedTextures();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[SolarWanderer] 贴图优化导入设置已应用。");
        }

        static void ConfigureGeneratedTextures()
        {
            var guids = AssetDatabase.FindAssets("t:Texture2D", new[] { Generated });
            foreach (var guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;

                string name = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                bool isNormal = name.Contains("_normal");
                bool isRing = name.Contains("ring");
                bool isMasked = name.Contains("clouds") || isRing;

                importer.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                bool isData = isNormal || name.Contains("_roughness");
                importer.sRGBTexture = !isData;
                importer.alphaIsTransparency = isMasked;
                importer.mipmapEnabled = true;
                importer.maxTextureSize = name.EndsWith("_albedo") && IsMinorBody(name) ? 1024 : 2048;
                if (name == "phobos_albedo" || name == "deimos_albedo") importer.maxTextureSize = 512;
                if (isNormal && (name.StartsWith("rock_detail") || name.StartsWith("ice_detail")))
                    importer.maxTextureSize = 512;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.wrapModeU = isRing ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                importer.wrapModeV = isRing ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                importer.isReadable = false;
                importer.SaveAndReimport();
            }
        }

        static bool IsMinorBody(string textureName)
        {
            foreach (var id in new[]
            {
                "io", "europa", "ganymede", "callisto", "titan", "triton", "pluto",
                "titania", "oberon", "phobos", "deimos"
            })
            {
                if (textureName.StartsWith(id + "_")) return true;
            }
            return false;
        }

        static void GenerateNormalMaps()
        {
            GenerateNormal("mercury", 2.4f);
            GenerateNormal("moon", 2.0f);
            GenerateNormal("mars", 1.6f);
            // 气态/冰巨星禁用地形法线，不再从云带亮度生成岩石感法线。
        }

        static void GenerateNormal(string key, float strength)
        {
            string srcPath = null;
            foreach (var ext in new[] { ".jpg", ".png", ".jpeg" })
            {
                string p = Generated + "/" + key + "_albedo" + ext;
                if (File.Exists(p)) { srcPath = p; break; }
            }
            if (srcPath == null) return;

            var importer = AssetImporter.GetAtPath(srcPath) as TextureImporter;
            if (importer == null) return;
            bool wasReadable = importer.isReadable;
            try
            {
                importer.isReadable = true;
                importer.SaveAndReimport();

                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(srcPath);
                if (tex == null) return;

                int w = tex.width;
                int h = tex.height;
                var pixels = tex.GetPixels32();
                var height = new float[w * h];
                for (int i = 0; i < height.Length; i++)
                    height[i] = pixels[i].r * 0.299f + pixels[i].g * 0.587f + pixels[i].b * 0.114f;

                // 轻微模糊，减少贴图噪点造成的法线锯齿
                var blurred = new float[w * h];
                for (int y = 0; y < h; y++)
                {
                    int ym = Mathf.Max(0, y - 1);
                    int yp = Mathf.Min(h - 1, y + 1);
                    for (int x = 0; x < w; x++)
                    {
                        int xm = (x - 1 + w) % w;
                        int xp = (x + 1) % w;
                        float sum = height[y * w + x] * 2f;
                        sum += height[ym * w + x] + height[yp * w + x];
                        sum += height[y * w + xm] + height[y * w + xp];
                        blurred[y * w + x] = sum / 6f;
                    }
                }

                var outPixels = new Color32[w * h];
                for (int y = 0; y < h; y++)
                {
                    int ym = Mathf.Max(0, y - 1);
                    int yp = Mathf.Min(h - 1, y + 1);
                    for (int x = 0; x < w; x++)
                    {
                        int xm = (x - 1 + w) % w;
                        int xp = (x + 1) % w;
                        float dx = (blurred[y * w + xp] - blurred[y * w + xm]) * strength;
                        float dy = (blurred[yp * w + x] - blurred[ym * w + x]) * strength;
                        Vector3 n = new Vector3(-dx, -dy, 1f).normalized;
                        outPixels[y * w + x] = new Color32(
                            (byte)Mathf.Clamp(n.x * 127.5f + 127.5f, 0, 255),
                            (byte)Mathf.Clamp(n.y * 127.5f + 127.5f, 0, 255),
                            (byte)Mathf.Clamp(n.z * 127.5f + 127.5f, 0, 255),
                            255);
                    }
                }

                var outTex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                outTex.SetPixels32(outPixels);
                outTex.Apply();
                string dstPath = Generated + "/" + key + "_normal.png";
                File.WriteAllBytes(dstPath, outTex.EncodeToPNG());
                Object.DestroyImmediate(outTex);

                AssetDatabase.ImportAsset(dstPath, ImportAssetOptions.ForceSynchronousImport);
                Debug.Log("[SolarWanderer] 已生成法线贴图: " + dstPath);
            }
            finally
            {
                // 无论生成成功或异常，都恢复原始 CPU Read/Write 设置，避免构建保留额外副本。
                if (importer != null && importer.isReadable != wasReadable)
                {
                    importer.isReadable = wasReadable;
                    importer.SaveAndReimport();
                }
            }
        }

        [MenuItem("Solar Wanderer/Generate Approximate Roughness", priority = 22)]
        public static void GenerateApproximateRoughnessMaps()
        {
            // 仅从现有艺术化反照率推断，不是真实海陆/地质测绘数据。
            GenerateApproximateRoughness("earth", true);
            GenerateApproximateRoughness("mars", false);
            GenerateApproximateRoughness("moon", false);
            GenerateApproximateRoughness("pluto", false);
            AssetDatabase.Refresh();
        }

        static void GenerateApproximateRoughness(string key, bool earthOcean)
        {
            string srcPath = null;
            foreach (var ext in new[] { ".jpg", ".png", ".jpeg" })
            {
                string candidate = Generated + "/" + key + "_albedo" + ext;
                if (File.Exists(candidate)) { srcPath = candidate; break; }
            }
            if (srcPath == null) return;

            var importer = AssetImporter.GetAtPath(srcPath) as TextureImporter;
            if (importer == null) return;
            bool wasReadable = importer.isReadable;
            try
            {
                importer.isReadable = true;
                importer.SaveAndReimport();
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(srcPath);
                if (tex == null) return;
                var source = tex.GetPixels32();
                var output = new Color32[source.Length];
                for (int i = 0; i < source.Length; i++)
                {
                    Color32 c = source[i];
                    float r = c.r / 255f, g = c.g / 255f, b = c.b / 255f;
                    float roughness = 0.91f;
                    if (earthOcean)
                    {
                        float ocean = Mathf.Clamp01((b - Mathf.Max(r, g) * 0.82f) * 5.5f);
                        float ice = Mathf.Clamp01((Mathf.Min(r, g, b) - 0.68f) * 4f);
                        roughness = Mathf.Lerp(0.88f, 0.34f, ocean);
                        roughness = Mathf.Lerp(roughness, 0.72f, ice);
                    }
                    else if (key == "pluto")
                    {
                        float ice = Mathf.Clamp01((Mathf.Min(r, g, b) - 0.62f) * 3f);
                        roughness = Mathf.Lerp(0.9f, 0.64f, ice);
                    }
                    byte value = (byte)Mathf.RoundToInt(Mathf.Clamp01(roughness) * 255f);
                    output[i] = new Color32(value, value, value, 255);
                }
                var roughnessTexture = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, false);
                roughnessTexture.SetPixels32(output);
                roughnessTexture.Apply();
                string dstPath = Generated + "/" + key + "_roughness.png";
                File.WriteAllBytes(dstPath, roughnessTexture.EncodeToPNG());
                Object.DestroyImmediate(roughnessTexture);
                AssetDatabase.ImportAsset(dstPath, ImportAssetOptions.ForceSynchronousImport);
                Debug.Log("[SolarWanderer] 已生成近似粗糙度: " + dstPath);
            }
            finally
            {
                if (importer.isReadable != wasReadable)
                {
                    importer.isReadable = wasReadable;
                    importer.SaveAndReimport();
                }
            }
        }

        static void CreateFontAsset()
        {
            if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath) != null)
            {
                Debug.Log("[SolarWanderer] 字体资源已存在。");
                return;
            }

            var font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
            if (font == null)
            {
                Debug.LogError("[SolarWanderer] 未找到中文字体: " + FontPath);
                return;
            }

            var fontAsset = TMP_FontAsset.CreateFontAsset(font, 48, 6, GlyphRenderMode.SDFAA,
                2048, 2048, AtlasPopulationMode.Dynamic, true);
            if (fontAsset == null)
            {
                Debug.LogError("[SolarWanderer] 动态字体创建失败。");
                return;
            }

            fontAsset.name = "SolarFont";
            fontAsset.atlasPopulationMode = AtlasPopulationMode.Dynamic;

            string chars = CollectCharacters();
            try
            {
                fontAsset.TryAddCharacters(chars);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[SolarWanderer] 预烘焙字符失败: " + e.Message);
            }

            AssetDatabase.CreateAsset(fontAsset, FontAssetPath);
            foreach (var tex in fontAsset.atlasTextures)
            {
                if (tex != null && !AssetDatabase.Contains(tex))
                    AssetDatabase.AddObjectToAsset(tex, fontAsset);
            }
            if (fontAsset.material != null && !AssetDatabase.Contains(fontAsset.material))
                AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);

            EditorUtility.SetDirty(fontAsset);
            AssetDatabase.SaveAssets();
            Debug.Log("[SolarWanderer] 字体资源生成完成，预烘焙 " + chars.Length + " 个字符。");
        }

        static string CollectCharacters()
        {
            var set = new HashSet<char>();
            for (char c = ' '; c <= '~'; c++) set.Add(c);
            foreach (char c in "，。：；！？（）《》、·—…“”‘’【】「」％°±×÷≈～") set.Add(c);

            var files = Directory.GetFiles(Root, "*.cs", SearchOption.AllDirectories);
            foreach (var file in files)
            {
                string text;
                try { text = File.ReadAllText(file); }
                catch { continue; }
                foreach (char c in text)
                {
                    if (c >= 0x2E80 && c <= 0x9FFF) set.Add(c);
                    else if (c >= 0x3000 && c <= 0x303F) set.Add(c);
                }
            }

            var sb = new StringBuilder(set.Count);
            foreach (var c in set) sb.Append(c);
            return sb.ToString();
        }

        static void AddAlwaysIncludedShaders()
        {
            var graphicsSettings = AssetDatabase.LoadAssetAtPath<Object>("ProjectSettings/GraphicsSettings.asset");
            if (graphicsSettings == null) return;
            var so = new SerializedObject(graphicsSettings);
            var arr = so.FindProperty("m_AlwaysIncludedShaders");
            if (arr == null) return;

            foreach (var name in SolarShaders)
            {
                var shader = Shader.Find(name);
                if (shader == null)
                {
                    Debug.LogWarning("[SolarWanderer] 未找到 Shader: " + name);
                    continue;
                }
                bool exists = false;
                for (int i = 0; i < arr.arraySize; i++)
                {
                    if (arr.GetArrayElementAtIndex(i).objectReferenceValue == shader)
                    {
                        exists = true;
                        break;
                    }
                }
                if (!exists)
                {
                    arr.InsertArrayElementAtIndex(arr.arraySize);
                    arr.GetArrayElementAtIndex(arr.arraySize - 1).objectReferenceValue = shader;
                }
            }
            so.ApplyModifiedProperties();
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Solar Wanderer/3. Setup Scene", priority = 3)]
        public static void SetupScene()
        {
            const string sourceScene = "Assets/Scenes/SampleScene.unity";
            const string targetScene = "Assets/Scenes/SolarWanderer.unity";

            var scene = EditorSceneManager.OpenScene(sourceScene, OpenSceneMode.Single);

            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name == "Demo Root" || root.name.StartsWith("Demo"))
                    Object.DestroyImmediate(root);
            }

            var origin = Object.FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>();
            if (origin != null)
            {
                var controller = origin.GetComponent<CharacterController>();
                if (controller != null) Object.DestroyImmediate(controller);
                var locomotion = origin.transform.Find("Locomotion");
                if (locomotion != null) Object.DestroyImmediate(locomotion.gameObject);
                origin.transform.position = Vector3.zero;
                origin.transform.rotation = Quaternion.identity;
            }

            var light = Object.FindFirstObjectByType<Light>();
            if (light != null && light.type == LightType.Directional)
            {
                light.name = "Solar Sun Light";
                light.transform.rotation = Quaternion.Euler(35f, -20f, 0f);
            }

            if (Object.FindFirstObjectByType<GameBootstrap>() == null)
            {
                var go = new GameObject("GameBootstrap");
                go.AddComponent<GameBootstrap>();
            }

            EnsureFolder(Root + "/Settings");
            SetupVolume();
            SetupPipeline();
            SetupCameraPost();

            EditorSceneManager.SaveScene(scene, targetScene);
            if (File.Exists(sourceScene))
                AssetDatabase.DeleteAsset(sourceScene);

            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(targetScene, true) };

            PlayerSettings.productName = "太阳系漫游者";
            PlayerSettings.companyName = "Solar Wanderer";
            PlayerSettings.colorSpace = ColorSpace.Linear;

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[SolarWanderer] 场景已生成: " + targetScene);
        }

        static void SetupVolume()
        {
            if (Object.FindFirstObjectByType<Volume>() != null) return;

            var go = new GameObject("Global Volume");
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 0f;

            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            string profilePath = Root + "/Settings/SolarVolume.asset";
            if (File.Exists(profilePath))
            {
                var existing = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
                if (existing != null) profile = existing;
            }

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.05f);
            bloom.intensity.Override(0.55f);
            bloom.scatter.Override(0.65f);
            bloom.tint.Override(new Color(1f, 0.9f, 0.82f));

            var tonemapping = profile.Add<Tonemapping>(true);
            tonemapping.mode.Override(TonemappingMode.ACES);

            var color = profile.Add<ColorAdjustments>(true);
            color.postExposure.Override(0.1f);
            color.contrast.Override(8f);
            color.saturation.Override(6f);

            if (!File.Exists(profilePath))
                AssetDatabase.CreateAsset(profile, profilePath);
            else
                EditorUtility.SetDirty(profile);

            volume.profile = profile;
        }

        static void SetupPipeline()
        {
            var pipelineAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/Mobile_RPAsset.asset");
            if (pipelineAsset != null)
            {
                pipelineAsset.msaaSampleCount = 4;
                pipelineAsset.renderScale = 1.1f;
                pipelineAsset.supportsHDR = true;
                GraphicsSettings.defaultRenderPipeline = pipelineAsset;
            }
        }

        static void SetupCameraPost()
        {
            var cam = Camera.main;
            if (cam == null) return;
            var data = cam.GetComponent<UniversalAdditionalCameraData>();
            if (data == null) data = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.None;
            data.antialiasingQuality = AntialiasingQuality.High;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 260000f;
            cam.allowHDR = true;
            cam.clearFlags = CameraClearFlags.Skybox;
        }
    }
}
