using UnityEngine;
using UnityEngine.Rendering;

namespace SolarWanderer
{
    /// <summary>
    /// 飞船观景座舱：优先加载 Blender 导出的精细模型，缺失时使用程序化几何体兜底。
    /// 座舱固定在 XR Origin 下，提供静态参照以降低晕动感。
    /// </summary>
    public static class CockpitBuilder
    {
        public static GameObject Current { get; private set; }
        public static GameObject CurrentLight { get; private set; }

        public static void SetVisible(bool visible)
        {
            if (Current != null) Current.SetActive(visible);
            if (CurrentLight != null) CurrentLight.SetActive(visible);
        }

        public static void Build(Transform root)
        {
            var model = Resources.Load<GameObject>("Models/Cockpit");
            if (model != null)
            {
                var instance = Object.Instantiate(model, root, false);
                instance.name = "Cockpit";
                instance.transform.localPosition = new Vector3(0f, 0f, 0.4f);
                instance.transform.localRotation = Quaternion.identity;
                instance.transform.localScale = Vector3.one * 1.08f;
                Current = instance;

                // 自动校正尺寸（不同导出单位兜底）
                var bounds = CalculateBounds(instance);
                if (bounds.size.x > 8f || bounds.size.x < 0.8f)
                {
                    float scale = 2.9f / Mathf.Max(bounds.size.x, 0.001f);
                    instance.transform.localScale = Vector3.one * scale;
                }

                StripColliders(instance);
                ApplyMaterials(instance);
                BuildCabinExtras(instance.transform, root);
                AddInteriorLight(root);
                return;
            }

            BuildProcedural(root);
            BuildCabinExtras(Current.transform, root);
            AddInteriorLight(root);
        }

        static Bounds CalculateBounds(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return new Bounds(Vector3.zero, Vector3.one);
            Bounds b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            return b;
        }

        static void StripColliders(GameObject go)
        {
            foreach (var c in go.GetComponentsInChildren<Collider>())
                Object.Destroy(c);
        }

        static void ApplyMaterials(GameObject go)
        {
            var metal = MakeMaterial("Cockpit_Metal", new Color(0.09f, 0.11f, 0.14f), 0.82f, 0.36f);
            var dark = MakeMaterial("Cockpit_Dark", new Color(0.035f, 0.045f, 0.06f), 0.4f, 0.5f);
            var fabric = MakeMaterial("Cockpit_Fabric", new Color(0.05f, 0.06f, 0.075f), 0.05f, 0.7f);
            var trim = MakeMaterial("Cockpit_Trim", new Color(0.11f, 0.13f, 0.16f), 0.9f, 0.28f);
            var cyan = MakeEmissive("Cockpit_Cyan", new Color(0.25f, 0.9f, 1f), 2.4f);
            var gold = MakeEmissive("Cockpit_Gold", new Color(1f, 0.72f, 0.3f), 1.8f);
            var screen = MakeEmissive("Cockpit_Screen", new Color(0.06f, 0.22f, 0.38f), 0.7f);

            foreach (var renderer in go.GetComponentsInChildren<Renderer>())
            {
                var mats = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var mat = mats[i];
                    if (mat == null) continue;
                    string n = mat.name.ToLowerInvariant();
                    Material replacement;
                    if (n.Contains("screen"))
                        replacement = screen;
                    else if (n.Contains("emissive") || n.Contains("glow") || n.Contains("light"))
                        replacement = n.Contains("gold") || n.Contains("amber") || n.Contains("warm") ? gold : cyan;
                    else if (n.Contains("fabric") || n.Contains("seat") || n.Contains("cushion"))
                        replacement = fabric;
                    else if (n.Contains("trim") || n.Contains("chrome") || n.Contains("rail"))
                        replacement = trim;
                    else if (n.Contains("dark") || n.Contains("floor"))
                        replacement = dark;
                    else
                        replacement = metal;
                    if (replacement != null) mats[i] = replacement;
                    changed = true;
                }
                if (changed) renderer.sharedMaterials = mats;
            }
        }

