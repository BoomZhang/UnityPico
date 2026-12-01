using System.Collections.Generic;
using UnityEngine;

namespace SolarWanderer
{
    public static class MeshFactory
    {
        static Mesh _unitSphereHigh, _unitSphereMid, _unitSphereLow, _quad;

        public static Mesh UnitSphereHigh => _unitSphereHigh ??= CreateSphere(192, 96);
        public static Mesh UnitSphereMid => _unitSphereMid ??= CreateSphere(128, 64);
        public static Mesh UnitSphereLow => _unitSphereLow ??= CreateSphere(72, 36);
        public static Mesh Quad => _quad ??= CreateQuad();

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

        static Mesh _asteroidMesh;

        public static Mesh AsteroidMesh => _asteroidMesh ??= CreateAsteroid(1234);

        public static Mesh CreateAsteroid(int seed)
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
            for (int level = 0; level < 2; level++)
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
