using UnityEngine;
using UnityEngine.Rendering;

namespace SolarWanderer
{
    /// <summary>小行星带：约 3000 个 GPU 实例化岩石，位于火星与木星之间。</summary>
    public class AsteroidBelt : MonoBehaviour
    {
        const int Count = 3000;
        const int BatchSize = 1023;

        struct Rock
        {
            public float aAU;
            public float angle0;
            public float y;
            public float size;
            public Quaternion rotation;
        }

        Rock[] _rocks;
        Matrix4x4[] _matrices;
        Material _material;
        Vector3[] _positions;
        float _timer;

        void Awake()
        {
            _rocks = new Rock[Count];
            _matrices = new Matrix4x4[Count];
            _positions = new Vector3[Count];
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
                        (float)rng.NextDouble() * 360f)
                };
            }

            _material = SolarMaterials.CreateAsteroidMaterial();
            _material.enableInstancing = true;
        }

        void Update()
        {
            var cam = Camera.main;
            if (cam != null && Mathf.Abs(cam.transform.position.y) > 30000f) return;

            _timer -= Time.deltaTime;
            if (_timer > 0f) return;
            _timer = 0.12f;

            var time = TimeService.Instance;
            if (time == null) return;
            double days = time.JulianDate - SolarSystemDatabase.J2000;

            for (int i = 0; i < Count; i++)
            {
                ref var rock = ref _rocks[i];
                float r = rock.aAU * ScaleService.AuToScene;
                float periodDays = Mathf.Pow(rock.aAU, 1.5f) * 365.25f;
                float angle = rock.angle0 + (float)(days / periodDays * Mathf.PI * 2.0);
                Vector3 pos = new Vector3(Mathf.Cos(angle) * r, rock.y, Mathf.Sin(angle) * r);
                _positions[i] = pos;
                _matrices[i] = Matrix4x4.TRS(pos, rock.rotation, Vector3.one * rock.size);
            }

            int drawn = 0;
            while (drawn < Count)
            {
                int batch = Mathf.Min(BatchSize, Count - drawn);
                Graphics.DrawMeshInstanced(MeshFactory.AsteroidMesh, 0, _material, _matrices, batch,
                    null, ShadowCastingMode.Off, false, gameObject.layer, null, LightProbeUsage.Off);
                drawn += batch;
            }
        }
    }
}
