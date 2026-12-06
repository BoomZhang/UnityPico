using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SolarWanderer
{
    /// <summary>
    /// 小行星带：约 3000 个 GPU 实例化岩石。按轨道角划分 24 个动态区块，
    /// 在渲染阶段进行视锥/像素阈值剔除，并按区块距离选择三档网格。
    /// </summary>
    public class AsteroidBelt : MonoBehaviour
    {
        const int Count = 3000;
        const int SectorCount = 24;
        const int BatchSize = 1023;
        const float UpdateInterval = 0.12f;

        struct Rock
        {
            public float aAU;
            public float angle0;
            public float y;
            public float size;
            public Quaternion rotation;
            public int variant;
            public int colorBand;
        }

        sealed class Sector
        {
            public readonly List<int> Rocks = new List<int>(Count / SectorCount + 32);
            public readonly List<Matrix4x4> Matrices = new List<Matrix4x4>(Count / SectorCount + 32);
            public readonly List<int> ColorBands = new List<int>(Count / SectorCount + 32);
            public Bounds Bounds;
            public float MaxSize;
        }

        Rock[] _rocks;
        readonly Sector[] _sectors = new Sector[SectorCount];
        const int ColorBands = 4;
        static readonly Color[] BandColors =
        {
            new Color(0.30f, 0.285f, 0.265f),
            new Color(0.38f, 0.35f, 0.31f),
            new Color(0.45f, 0.405f, 0.35f),
            new Color(0.52f, 0.49f, 0.44f)
        };
        readonly List<Matrix4x4>[,,] _drawLists = new List<Matrix4x4>[3, MeshFactory.AsteroidVariants, ColorBands];
        readonly Matrix4x4[] _batchMatrices = new Matrix4x4[BatchSize];
        readonly int[] _drawCounts = new int[3];
        readonly Material[] _bandMaterials = new Material[ColorBands];
        readonly Plane[] _frustumPlanes = new Plane[6];
        Material _material;
        float _timer;
        int _drawnBatches;
        Vector3 _originOffset;

        public int VisibleSectors { get; private set; }
        public int SubmittedInstances { get; private set; }
        public int DrawnBatches => _drawnBatches;
        public int LastLod0Count => _drawCounts[0];
        public int LastLod1Count => _drawCounts[1];
        public int LastLod2Count => _drawCounts[2];

        void Awake()
        {
            _rocks = new Rock[Count];
            for (int i = 0; i < SectorCount; i++) _sectors[i] = new Sector();
            for (int lod = 0; lod < 3; lod++)
                for (int variant = 0; variant < MeshFactory.AsteroidVariants; variant++)
                    for (int band = 0; band < ColorBands; band++)
                        _drawLists[lod, variant, band] = new List<Matrix4x4>(Count);

            var rng = new System.Random(20261109);
            for (int i = 0; i < Count; i++)
            {
                float a = 2.12f + (float)rng.NextDouble() * 1.2f;
                _rocks[i] = new Rock
                {
                    aAU = a,
                    angle0 = (float)(rng.NextDouble() * Mathf.PI * 2f),
                    y = (float)(rng.NextDouble() * 2.0 - 1.0) * 260f,
                    size = 2.2f + (float)rng.NextDouble() * 14f,
                    rotation = Quaternion.Euler(
                        (float)rng.NextDouble() * 360f,
                        (float)rng.NextDouble() * 360f,
                        (float)rng.NextDouble() * 360f),
                    variant = rng.Next(MeshFactory.AsteroidVariants),
                    colorBand = rng.Next(ColorBands)
                };
            }

            _material = SolarMaterials.CreateAsteroidMaterial();
            _material.enableInstancing = true;
            for (int band = 0; band < ColorBands; band++)
            {
                _bandMaterials[band] = new Material(_material) { enableInstancing = true };
                _bandMaterials[band].SetColor("_BaseColor", BandColors[band]);
            }
            RebuildInstances();
        }

        void Update()
        {
            _timer -= Time.unscaledDeltaTime;
            if (_timer <= 0f)
            {
                _timer = UpdateInterval;
                RebuildInstances();
            }

            DrawVisibleSectors();
        }

        /// <summary>浮动原点平移后立即使缓存的世界矩阵和包围盒失效。</summary>
        public void ShiftOrigin(Vector3 delta)
        {
            _originOffset += delta;
            foreach (var sector in _sectors)
            {
                for (int i = 0; i < sector.Matrices.Count; i++)
                {
                    var matrix = sector.Matrices[i];
                    matrix.m03 += delta.x;
                    matrix.m13 += delta.y;
                    matrix.m23 += delta.z;
                    sector.Matrices[i] = matrix;
                }
                if (sector.Matrices.Count > 0)
                {
                    var min = sector.Bounds.min + delta;
                    var max = sector.Bounds.max + delta;
                    sector.Bounds.SetMinMax(min, max);
                }
            }
        }

        void RebuildInstances()
        {
            var time = TimeService.Instance;
            if (time == null) return;
            double days = time.JulianDate - SolarSystemDatabase.J2000;

            for (int s = 0; s < SectorCount; s++)
            {
                _sectors[s].Rocks.Clear();
                _sectors[s].Matrices.Clear();
                _sectors[s].ColorBands.Clear();
            }

            for (int i = 0; i < Count; i++)
            {
                ref var rock = ref _rocks[i];
                float r = rock.aAU * ScaleService.AuToScene;
                float periodDays = Mathf.Pow(rock.aAU, 1.5f) * 365.25f;
                float angle = rock.angle0 + (float)(days / periodDays * Mathf.PI * 2.0);
                float wrapped = angle % (Mathf.PI * 2f);
                if (wrapped < 0f) wrapped += Mathf.PI * 2f;
                int sector = Mathf.Min(SectorCount - 1, (int)(wrapped / (Mathf.PI * 2f) * SectorCount));
                _sectors[sector].Rocks.Add(i);
            }

            for (int s = 0; s < SectorCount; s++)
            {
                var sector = _sectors[s];
                sector.MaxSize = 0f;
                Vector3 min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
                Vector3 max = new Vector3(float.MinValue, float.MinValue, float.MinValue);

                foreach (int i in sector.Rocks)
                {
                    ref var rock = ref _rocks[i];
                    float r = rock.aAU * ScaleService.AuToScene;
                    float periodDays = Mathf.Pow(rock.aAU, 1.5f) * 365.25f;
                    float angle = rock.angle0 + (float)(days / periodDays * Mathf.PI * 2.0);
                    var pos = new Vector3(Mathf.Cos(angle) * r, rock.y, Mathf.Sin(angle) * r) + _originOffset;
                    var matrix = Matrix4x4.TRS(pos, rock.rotation, Vector3.one * rock.size);
                    sector.Matrices.Add(matrix);
                    sector.ColorBands.Add(rock.colorBand);
                    sector.MaxSize = Mathf.Max(sector.MaxSize, rock.size);
                    min = Vector3.Min(min, pos - Vector3.one * rock.size);
                    max = Vector3.Max(max, pos + Vector3.one * rock.size);
                }

                if (sector.Matrices.Count > 0)
                {
                    sector.Bounds = new Bounds((min + max) * 0.5f, max - min);
                    // 覆盖旋转后的最大半径，避免包围盒随石头朝向变化而偏小。
                    sector.Bounds.Expand(sector.MaxSize * 0.75f);
                }
            }
        }

        void DrawVisibleSectors()
        {
            for (int lod = 0; lod < 3; lod++)
            {
                _drawCounts[lod] = 0;
                for (int variant = 0; variant < MeshFactory.AsteroidVariants; variant++)
                    for (int band = 0; band < ColorBands; band++)
                        _drawLists[lod, variant, band].Clear();
            }
            VisibleSectors = 0;
            SubmittedInstances = 0;
            _drawnBatches = 0;

            var cam = Camera.main != null ? Camera.main : PlayerRig.Camera;
            if (cam == null || Mathf.Abs(cam.transform.position.y) > 30000f) return;

            GeometryUtility.CalculateFrustumPlanes(cam, _frustumPlanes);
            Vector3 camPos = cam.transform.position;
            float halfTanFov = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float screenHeight = Mathf.Max(1, Screen.height);

            foreach (var sector in _sectors)
            {
                if (sector.Matrices.Count == 0 || !GeometryUtility.TestPlanesAABB(_frustumPlanes, sector.Bounds))
                    continue;

                VisibleSectors++;
                for (int i = 0; i < sector.Matrices.Count; i++)
                {
                    var matrix = sector.Matrices[i];
                    Vector3 position = matrix.GetColumn(3);
                    float distance = Vector3.Distance(camPos, position);
                    float size = matrix.GetColumn(0).magnitude;
                    float pixels = size * 2f * screenHeight / Mathf.Max(1f, distance * halfTanFov * 2f);
                    if (pixels < 0.75f) continue;

                    int lod = distance < 900f ? 0 : distance < 2600f ? 1 : 2;
                    int variant = _rocks[sector.Rocks[i]].variant;
                    int band = sector.ColorBands[i];
                    _drawLists[lod, variant, band].Add(matrix);
                    SubmittedInstances++;
                }
            }

            for (int lod = 0; lod < 3; lod++)
            for (int variant = 0; variant < MeshFactory.AsteroidVariants; variant++)
            for (int band = 0; band < ColorBands; band++)
            {
                var matrices = _drawLists[lod, variant, band];
                _drawCounts[lod] += matrices.Count;
                if (matrices.Count == 0) continue;
                int offset = 0;
                var mesh = MeshFactory.GetAsteroidVariant(lod, variant);
                var material = _bandMaterials[band];
                while (offset < matrices.Count)
                {
                    int batch = Mathf.Min(BatchSize, matrices.Count - offset);
                    matrices.CopyTo(offset, _batchMatrices, 0, batch);
                    Graphics.DrawMeshInstanced(mesh, 0, material, _batchMatrices, batch,
                        null, ShadowCastingMode.Off, false, gameObject.layer, null, LightProbeUsage.Off);
                    _drawnBatches++;
                    offset += batch;
                }
            }
        }
    }
}
