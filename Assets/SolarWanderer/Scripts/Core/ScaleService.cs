using System;
using UnityEngine;

namespace SolarWanderer
{
    public enum ScaleMode
    {
        Exploration,
        Real
    }

    /// <summary>
    /// 三套比例的简化版：探索比例（默认）与真实比例。
    /// 距离统一 1 AU = 2000 m；探索比例下天体半径 ×100（太阳 ×10），卫星轨道 ×100。
    /// </summary>
    public static class ScaleService
    {
        public const float AuToScene = 2000f;
        public const double KmToScene = 1.337e-5; // 1000 m / AU_m * 2000 m
        public const double AuKm = 1.495978707e8;

        public static ScaleMode Mode { get; private set; } = ScaleMode.Exploration;
        public static event Action Changed;

        public static string Label => Mode == ScaleMode.Exploration ? "探索比例" : "真实比例";

        public static void SetMode(ScaleMode mode)
        {
            if (Mode == mode) return;
            Mode = mode;
            Changed?.Invoke();
        }

        public static void ToggleMode()
        {
            SetMode(Mode == ScaleMode.Exploration ? ScaleMode.Real : ScaleMode.Exploration);
        }

        public static float RadiusScaleFor(BodyDefinition b)
        {
            if (b.VisualRadiusScaleOverride > 0f) return b.VisualRadiusScaleOverride;
            if (Mode == ScaleMode.Real) return 1f;
            return b.Type == BodyType.Star ? 10f : 100f;
        }

        public static float MoonOrbitScale => Mode == ScaleMode.Exploration ? 100f : 1f;

        public static float VisualRadius(BodyDefinition b)
        {
            return (float)(b.RadiusKm * KmToScene * RadiusScaleFor(b));
        }

        public static float MoonOrbitRadiusScene(BodyDefinition b)
        {
            return (float)(b.MoonOrbitKm * KmToScene * MoonOrbitScale);
        }

        public static Vector3 AuPositionToScene(Vec3d au)
        {
            return new Vector3((float)(au.x * AuToScene), (float)(au.z * AuToScene), (float)(au.y * AuToScene));
        }

        public static Vector3 AuVecToScene(Vec3d au)
        {
            return new Vector3((float)au.x, (float)au.z, (float)au.y) * AuToScene;
        }

        public static double SceneToAu(float meters) => meters / AuToScene;
    }
}
