using System.Collections.Generic;
using UnityEngine;

namespace SolarWanderer
{
    public enum BodyType
    {
        Star,
        Planet,
        Moon,
        Dwarf
    }

    /// <summary>
    /// 天体静态数据。轨道根数取自 NASA/JPL J2000 平均根数（含每世纪变化率），
    /// 卫星使用圆轨道 + 真实周期近似。
    /// </summary>
    public class BodyDefinition
    {
        public string Id;
        public string NameCn;
        public string NameEn;
        public BodyType Type;
        public string ParentId;

        // 物理数据
        public double RadiusKm;
        public double MassKg;
        public double GravityMs2;
        public string Temperature;
        public string Atmosphere;
        public int MoonCount;
        public double RotationPeriodHours;   // 负值表示逆行
        public double AxialTiltDeg;

        // 行星轨道根数（J2000 历元，角度制）
        public double A;                     // 半长轴 AU
        public double E;                     // 偏心率
        public double InclinationDeg;
        public double NodeDeg;               // 升交点黄经 Ω
        public double PeriDeg;               // 近日点黄经 ϖ
        public double MeanLongDeg;           // 平黄经 L
        // 每儒略世纪变化率
        public double ARate, ERate, InclinationRate, NodeRate, PeriRate, MeanLongRate;
        public double OrbitalPeriodDays;

        // 卫星圆轨道
        public double MoonOrbitKm;
        public double MoonPhaseDeg;

        public string Intro;
        public string[] Facts;
        public Color Tint;
        public string TextureKey;
        public bool HasRings;
        public float VisualRadiusScaleOverride; // 0 = 使用比例系统默认值
        public float MinDetailDistance = 200f;
    }

    public static class SolarSystemDatabase
    {
        public const double AuMeters = 1.495978707e11;
        public const double J2000 = 2451545.0;

        static List<BodyDefinition> _all;

        public static List<BodyDefinition> All
        {
            get
            {
                if (_all == null) Build();
                return _all;
            }
        }

        public static BodyDefinition Get(string id)
        {
            foreach (var b in All)
                if (b.Id == id) return b;
            return null;
        }

        static BodyDefinition Planet(string id, string cn, string en, double radius, double mass, double gravity,
            string temp, string atmo, int moons, double rotHours, double tilt,
            double a, double e, double inc, double node, double peri, double L,
            double aRate, double eRate, double incRate, double nodeRate, double periRate, double LRate,
            double period, string texture, Color tint, string intro, params string[] facts)
        {
            return new BodyDefinition
            {
                Id = id, NameCn = cn, NameEn = en, Type = BodyType.Planet,
                RadiusKm = radius, MassKg = mass, GravityMs2 = gravity, Temperature = temp,
                Atmosphere = atmo, MoonCount = moons, RotationPeriodHours = rotHours, AxialTiltDeg = tilt,
                A = a, E = e, InclinationDeg = inc, NodeDeg = node, PeriDeg = peri, MeanLongDeg = L,
                ARate = aRate, ERate = eRate, InclinationRate = incRate, NodeRate = nodeRate,
                PeriRate = periRate, MeanLongRate = LRate, OrbitalPeriodDays = period,
                TextureKey = texture, Tint = tint, Intro = intro, Facts = facts
            };
        }

        static BodyDefinition Moon(string id, string cn, string en, string parent, double radius,
            double orbitKm, double period, double inc, double phase, string texture, Color tint,
            string intro, params string[] facts)
        {
            return new BodyDefinition
            {
                Id = id, NameCn = cn, NameEn = en, Type = BodyType.Moon, ParentId = parent,
                RadiusKm = radius, MoonOrbitKm = orbitKm, OrbitalPeriodDays = period,
                InclinationDeg = inc, MoonPhaseDeg = phase,
                RotationPeriodHours = period * 24.0, AxialTiltDeg = 0,
                TextureKey = texture, Tint = tint, Intro = intro, Facts = facts,
                Temperature = "—", Atmosphere = "无", MoonCount = 0,
                MinDetailDistance = 40f
            };
        }

