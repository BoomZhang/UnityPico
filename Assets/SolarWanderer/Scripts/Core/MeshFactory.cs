using System.Collections.Generic;
using UnityEngine;

namespace SolarWanderer
{
    public static class MeshFactory
    {
        static Mesh _unitSphereHigh, _unitSphereMid, _unitSphereLow, _unitSphereTiny, _unitSphereBillboard, _quad;
        static readonly int[] SphereLonSegments = { 192, 128, 72, 36, 16 };
        static readonly int[] SphereLatSegments = { 96, 64, 36, 18, 8 };

        // L0 High / L1 Mid / L2 Low / L3 Tiny / L4 Billboard
        public static Mesh UnitSphereHigh => _unitSphereHigh ??= CreateSphere(192, 96);
        public static Mesh UnitSphereMid => _unitSphereMid ??= CreateSphere(128, 64);
        public static Mesh UnitSphereLow => _unitSphereLow ??= CreateSphere(72, 36);
        public static Mesh UnitSphereTiny => _unitSphereTiny ??= CreateSphere(36, 18);
        public static Mesh UnitSphereBillboard => _unitSphereBillboard ??= CreateSphere(16, 8);
        public static Mesh Quad => _quad ??= CreateQuad();
        public static int SurfaceLodCount => SphereLonSegments.Length;

        public static Mesh GetSphereLod(int lod)
        {
            switch (Mathf.Clamp(lod, 0, SphereLonSegments.Length - 1))
            {
                case 0: return UnitSphereHigh;
                case 1: return UnitSphereMid;
                case 2: return UnitSphereLow;
                case 3: return UnitSphereTiny;
                default: return UnitSphereBillboard;
            }
        }

        static Mesh _phobosHigh, _deimosHigh;

        public static Mesh GetSmallBodySphereLod(string id, int lod)
        {
            if (lod != 0 || (id != "phobos" && id != "deimos")) return GetSphereLod(lod);
            if (id == "phobos")
            {
                if (_phobosHigh == null)
                {
                    _phobosHigh = CreateIrregularSphere(192, 96, 41, 0.19f);
                    _phobosHigh.name = "Phobos_High_Irregular";
                }
                return _phobosHigh;
            }
            if (_deimosHigh == null)
            {
                _deimosHigh = CreateIrregularSphere(192, 96, 73, 0.11f);
                _deimosHigh.name = "Deimos_High_Irregular";
            }
            return _deimosHigh;
        }

        static Mesh CreateIrregularSphere(int lon, int lat, int seed, float amplitude)
        {
            var mesh = CreateSphere(lon, lat);
            var vertices = mesh.vertices;
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 v = vertices[i];
                float n1 = Mathf.PerlinNoise(v.x * 2.1f + seed, v.y * 2.3f + v.z * 1.7f);
                float n2 = Mathf.PerlinNoise(v.z * 5.4f + seed * 0.37f, v.x * 4.8f + v.y * 4.1f);
                float scale = 1f + (n1 - 0.5f) * amplitude + (n2 - 0.5f) * amplitude * 0.35f;
                // 轻微三轴拉伸，避免只是“带噪点的正球”。
                v = Vector3.Scale(v * scale, new Vector3(1.12f, 0.88f, 0.96f));
                vertices[i] = v;
            }
            mesh.vertices = vertices;
            mesh.RecalculateNormals();
            var normals = mesh.normals;
            var uvs = mesh.uv;
            var tangents = new Vector4[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                float longitude = uvs[i].x * Mathf.PI * 2f;
                Vector3 tangent = new Vector3(-Mathf.Sin(longitude), 0f, Mathf.Cos(longitude));
                tangent = Vector3.ProjectOnPlane(tangent, normals[i]).normalized;
                tangents[i] = new Vector4(tangent.x, tangent.y, tangent.z, 1f);
            }
            mesh.tangents = tangents;
            mesh.RecalculateBounds();
            return mesh;
        }

        public static int TriangleCountForLod(int lod)
        {
            int clamped = Mathf.Clamp(lod, 0, SphereLonSegments.Length - 1);
            return SphereLonSegments[clamped] * SphereLatSegments[clamped] * 2;
        }