        static Material MakeMaterial(string name, Color color, float metallic, float smoothness)
        {
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            return mat;
        }

        static Material MakeEmissive(string name, Color color, float intensity)
        {
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            mat.SetColor("_BaseColor", new Color(color.r * 0.25f, color.g * 0.25f, color.b * 0.25f));
            mat.SetFloat("_Metallic", 0.2f);
            mat.SetFloat("_Smoothness", 0.3f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", color * intensity);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            return mat;
        }

        static void AddInteriorLight(Transform root)
        {
            var lightGo = new GameObject("Cockpit Interior Light");
            lightGo.transform.SetParent(root, false);
            lightGo.transform.localPosition = new Vector3(0f, 2.05f, 0.75f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(0.55f, 0.75f, 1f);
            light.intensity = 0.85f;
            light.range = 3.5f;
            light.shadows = LightShadows.None;
            CurrentLight = lightGo;
        }

        /// <summary>补全后舱壁、舱内支架与操作台屏幕外壳。</summary>
        static void BuildCabinExtras(Transform cockpit, Transform root)
        {
            var metal = MakeMaterial("Cabin_Metal", new Color(0.06f, 0.08f, 0.1f), 0.8f, 0.32f);
            var dark = MakeMaterial("Cabin_Dark", new Color(0.02f, 0.03f, 0.045f), 0.35f, 0.45f);
            var trim = MakeMaterial("Cabin_Trim", new Color(0.16f, 0.2f, 0.24f), 0.9f, 0.26f);
            var cyan = MakeEmissive("Cabin_Cyan", new Color(0.3f, 0.9f, 1f), 1.8f);
            var warm = MakeEmissive("Cabin_Warm", new Color(1f, 0.72f, 0.36f), 1.2f);
            var key = MakeMaterial("Cabin_Key", new Color(0.07f, 0.09f, 0.12f), 0.5f, 0.3f);
            var screen = MakeEmissive("Cabin_Screen", new Color(0.14f, 0.48f, 0.9f), 0.32f);
            var glow = MakeEmissive("Cabin_Glow", new Color(0.3f, 0.85f, 1f), 0.7f);

            // 后舱壁与侧后方补板
            AddBox(cockpit, root, "RearBulkhead", new Vector3(0f, 1.4f, -1.55f),
                new Vector3(3.6f, 2.6f, 0.08f), Vector3.zero, metal);
            for (int side = -1; side <= 1; side += 2)
            {
                AddBox(cockpit, root, "RearSideFill", new Vector3(side * 1.76f, 1.35f, -1.2f),
                    new Vector3(0.08f, 2.3f, 1.0f), Vector3.zero, metal);
                AddBox(cockpit, root, "RearRib", new Vector3(side * 0.9f, 1.4f, -1.49f),
                    new Vector3(0.1f, 2.4f, 0.12f), Vector3.zero, trim);
                AddBox(cockpit, root, "RearFloorRail", new Vector3(side * 1.1f, 0.06f, -1.25f),
                    new Vector3(0.06f, 0.04f, 1.0f), Vector3.zero, trim);
            }

            // 后舱门/观察窗与灯带
            AddBox(cockpit, root, "RearHatch", new Vector3(0f, 1.15f, -1.49f),
                new Vector3(0.92f, 1.42f, 0.05f), Vector3.zero, dark);
            AddBox(cockpit, root, "RearLightStrip", new Vector3(0f, 1.48f, -1.47f),
                new Vector3(0.035f, 1.9f, 0.02f), Vector3.zero, cyan);
            var porthole = Primitive(Shape.Ring, cockpit, "RearPorthole",
                LocalPoint(cockpit, root, new Vector3(0f, 1.9f, -1.48f)),
                LocalSize(cockpit, new Vector3(0.34f, 0.34f, 0.34f)), trim);
            porthole.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            // 后舱侧屏与状态灯
            for (int side = -1; side <= 1; side += 2)
            {
                AddBox(cockpit, root, "RearSidePanel", new Vector3(side * 1.02f, 1.6f, -1.5f),
                    new Vector3(0.46f, 0.3f, 0.03f), Vector3.zero, dark);
                AddBox(cockpit, root, "RearSideScreen", new Vector3(side * 1.02f, 1.6f, -1.47f),
                    new Vector3(0.38f, 0.22f, 0.008f), Vector3.zero, screen);
                AddBox(cockpit, root, "RearSideLine", new Vector3(side * 1.02f, 1.6f, -1.465f),
                    new Vector3(0.3f, 0.012f, 0.004f), Vector3.zero, glow);
                AddShape(Shape.Sphere, cockpit, root, "RearStatusLamp",
                    new Vector3(side * 0.52f, 1.98f, -1.46f),
                    new Vector3(0.03f, 0.03f, 0.03f), Vector3.zero, warm);
            }
            AddBox(cockpit, root, "RearTopRail", new Vector3(0f, 2.18f, -1.49f),
                new Vector3(2.9f, 0.06f, 0.05f), Vector3.zero, trim);

            // 后舱地面/顶板与横向管路
            AddBox(cockpit, root, "RearFloorPanel", new Vector3(0f, 0.02f, -1.28f),
                new Vector3(3.4f, 0.02f, 1.0f), Vector3.zero, dark);
            AddBox(cockpit, root, "RearCeilingPanel", new Vector3(0f, 2.56f, -1.28f),
                new Vector3(3.4f, 0.06f, 1.0f), Vector3.zero, metal);
            var pipe = Primitive(Shape.Cylinder, cockpit, "RearPipe",
                LocalPoint(cockpit, root, new Vector3(0f, 2.18f, -1.28f)),
                LocalSize(cockpit, new Vector3(0.07f, 1.2f, 0.07f)), trim);
            pipe.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);

            BuildConsoleDetails(cockpit, root, metal, dark, trim, key, cyan, warm, screen, glow);

            // 额外舱内灯（随座舱一起隐藏）
            AddCabinLight(cockpit, root, "Rear Cabin Light", new Vector3(0f, 1.95f, -1.05f),
                new Color(0.45f, 0.72f, 1f), 0.5f, 3f);
            AddCabinLight(cockpit, root, "Console Fill Light", new Vector3(0f, 1.55f, 1.2f),
                new Color(1f, 0.8f, 0.58f), 0.45f, 2.4f);
            AddCabinLight(cockpit, root, "Console Overhead Light", new Vector3(0f, 1.9f, 1.35f),
                new Color(0.8f, 0.9f, 1f), 0.35f, 2.2f);
            AddCabinLight(cockpit, root, "Screen Spill Light", new Vector3(0f, 1.05f, 1.02f),
                new Color(0.35f, 0.8f, 1f), 0.3f, 1.3f);
        }

        /// <summary>操作台实体：屏幕外壳、实体按键区、侧屏与状态灯。</summary>
        static void BuildConsoleDetails(Transform cockpit, Transform root, Material metal, Material dark,
            Material trim, Material key, Material cyan, Material warm, Material screen, Material glow)
        {
            const float tilt = 22f;
            const float mountZ = 1.29f;

            // 屏幕外壳（UI 位于其前方 3cm，外壳四周留出金属边框）
            AddBox(cockpit, root, "ConsoleMount", new Vector3(0f, 1.08f, mountZ),
                new Vector3(1.14f, 0.66f, 0.045f), new Vector3(tilt, 0f, 0f), metal);
            for (int side = -1; side <= 1; side += 2)
                AddBox(cockpit, root, "ConsoleBracket", new Vector3(side * 0.57f, 1.08f, mountZ + 0.01f),
                    new Vector3(0.05f, 0.56f, 0.06f), new Vector3(tilt, 0f, 0f), trim);

            // 边框装饰：侧边灯条 / 顶部扫描条 / 底部状态灯 / 四角螺丝
            for (int side = -1; side <= 1; side += 2)
                AddBox(cockpit, root, "ConsoleEdgeStrip", new Vector3(side * 0.5f, 1.08f, mountZ + 0.005f),
                    new Vector3(0.012f, 0.56f, 0.014f), new Vector3(tilt, 0f, 0f), cyan);
            AddBox(cockpit, root, "ConsoleTopBar", ConsolePoint(0f, 1.35f, 0.03f, mountZ),
                new Vector3(0.36f, 0.012f, 0.012f), new Vector3(tilt, 0f, 0f), cyan);
            AddBox(cockpit, root, "ConsoleBottomGlow", ConsolePoint(0f, 0.805f, 0.03f, mountZ),
                new Vector3(1.0f, 0.012f, 0.014f), new Vector3(tilt, 0f, 0f), cyan);

            for (int i = 0; i < 5; i++)
                AddShape(Shape.Sphere, cockpit, root, "ConsoleStatus_" + i,
                    ConsolePoint(-0.18f + i * 0.09f, 0.825f, 0.045f, mountZ),
                    new Vector3(0.018f, 0.018f, 0.018f), Vector3.zero,
                    i == 2 ? warm : cyan);

            for (int side = -1; side <= 1; side += 2)
                for (int row = -1; row <= 1; row += 2)
                    AddShape(Shape.Sphere, cockpit, root, "ConsoleScrew",
                        ConsolePoint(side * 0.525f, 1.08f + row * 0.285f, 0.03f, mountZ),
                        new Vector3(0.022f, 0.022f, 0.022f), Vector3.zero, trim);

            // 发射键上方的通风格栅与发射键下方的实体按键
            for (int side = -1; side <= 1; side += 2)
            {
                AddBox(cockpit, root, "ConsoleVent", ConsolePoint(side * 0.3f, 1.2f, 0.022f, mountZ),
                    new Vector3(0.22f, 0.1f, 0.012f), new Vector3(tilt, 0f, 0f), dark);
                for (int i = 0; i < 3; i++)
                    AddBox(cockpit, root, "ConsoleVentSlat",
                        ConsolePoint(side * 0.3f, 1.175f + i * 0.025f, 0.03f, mountZ),
                        new Vector3(0.18f, 0.006f, 0.004f), new Vector3(tilt, 0f, 0f), glow);
            }
            for (int row = 0; row < 2; row++)
            {
                for (int i = 0; i < 4; i++)
                {
                    float x = (i < 2 ? -1f : 1f) * (0.24f + (i % 2) * 0.1f);
                    float y = 0.965f - row * 0.065f;
                    AddBox(cockpit, root, "ConsoleKey_" + row + "_" + i,
                        ConsolePoint(x, y, 0.026f, mountZ),
                        new Vector3(0.05f, 0.03f, 0.012f), new Vector3(tilt, 0f, 0f),
                        (row == 0 && i == 1) || (row == 1 && i == 2) ? glow : key);
                }
            }

            // 下方实体键盘区
            AddBox(cockpit, root, "NavKeyDeck", new Vector3(0f, 0.765f, 1.02f),
                new Vector3(1.22f, 0.05f, 0.34f), Vector3.zero, metal);
            AddBox(cockpit, root, "NavKeyDeckLip", new Vector3(0f, 0.80f, 1.19f),
                new Vector3(1.24f, 0.014f, 0.02f), Vector3.zero, trim);
            AddBox(cockpit, root, "NavDeckWarmStrip", new Vector3(0f, 0.809f, 1.19f),
                new Vector3(0.7f, 0.012f, 0.012f), Vector3.zero, warm);

            for (int row = 0; row < 3; row++)
            {
                for (int col = 0; col < 9; col++)
                {
                    Material mat = key;
                    if (row == 0 && col == 2) mat = cyan;
                    else if (row == 0 && col == 6) mat = warm;
                    else if (row == 2 && col == 4) mat = cyan;
                    else if ((row == 1 && col == 0) || (row == 1 && col == 8)) mat = dark;
                    AddBox(cockpit, root, "NavKey_" + row + "_" + col,
                        new Vector3(-0.28f + col * 0.07f, 0.792f, 0.95f + row * 0.08f),
                        new Vector3(0.052f, 0.014f, 0.052f), Vector3.zero, mat);
                }
            }

            // 左侧摇杆
            AddShape(Shape.Cylinder, cockpit, root, "StickBase",
                new Vector3(-0.44f, 0.795f, 1.02f), new Vector3(0.11f, 0.008f, 0.11f), Vector3.zero, trim);
            AddShape(Shape.Cylinder, cockpit, root, "StickRing",
                new Vector3(-0.44f, 0.805f, 1.02f), new Vector3(0.09f, 0.003f, 0.09f), Vector3.zero, cyan);
            AddShape(Shape.Cylinder, cockpit, root, "StickShaft",
                new Vector3(-0.44f, 0.845f, 1.02f), new Vector3(0.024f, 0.045f, 0.024f), Vector3.zero, trim);
            AddShape(Shape.Sphere, cockpit, root, "StickKnob",
                new Vector3(-0.44f, 0.895f, 1.02f), new Vector3(0.05f, 0.05f, 0.05f), Vector3.zero, dark);

            // 右侧轨迹球
            AddShape(Shape.Cylinder, cockpit, root, "BallBase",
                new Vector3(0.44f, 0.795f, 1.02f), new Vector3(0.1f, 0.006f, 0.1f), Vector3.zero, trim);
            AddShape(Shape.Sphere, cockpit, root, "Ball",
                new Vector3(0.44f, 0.825f, 1.02f), new Vector3(0.07f, 0.07f, 0.07f), Vector3.zero, dark);

            // 左右两侧辅助显示屏
            for (int side = -1; side <= 1; side += 2)
            {
                var rot = Quaternion.Euler(18f, side * 24f, 0f);
                Vector3 basePos = new Vector3(side * 0.68f, 1.04f, 1.03f);
                Vector3 front = -(rot * Vector3.forward);
                Vector3 right = rot * Vector3.right;
                Vector3 up = rot * Vector3.up;
                Vector3 euler = new Vector3(18f, side * 24f, 0f);

                AddBox(cockpit, root, "SideMfdFrame", basePos,
                    new Vector3(0.3f, 0.21f, 0.035f), euler, metal);
                AddBox(cockpit, root, "SideMfdScreen", basePos + front * 0.021f,
                    new Vector3(0.24f, 0.145f, 0.008f), euler, screen);
                AddBox(cockpit, root, "SideMfdLabel", basePos + front * 0.026f + up * 0.082f,
                    new Vector3(0.2f, 0.008f, 0.004f), euler, cyan);
                AddBox(cockpit, root, "SideMfdHead", basePos + front * 0.028f + up * 0.056f,
                    new Vector3(0.21f, 0.012f, 0.003f), euler, cyan);
                for (int i = 0; i < 3; i++)
                    AddBox(cockpit, root, "SideMfdLine", basePos + front * 0.028f + up * (0.03f - i * 0.03f),
                        new Vector3(0.18f, 0.008f, 0.003f), euler, glow);
                AddBox(cockpit, root, "SideMfdGauge", basePos + front * 0.028f + up * (-0.05f) + right * 0.075f,
                    new Vector3(0.05f, 0.03f, 0.003f), euler, glow);
                for (int i = -1; i <= 1; i++)
                    AddShape(Shape.Sphere, cockpit, root, "SideMfdBtn", 
                        basePos + front * 0.024f + up * (-0.088f) + right * (i * 0.045f),
                        new Vector3(0.022f, 0.022f, 0.022f), Vector3.zero, i == 0 ? warm : cyan);
            }
        }

        static Vector3 ConsolePoint(float x, float y, float front, float mountZ)
        {
            float z = mountZ + (y - 1.08f) * Mathf.Tan(22f * Mathf.Deg2Rad) - front;
            return new Vector3(x, y, z);
        }

        static GameObject AddShape(Shape shape, Transform cockpit, Transform root, string name,
            Vector3 rootPos, Vector3 rootSize, Vector3 rootEuler, Material material)
        {
            var go = Primitive(shape, cockpit, name, LocalPoint(cockpit, root, rootPos),
                LocalSize(cockpit, rootSize), material);
            go.transform.localRotation = Quaternion.Euler(rootEuler);
            return go;
        }

        static void AddCabinLight(Transform cockpit, Transform root, string name, Vector3 rootPos,
            Color color, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(cockpit, false);
            go.transform.localPosition = LocalPoint(cockpit, root, rootPos);
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
        }

        static void AddBox(Transform cockpit, Transform root, string name, Vector3 rootPos,
            Vector3 rootSize, Vector3 rootEuler, Material material)
        {
            var go = Primitive(Shape.Cube, cockpit, name, LocalPoint(cockpit, root, rootPos),
                LocalSize(cockpit, rootSize), material);
            go.transform.localRotation = Quaternion.Euler(rootEuler);
        }

        static Vector3 LocalPoint(Transform cockpit, Transform root, Vector3 rootPos)
        {
            return cockpit.InverseTransformPoint(root.TransformPoint(rootPos));
        }

        static Vector3 LocalSize(Transform cockpit, Vector3 rootSize)
        {
            Vector3 s = cockpit.lossyScale;
            return new Vector3(
                rootSize.x / Mathf.Max(Mathf.Abs(s.x), 0.0001f),
                rootSize.y / Mathf.Max(Mathf.Abs(s.y), 0.0001f),
                rootSize.z / Mathf.Max(Mathf.Abs(s.z), 0.0001f));
        }

        static void BuildProcedural(Transform root)
        {
            var cockpit = new GameObject("Cockpit (Procedural)").transform;
            cockpit.SetParent(root, false);
            Current = cockpit.gameObject;

            var metal = MakeMaterial("Cockpit_Metal", new Color(0.095f, 0.11f, 0.135f), 0.8f, 0.34f);
            var dark = MakeMaterial("Cockpit_Dark", new Color(0.03f, 0.04f, 0.055f), 0.3f, 0.5f);
            var fabric = MakeMaterial("Cockpit_Fabric", new Color(0.055f, 0.06f, 0.075f), 0.02f, 0.65f);
            var trim = MakeMaterial("Cockpit_Trim", new Color(0.2f, 0.24f, 0.28f), 0.9f, 0.24f);
            var cyan = MakeEmissive("Cockpit_Cyan", new Color(0.3f, 0.9f, 1f), 2.2f);
            var gold = MakeEmissive("Cockpit_Gold", new Color(1f, 0.72f, 0.32f), 1.6f);

            // 地板
            var floor = Primitive(Shape.Cylinder, cockpit, "Floor", new Vector3(0f, -0.05f, 0f),
                new Vector3(3.0f, 0.05f, 3.0f), metal);
            var floorInset = Primitive(Shape.Cylinder, cockpit, "FloorInset", new Vector3(0f, 0.001f, 0f),
                new Vector3(2.0f, 0.004f, 2.0f), dark);
            var floorRing = Primitive(Shape.Ring, cockpit, "FloorRing", new Vector3(0f, 0.01f, 0f),
                new Vector3(1.95f, 1.95f, 1.95f), trim);

            // 座舱窗框（前方竖直圆环）
            var frame = Primitive(Shape.Ring, cockpit, "WindowFrame", new Vector3(0f, 1.55f, 1.45f),
                new Vector3(1.15f, 1.15f, 1.15f), trim);
            frame.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            for (int i = 0; i < 8; i++)
            {
                float a = i * 45f;
                var strut = Primitive(Shape.Cube, cockpit, "Strut_" + i, Vector3.zero,
                    new Vector3(0.03f, 0.36f, 0.045f), metal);
                strut.transform.localPosition = new Vector3(Mathf.Sin(a * Mathf.Deg2Rad) * 1.4f, 1.55f + Mathf.Cos(a * Mathf.Deg2Rad) * 1.4f, 1.45f);
                strut.transform.localRotation = Quaternion.Euler(0f, 0f, -a);
            }

            // 前控制台
            var console = Primitive(Shape.Cube, cockpit, "Console", new Vector3(0f, 0.76f, 1.02f),
                new Vector3(1.62f, 0.24f, 0.42f), metal);
            console.transform.localRotation = Quaternion.Euler(-18f, 0f, 0f);
            var consoleGlow = Primitive(Shape.Cube, cockpit, "ConsoleGlow", new Vector3(0f, 0.89f, 1.0f),
                new Vector3(1.44f, 0.012f, 0.14f), cyan);
            consoleGlow.transform.localRotation = Quaternion.Euler(-18f, 0f, 0f);

            // 侧控制台
            for (int side = -1; side <= 1; side += 2)
            {
                var sideConsole = Primitive(Shape.Cube, cockpit, "SideConsole", new Vector3(side * 1.04f, 0.8f, 0.5f),
                    new Vector3(0.3f, 0.32f, 0.8f), metal);
                sideConsole.transform.localRotation = Quaternion.Euler(0f, side * -8f, side * 5f);
                var strip = Primitive(Shape.Cube, cockpit, "SideGlow", new Vector3(side * 0.96f, 0.98f, 0.5f),
                    new Vector3(0.02f, 0.01f, 0.58f), cyan);
                strip.transform.localRotation = Quaternion.Euler(0f, side * -8f, 0f);
            }

            // 座椅
            var seatBase = Primitive(Shape.Cube, cockpit, "SeatBase", new Vector3(0f, 0.46f, -0.62f),
                new Vector3(0.78f, 0.16f, 0.72f), fabric);
            var seatBack = Primitive(Shape.Cube, cockpit, "SeatBack", new Vector3(0f, 0.92f, -0.94f),
                new Vector3(0.78f, 0.86f, 0.14f), fabric);
            seatBack.transform.localRotation = Quaternion.Euler(8f, 0f, 0f);
            Primitive(Shape.Cube, cockpit, "Headrest", new Vector3(0f, 1.42f, -0.98f),
                new Vector3(0.42f, 0.24f, 0.16f), fabric);
            for (int side = -1; side <= 1; side += 2)
                Primitive(Shape.Cube, cockpit, "Armrest", new Vector3(side * 0.47f, 0.66f, -0.68f),
                    new Vector3(0.12f, 0.1f, 0.5f), trim);

            // 顶部结构与灯带
            Primitive(Shape.Cube, cockpit, "Canopy", new Vector3(0f, 2.58f, 0.3f),
                new Vector3(2.5f, 0.06f, 1.6f), metal);
            Primitive(Shape.Cube, cockpit, "CanopyGlowL", new Vector3(-0.8f, 2.54f, 0.62f),
                new Vector3(0.52f, 0.012f, 0.02f), gold);
            Primitive(Shape.Cube, cockpit, "CanopyGlowR", new Vector3(0.8f, 2.54f, 0.62f),
                new Vector3(0.52f, 0.012f, 0.02f), gold);

            // 侧扶手
            for (int side = -1; side <= 1; side += 2)
            {
                var rail = Primitive(Shape.Cylinder, cockpit, "Rail", new Vector3(side * 1.02f, 0.75f, 0.05f),
                    new Vector3(0.045f, 0.42f, 0.045f), trim);
                rail.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            }
        }

        enum Shape { Cube, Cylinder, Ring, Sphere }

        static GameObject Primitive(Shape shape, Transform parent, string name, Vector3 localPos,
            Vector3 localScale, Material material)
        {
            GameObject go;
            if (shape == Shape.Ring)
            {
                go = new GameObject(name);
                go.transform.SetParent(parent, false);
                var mf = go.AddComponent<MeshFilter>();
                var mr = go.AddComponent<MeshRenderer>();
                mf.sharedMesh = MeshFactory.CreateAnnulus(0.9f, 1f, 96, 3);
                mr.sharedMaterial = material;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
            else
            {
                var type = shape == Shape.Cylinder ? PrimitiveType.Cylinder
                    : shape == Shape.Sphere ? PrimitiveType.Sphere : PrimitiveType.Cube;
                go = GameObject.CreatePrimitive(type);
                go.name = name;
                go.transform.SetParent(parent, false);
                var collider = go.GetComponent<Collider>();
                if (collider != null) Object.Destroy(collider);
                go.GetComponent<MeshRenderer>().sharedMaterial = material;
            }
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            return go;
        }
    }
}