        static void Build()
        {
            _all = new List<BodyDefinition>();

            _all.Add(new BodyDefinition
            {
                Id = "sun", NameCn = "太阳", NameEn = "Sun", Type = BodyType.Star,
                RadiusKm = 696340, MassKg = 1.989e30, GravityMs2 = 274,
                Temperature = "5,500°C（表面）", Atmosphere = "氢 74%、氦 24%",
                RotationPeriodHours = 609.12, AxialTiltDeg = 7.25, MoonCount = 8,
                TextureKey = "sun", Tint = new Color(1f, 0.72f, 0.32f),
                MinDetailDistance = 300f,
                Intro = "太阳系的绝对中心，一颗已燃烧 46 亿年的 G 型主序星。",
                Facts = new[]
                {
                    "太阳占太阳系总质量的 99.86%，每秒把约 6 亿吨氢聚变为氦。",
                    "日面温度约 5,500°C，而日冕反而高达百万度——这个谜题至今没有完全解开。",
                    "阳光需要 8 分 20 秒才能抵达地球，你现在看到的太阳是过去的太阳。",
                    "太阳每约 11 年经历一次活动周期，黑子数量随之增减。"
                }
            });

            _all.Add(Planet("mercury", "水星", "Mercury", 2439.7, 3.3011e23, 3.7,
                "-173～427°C", "几乎无大气（微量氧、钠、氢）", 0, 1407.6, 0.034,
                0.38709927, 0.20563593, 7.00497902, 48.33076593, 77.45779628, 252.25032350,
                0.00000037, 0.00001906, -0.00594749, -0.12534081, 0.16047689, 149472.67411175,
                87.9691, "mercury", new Color(0.62f, 0.6f, 0.57f),
                "离太阳最近、也是太阳系中昼夜温差最大的行星。",
                "水星表面布满环形山，外观与月球非常相似，但它的铁核占了半径的四分之三。",
                "水星上的一天（太阳日）长达 176 个地球日，比它的一年还长。",
                "由于几乎没有大气保温，白天可达 427°C，夜晚骤降到 -173°C。",
                "水星轨道偏心率为 0.206，是八大行星中最“椭圆”的一个。"));

            _all.Add(Planet("venus", "金星", "Venus", 6051.8, 4.8675e24, 8.87,
                "464°C（表面）", "二氧化碳 96.5%、氮 3.5%，硫酸云层", 0, -5832.5, 177.36,
                0.72333566, 0.00677672, 3.39467605, 76.67984255, 131.60246718, 181.97909950,
                0.00000390, -0.00004107, -0.00078890, -0.27769418, 0.00268329, 58517.81538729,
                224.701, "venus", new Color(0.96f, 0.88f, 0.68f),
                "被厚重硫酸云包裹的“地狱孪生行星”，太阳系最热的行星。",
                "金星表面温度约 464°C，比水星更热，这是失控温室效应造成的。",
                "金星自转方向与其他行星相反，且自转一圈比公转一圈还慢。",
                "金星云顶的风速可达 360 km/h，约 4 天就绕行星一圈。",
                "它是夜空中除月球外最亮的天体，被称为“启明星”或“长庚星”。"));

            _all.Add(Planet("earth", "地球", "Earth", 6371.0, 5.9724e24, 9.807,
                "15°C（平均）", "氮 78%、氧 21%、氩 0.9%", 1, 23.9345, 23.44,
                1.00000261, 0.01671123, -0.00001531, 0.0, 102.93768193, 100.46457166,
                0.00000562, -0.00004392, -0.01294668, 0.0, 0.32327364, 35999.37244981,
                365.256, "earth", new Color(0.35f, 0.55f, 1f),
                "目前唯一已知存在生命的星球，也是我们旅程的起点。",
                "地球是目前唯一已知存在生命的星球，液态水覆盖了约 71% 的表面。",
                "地球磁场偏转太阳风，保护大气层不被逐渐剥离。",
                "月球的潮汐作用稳定了地球自转轴，让气候在漫长年代里保持相对稳定。",
                "地球并不是正球体，赤道半径比极半径长约 21 km。"));

            _all.Add(Moon("moon", "月球", "Moon", "earth", 1737.4, 384400, 27.3217, 5.145, 40,
                "moon", new Color(0.82f, 0.82f, 0.8f),
                "地球唯一的天然卫星，人类唯一踏足过的地外天体。",
                "月球被地球潮汐锁定，永远以同一面朝向地球。",
                "月海是远古熔岩填充的巨大盆地，并不是真正的海。",
                "阿波罗 11 号于 1969 年首次载人登月，共 12 人踏上过月面。"));

            _all.Add(Planet("mars", "火星", "Mars", 3389.5, 6.4171e23, 3.721,
                "-63°C（平均）", "二氧化碳 95%、氮 2.8%、氩 2%", 2, 24.6229, 25.19,
                1.52371034, 0.09339410, 1.84969142, 49.55953891, -23.94362959, -4.55343205,
                0.00001847, -0.00007882, -0.00813131, -0.29257343, 0.44441088, 19140.30268499,
                686.980, "mars", new Color(0.86f, 0.47f, 0.3f),
                "铁锈色的红色行星，拥有太阳系最高的火山与最长的峡谷。",
                "奥林帕斯山高约 22 km，是太阳系已知最高的火山，接近珠峰的三倍。",
                "水手谷长 4,000 km、深达 7 km，若放在地球上会横跨整个美国。",
                "火星极冠由水冰和干冰组成，会随季节消长。",
                "火星的两颗卫星火卫一、火卫二可能是被捕获的小行星。"));

            _all.Add(Moon("phobos", "火卫一", "Phobos", "mars", 11.27, 9377, 0.31891, 1.08, 120,
                "moon", new Color(0.55f, 0.5f, 0.45f),
                "火星最大的卫星，形状不规则，正缓慢向火星坠落。",
                "火卫一每 100 年靠近火星约 1.8 m，预计数千万年后解体或撞上火星。"));
            _all.Add(Moon("deimos", "火卫二", "Deimos", "mars", 6.2, 23460, 1.26244, 1.79, 220,
                "moon", new Color(0.58f, 0.53f, 0.48f),
                "火星较小的一颗卫星，表面覆盖着厚厚的尘埃。",
                "火卫二是太阳系中最小的已知卫星之一。"));

            _all.Add(Planet("jupiter", "木星", "Jupiter", 69911, 1.8982e27, 24.79,
                "-108°C（云顶）", "氢 90%、氦 10%（含甲烷、氨）", 95, 9.925, 3.13,
                5.20288700, 0.04838624, 1.30439695, 100.47390909, 14.72847983, 34.39644051,
                -0.00011607, -0.00013253, -0.00183714, 0.20469106, 0.21252668, 3034.74612775,
                4332.589, "jupiter", new Color(0.93f, 0.82f, 0.66f),
                "太阳系最大的行星，一场刮了数百年的风暴正等着你。",
                "木星质量是其他所有行星总和的 2.5 倍，却只有太阳的千分之一。",
                "大红斑是一场持续了至少 350 年的巨型风暴，宽度可以塞下整个地球。",
                "木星拥有太阳系最强的行星磁场，其磁层比太阳直径还大。",
                "伽利略在 1610 年发现的四颗大卫星，是首批被发现的木星卫星。"));

            _all.Add(Moon("io", "木卫一", "Io", "jupiter", 1821.6, 421700, 1.769138, 0.05, 20,
                "moon", new Color(0.95f, 0.85f, 0.45f),
                "太阳系火山活动最剧烈的天体，表面被硫磺覆盖。",
                "木卫一有 400 多座活火山，喷发羽流可高达 500 km。",
                "潮汐加热来自木星与邻近卫星的引力拉扯，使它内部持续熔融。"));
            _all.Add(Moon("europa", "木卫二", "Europa", "jupiter", 1560.8, 671034, 3.551181, 0.47, 80,
                "moon", new Color(0.9f, 0.93f, 0.98f),
                "冰壳之下可能藏着比地球海洋更深的水，是寻找地外生命的首选目标。",
                "木卫二表面覆盖着纵横交错的裂纹，冰壳厚度可能只有 15–25 km。",
                "哈勃望远镜曾在木卫二表面探测到水蒸气羽流。"));
            _all.Add(Moon("ganymede", "木卫三", "Ganymede", "jupiter", 2634.1, 1070412, 7.154553, 0.2, 150,
                "moon", new Color(0.68f, 0.66f, 0.62f),
                "太阳系最大的卫星，比水星还大，并且拥有自己的磁场。",
                "木卫三是目前已知唯一拥有自身磁场的卫星。",
                "它的地下可能存在咸水海洋，被厚厚冰层覆盖。"));
            _all.Add(Moon("callisto", "木卫四", "Callisto", "jupiter", 2410.3, 1882709, 16.689018, 0.28, 260,
                "moon", new Color(0.5f, 0.47f, 0.43f),
                "太阳系撞击坑最密集的天体，表面几乎保留了 40 亿年前的面貌。",
                "木卫四远离木星强辐射带，被视为未来载人基地的候选地。",
                "它的轨道在伽利略卫星中最外侧，公转一圈约 16.7 天。"));

            _all.Add(Planet("saturn", "土星", "Saturn", 58232, 5.6834e26, 10.44,
                "-139°C（云顶）", "氢 96%、氦 3%（含甲烷）", 274, 10.656, 26.73,
                9.53667594, 0.05386179, 2.48599187, 113.66242448, 92.59887831, 49.95424423,
                -0.00125060, -0.00050991, 0.00193609, -0.28867794, -0.41897216, 1222.49362201,
                10759.22, "saturn", new Color(0.94f, 0.86f, 0.66f),
                "拥有太阳系最壮观光环的气态巨行星。",
                "土星环主要由冰粒与岩石碎屑组成，厚度平均只有约 10–100 m。",
                "土星的平均密度小于水，如果有足够大的海洋，它能浮在水面上。",
                "北极存在一个稳定的六边形风暴，边长约 14,500 km。",
                "截至 2025 年，土星已确认 274 颗卫星，是卫星最多的行星。"));

            _all.Add(Moon("titan", "土卫六", "Titan", "saturn", 2574.7, 1221870, 15.945, 0.35, 60,
                "moon", new Color(0.92f, 0.66f, 0.36f),
                "太阳系唯一拥有浓密大气的卫星，湖里流淌的是液态甲烷。",
                "土卫六是太阳系中唯一拥有浓密大气层的卫星，气压比地球还高。",
                "它的地表有液态甲烷和乙烷组成的河流、湖泊与海。",
                "惠更斯号于 2005 年成功降落在土卫六表面。"));

            _all.Add(Planet("uranus", "天王星", "Uranus", 25362, 8.6810e25, 8.69,
                "-197°C（云顶）", "氢 83%、氦 15%、甲烷 2%", 28, -17.24, 97.77,
                19.18916464, 0.04725744, 0.77263783, 74.01692503, 170.95427630, 313.23810451,
                -0.00196176, -0.00004397, -0.00242939, 0.04240589, 0.40805281, 428.48202785,
                30688.5, "uranus", new Color(0.58f, 0.9f, 0.95f),
                "侧躺着自转的冰巨星，被甲烷染成青色。",
                "天王星自转轴倾角约 98°，几乎躺在轨道面上“滚”着公转。",
                "它是最早用望远镜发现的行星，由威廉·赫歇尔于 1781 年发现。",
                "天王星拥有 13 道细暗的环，直到 1977 年才被发现。"));

            _all.Add(Moon("titania", "天卫三", "Titania", "uranus", 788.4, 435910, 8.705872, 0.34, 30,
                "moon", new Color(0.8f, 0.8f, 0.82f),
                "天王星最大的卫星，表面有巨大的峡谷系统。",
                "天卫三的峡谷可能由内部膨胀导致冰壳破裂形成。"));
            _all.Add(Moon("oberon", "天卫四", "Oberon", "uranus", 761.4, 583520, 13.463234, 0.06, 200,
                "moon", new Color(0.62f, 0.6f, 0.58f),
                "天王星最外侧的大卫星，表面古老且布满撞击坑。",
                "天卫四的暗色物质可能来自陨石撞击或内部渗出。"));

            _all.Add(Planet("neptune", "海王星", "Neptune", 24622, 1.02413e26, 11.15,
                "-201°C（云顶）", "氢 80%、氦 19%、甲烷 1%", 16, 16.11, 28.32,
                30.06992276, 0.00859048, 1.77004347, 131.78422574, 44.96476227, -55.12002969,
                0.00026291, 0.00005105, 0.00035372, -0.00508664, -0.32241464, 218.45945325,
                60195, "neptune", new Color(0.32f, 0.48f, 0.96f),
                "最遥远的行星，深蓝的云层下藏着太阳系最猛烈的风。",
                "海王星的风速可达 2,100 km/h，是太阳系中最快的风。",
                "它是通过数学计算预测位置后才被观测到的行星。",
                "海王星的大暗斑曾是一个地球大小的风暴，后来消失又出现。",
                "海王星的一年相当于 164.8 个地球年。"));

            _all.Add(Moon("triton", "海卫一", "Triton", "neptune", 1353.4, 354759, 5.876854, 156.885, 330,
                "moon", new Color(0.86f, 0.82f, 0.8f),
                "逆行公转的冰质卫星，可能是被海王星捕获的柯伊伯带天体。",
                "海卫一是太阳系中唯一一颗大型逆行卫星。",
                "它表面有氮气间歇泉，喷出的羽流高达 8 km。"));

            _all.Add(Planet("pluto", "冥王星", "Pluto", 1188.3, 1.303e22, 0.62,
                "-229°C（平均）", "氮、甲烷、一氧化碳稀薄大气", 5, -153.29, 122.53,
                39.48211675, 0.24882730, 17.14001206, 110.30393684, 224.06891629, 238.92903833,
                -0.00031596, 0.00005170, 0.00004818, -0.01183482, -0.04062942, 145.20780515,
                90560, "moon", new Color(0.78f, 0.7f, 0.62f),
                "曾经的第九大行星，如今是柯伊伯带最著名的矮行星。",
                "新视野号在 2015 年飞掠冥王星，发现了心形的“汤博区”氮冰平原。",
                "冥王星与它的卫星卡戎互相潮汐锁定，像一对双星系统。",
                "冥王星的一年长达 248 个地球年，自转方向与大多数行星相反。"));

            // 冥王星类型修正
            Get("pluto").Type = BodyType.Dwarf;
            Get("saturn").HasRings = true;
        }
    }
}