        public static Mesh CreateSphere(int lonSegments, int latSegments)
        {
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tangents = new List<Vector4>();
            var tris = new List<int>();

            for (int lat = 0; lat <= latSegments; lat++)
            {
                float v = (float)lat / latSegments;
                float phi = v * Mathf.PI;
                float sinPhi = Mathf.Sin(phi);
                float cosPhi = Mathf.Cos(phi);
                for (int lon = 0; lon <= lonSegments; lon++)
                {
                    float u = (float)lon / lonSegments;
                    float theta = u * Mathf.PI * 2f;
                    float sinT = Mathf.Sin(theta);
                    float cosT = Mathf.Cos(theta);
                    Vector3 p = new Vector3(sinPhi * cosT, cosPhi, sinPhi * sinT);
                    verts.Add(p);
                    normals.Add(p);
                    uvs.Add(new Vector2(u, 1f - v));
                    Vector4 tangent = new Vector4(-sinT, 0f, cosT, 1f);
                    if (tangent.sqrMagnitude < 0.0001f) tangent = new Vector4(1f, 0f, 0f, 1f);
                    tangents.Add(tangent.normalized);
                }
            }

            int stride = lonSegments + 1;
            for (int lat = 0; lat < latSegments; lat++)
            {
                for (int lon = 0; lon < lonSegments; lon++)
                {
                    int a = lat * stride + lon;
                    int b = a + stride;
                    int c = b + 1;
                    int d = a + 1;
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(a); tris.Add(d); tris.Add(c);
                }
            }

            var mesh = new Mesh { name = "SolarSphere" };
            mesh.indexFormat = verts.Count > 65000
                ? UnityEngine.Rendering.IndexFormat.UInt32
                : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTangents(tangents);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        static Mesh CreateQuad()
        {
            var mesh = new Mesh { name = "SolarQuad" };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f),
                new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f)
            };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            mesh.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateBounds();
            return mesh;
        }

        static Mesh[] _saturnRings;
        static readonly int[] RingSegments = { 320, 160, 96 };

        public static Mesh GetSaturnRing(int lod)
        {
            int index = Mathf.Clamp(lod, 0, RingSegments.Length - 1);
            _saturnRings ??= new Mesh[RingSegments.Length];
            if (_saturnRings[index] == null)
            {
                var mesh = CreateAnnulus(1.28f, 2.42f, RingSegments[index], 1);
                mesh.name = "SaturnRing_LOD" + index;
                _saturnRings[index] = mesh;
            }
            return _saturnRings[index];
        }

        /// <summary>土星环：环形网格，UV.x 为半径方向。</summary>
        public static Mesh CreateAnnulus(float inner, float outer, int segments, int radialSteps)
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var normals = new List<Vector3>();
            var tris = new List<int>();

            for (int r = 0; r <= radialSteps; r++)
            {
                float t = (float)r / radialSteps;
                float radius = Mathf.Lerp(inner, outer, t);
                for (int s = 0; s <= segments; s++)
                {
                    float a = (float)s / segments * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
                    normals.Add(Vector3.up);
                    uvs.Add(new Vector2(t, (float)s / segments));
                }
            }

            int stride = segments + 1;
            for (int r = 0; r < radialSteps; r++)
            {
                for (int s = 0; s < segments; s++)
                {
                    int a = r * stride + s;
                    int b = a + stride;
                    int c = b + 1;
                    int d = a + 1;
                    tris.Add(a); tris.Add(b); tris.Add(c);
                    tris.Add(a); tris.Add(c); tris.Add(d);
                }
            }

            var mesh = new Mesh { name = "SolarRing" };
            mesh.indexFormat = verts.Count > 65000
                ? UnityEngine.Rendering.IndexFormat.UInt32
                : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        static Mesh[] _asteroidLods;

        // Near 320 faces / Mid 80 faces / Far 20 faces（二十面体细分 2/1/0）。
        public static Mesh GetAsteroidLod(int lod) => GetAsteroidVariant(lod, 0);

        public static Mesh GetAsteroidVariant(int lod, int variant)
        {
            int index = Mathf.Clamp(lod, 0, 2);
            variant = Mathf.Clamp(variant, 0, AsteroidVariants - 1);
            _asteroidLods ??= new Mesh[3 * AsteroidVariants];
            int key = index * AsteroidVariants + variant;
            if (_asteroidLods[key] == null)
            {
                var mesh = CreateAsteroid(1234 + index * 17 + variant * 101, 2 - index);
                mesh.name = $"Asteroid_LOD{index}_V{variant}";
                _asteroidLods[key] = mesh;
            }
            return _asteroidLods[key];
        }

        public const int AsteroidVariants = 3;

        public static Mesh AsteroidMesh => GetAsteroidLod(0);

        public static Mesh CreateAsteroid(int seed) => CreateAsteroid(seed, 2);

        public static Mesh CreateAsteroid(int seed, int subdivisions)
        {
            var rng = new System.Random(seed);
            // 二十面体
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            var baseVerts = new List<Vector3>
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1)
            };
            int[] baseTris =
            {
                0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11,
                1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9,
                4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1
            };

            var verts = new List<Vector3>();
            var tris = new List<int>();
            var midpointCache = new Dictionary<long, int>();
            subdivisions = Mathf.Clamp(subdivisions, 0, 2);

            for (int i = 0; i < baseVerts.Count; i++) verts.Add(baseVerts[i].normalized);

            int GetMid(int a, int b)
            {
                long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                if (midpointCache.TryGetValue(key, out int idx)) return idx;
                verts.Add(((verts[a] + verts[b]) * 0.5f).normalized);
                idx = verts.Count - 1;
                midpointCache[key] = idx;
                return idx;
            }

            var faces = new List<int>(baseTris);
            for (int level = 0; level < subdivisions; level++)
            {
                var next = new List<int>(faces.Count * 4);
                for (int i = 0; i < faces.Count; i += 3)
                {
                    int a = faces[i], b = faces[i + 1], c = faces[i + 2];
                    int ab = GetMid(a, b), bc = GetMid(b, c), ca = GetMid(c, a);
                    next.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                faces = next;
            }

            // 形变
            var finalVerts = new Vector3[verts.Count];
            for (int i = 0; i < verts.Count; i++)
            {
                Vector3 v = verts[i];
                float n = Mathf.PerlinNoise(v.x * 2.3f + 4.1f, v.y * 2.7f + v.z * 1.9f);
                float n2 = Mathf.PerlinNoise(v.z * 5.1f + 8.5f, v.x * 4.3f + v.y * 3.7f);
                float scale = 0.72f + n * 0.5f + n2 * 0.16f;
                finalVerts[i] = v * scale;
            }

            var mesh = new Mesh { name = "Asteroid" };
            mesh.SetVertices(finalVerts);
            mesh.SetTriangles(faces, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
