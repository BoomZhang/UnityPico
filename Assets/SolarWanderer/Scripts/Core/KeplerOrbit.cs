using System;
using UnityEngine;

namespace SolarWanderer
{
    public struct Vec3d
    {
        public double x, y, z;
        public Vec3d(double x, double y, double z) { this.x = x; this.y = y; this.z = z; }
        public double Magnitude => Math.Sqrt(x * x + y * y + z * z);
        public static Vec3d operator +(Vec3d a, Vec3d b) => new Vec3d(a.x + b.x, a.y + b.y, a.z + b.z);
    }

    /// <summary>
    /// 解析开普勒轨道求解器（J2000 平均根数 + 每世纪变化率）。
    /// 黄道坐标：x 指向春分点，y 沿黄道 90°，z 指向黄道北极。
    /// </summary>
    public static class KeplerOrbit
    {
        const double Deg2Rad = Math.PI / 180.0;
        const double AuKm = 1.495978707e8;

        public static Vec3d PlanetPositionAU(BodyDefinition b, double jd)
        {
            double T = (jd - SolarSystemDatabase.J2000) / 36525.0;
            double a = b.A + b.ARate * T;
            double e = b.E + b.ERate * T;
            double i = (b.InclinationDeg + b.InclinationRate * T) * Deg2Rad;
            double node = (b.NodeDeg + b.NodeRate * T) * Deg2Rad;
            double peri = (b.PeriDeg + b.PeriRate * T) * Deg2Rad;
            double L = (b.MeanLongDeg + b.MeanLongRate * T) * Deg2Rad;

            double M = WrapPi(L - peri);
            double E = SolveKepler(M, e);
            double xv = a * (Math.Cos(E) - e);
            double yv = a * Math.Sqrt(1.0 - e * e) * Math.Sin(E);

            return OrbitalPlaneToEcliptic(xv, yv, peri - node, i, node);
        }

        public static Vec3d MoonPositionAU(BodyDefinition b, double jd)
        {
            double days = jd - SolarSystemDatabase.J2000;
            double retro = b.InclinationDeg > 90.0 ? -1.0 : 1.0;
            double angle = (b.MoonPhaseDeg * Deg2Rad) + retro * (2.0 * Math.PI * days / b.OrbitalPeriodDays);
            double d = b.MoonOrbitKm / AuKm;
            double i = b.InclinationDeg * Deg2Rad;
            // 简单圆轨道，倾角绕 X 轴旋转
            double x = d * Math.Cos(angle);
            double y = d * Math.Sin(angle) * Math.Cos(i);
            double z = d * Math.Sin(angle) * Math.Sin(i);
            return new Vec3d(x, y, z);
        }

        public static Vector3 MoonOffsetScene(BodyDefinition b, double jd)
        {
            double days = jd - SolarSystemDatabase.J2000;
            double retro = b.InclinationDeg > 90.0 ? -1.0 : 1.0;
            double angle = (b.MoonPhaseDeg * Deg2Rad) + retro * (2.0 * Math.PI * days / b.OrbitalPeriodDays);
            double d = b.MoonOrbitKm * ScaleService.KmToScene * ScaleService.MoonOrbitScale;
            double i = b.InclinationDeg * Deg2Rad;
            double x = d * Math.Cos(angle);
            double y = d * Math.Sin(angle) * Math.Cos(i);
            double z = d * Math.Sin(angle) * Math.Sin(i);
            return new Vector3((float)x, (float)z, (float)y);
        }

        public static Vector3[] OrbitPointsAU(BodyDefinition b, int samples)
        {
            var pts = new Vector3[samples + 1];
            double T = (SolarSystemDatabase.J2000 - SolarSystemDatabase.J2000) / 36525.0;
            double a = b.A + b.ARate * T;
            double e = b.E + b.ERate * T;
            double i = (b.InclinationDeg + b.InclinationRate * T) * Deg2Rad;
            double node = (b.NodeDeg + b.NodeRate * T) * Deg2Rad;
            double peri = (b.PeriDeg + b.PeriRate * T) * Deg2Rad;

            for (int s = 0; s <= samples; s++)
            {
                double M = 2.0 * Math.PI * s / samples;
                double E = SolveKepler(WrapPi(M), e);
                double xv = a * (Math.Cos(E) - e);
                double yv = a * Math.Sqrt(1.0 - e * e) * Math.Sin(E);
                var p = OrbitalPlaneToEcliptic(xv, yv, peri - node, i, node);
                pts[s] = new Vector3((float)p.x, (float)p.z, (float)p.y);
            }
            return pts;
        }

        public static Vector3[] MoonOrbitPointsScene(BodyDefinition b, int samples)
        {
            var pts = new Vector3[samples + 1];
            double retro = b.InclinationDeg > 90.0 ? -1.0 : 1.0;
            double d = b.MoonOrbitKm / AuKm * 2000.0 * ScaleService.MoonOrbitScale;
            double i = b.InclinationDeg * Deg2Rad;
            for (int s = 0; s <= samples; s++)
            {
                double angle = retro * 2.0 * Math.PI * s / samples;
                double x = d * Math.Cos(angle);
                double y = d * Math.Sin(angle) * Math.Cos(i);
                double z = d * Math.Sin(angle) * Math.Sin(i);
                pts[s] = new Vector3((float)x, (float)z, (float)y);
            }
            return pts;
        }

        static Vec3d OrbitalPlaneToEcliptic(double xv, double yv, double w, double i, double node)
        {
            double cosw = Math.Cos(w), sinw = Math.Sin(w);
            double cosi = Math.Cos(i), sini = Math.Sin(i);
            double cosn = Math.Cos(node), sinn = Math.Sin(node);

            double x = xv * (cosw * cosn - sinw * sinn * cosi) - yv * (sinw * cosn + cosw * sinn * cosi);
            double y = xv * (cosw * sinn + sinw * cosn * cosi) + yv * (cosw * cosn * cosi - sinw * sinn);
            double z = xv * (sinw * sini) + yv * (cosw * sini);
            return new Vec3d(x, y, z);
        }

        public static double SolveKepler(double M, double e)
        {
            double E = M + e * Math.Sin(M);
            for (int k = 0; k < 10; k++)
            {
                double d = (E - e * Math.Sin(E) - M) / (1.0 - e * Math.Cos(E));
                E -= d;
                if (Math.Abs(d) < 1e-10) break;
            }
            return E;
        }

        static double WrapPi(double a)
        {
            while (a > Math.PI) a -= 2.0 * Math.PI;
            while (a < -Math.PI) a += 2.0 * Math.PI;
            return a;
        }
    }
}
