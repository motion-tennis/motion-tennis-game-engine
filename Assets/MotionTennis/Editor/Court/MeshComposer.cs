using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MotionTennis.Presentation.Editor
{
    internal sealed class MeshComposer
    {
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly List<Vector2> uv = new List<Vector2>();
        private readonly List<int>[] triangles;

        public MeshComposer(int materialCount = 1)
        {
            triangles = new List<int>[materialCount];
            for (int i = 0; i < materialCount; i++) triangles[i] = new List<int>();
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int material = 0,
            Vector2? uvA = null, Vector2? uvB = null, Vector2? uvC = null, Vector2? uvD = null)
        {
            int index = vertices.Count;
            var normal = Vector3.Cross(b - a, c - a).normalized;
            vertices.AddRange(new[] { a, b, c, d });
            for (int i = 0; i < 4; i++) normals.Add(normal);
            uv.AddRange(new[] { uvA ?? new Vector2(0, 0), uvB ?? new Vector2(0, 1), uvC ?? new Vector2(1, 1), uvD ?? new Vector2(1, 0) });
            triangles[material].AddRange(new[] { index, index + 1, index + 2, index, index + 2, index + 3 });
        }

        public void Triangle(Vector3 a, Vector3 b, Vector3 c, int material = 0)
        {
            int index = vertices.Count;
            var normal = Vector3.Cross(b - a, c - a).normalized;
            vertices.AddRange(new[] { a, b, c });
            normals.AddRange(new[] { normal, normal, normal });
            uv.AddRange(new[] { Vector2.zero, Vector2.up, Vector2.one });
            triangles[material].AddRange(new[] { index, index + 1, index + 2 });
        }

        public void Floor(float x0, float z0, float x1, float z1, float y = 0)
        {
            Quad(new Vector3(x0, y, z0), new Vector3(x0, y, z1), new Vector3(x1, y, z1), new Vector3(x1, y, z0));
        }

        public void Box(Vector3 center, Vector3 size, int material = 0, Quaternion? rotation = null)
        {
            var q = rotation ?? Quaternion.identity;
            Vector3 P(float x, float y, float z) => center + q * Vector3.Scale(new Vector3(x, y, z), size * .5f);
            Quad(P(-1,-1,-1), P(-1,1,-1), P(1,1,-1), P(1,-1,-1), material);
            Quad(P(1,-1,1), P(1,1,1), P(-1,1,1), P(-1,-1,1), material);
            Quad(P(-1,-1,1), P(-1,1,1), P(-1,1,-1), P(-1,-1,-1), material);
            Quad(P(1,-1,-1), P(1,1,-1), P(1,1,1), P(1,-1,1), material);
            Quad(P(-1,1,-1), P(-1,1,1), P(1,1,1), P(1,1,-1), material);
            Quad(P(-1,-1,1), P(-1,-1,-1), P(1,-1,-1), P(1,-1,1), material);
        }

        public void Cylinder(Vector3 from, Vector3 to, float radius, int segments, int material = 0)
        {
            var axis = (to - from).normalized;
            var u = Vector3.Cross(axis, Mathf.Abs(axis.y) > .9f ? Vector3.right : Vector3.up).normalized;
            var v = Vector3.Cross(axis, u);
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2 / segments, b = (i + 1) * Mathf.PI * 2 / segments;
                var p = radius * (Mathf.Cos(a) * u + Mathf.Sin(a) * v);
                var r = radius * (Mathf.Cos(b) * u + Mathf.Sin(b) * v);
                Quad(from + p, from + r, to + r, to + p, material);
                Triangle(from, from + r, from + p, material);
                Triangle(to, to + p, to + r, material);
            }
        }

        public void Ellipsoid(Vector3 center, Vector3 radius, int rings, int segments, int material = 0)
        {
            Vector3 P(int ring, int segment)
            {
                float phi = Mathf.PI * ring / rings, theta = Mathf.PI * 2 * segment / segments;
                return center + Vector3.Scale(radius, new Vector3(Mathf.Sin(phi) * Mathf.Cos(theta), Mathf.Cos(phi), Mathf.Sin(phi) * Mathf.Sin(theta)));
            }
            for (int y = 0; y < rings; y++) for (int x = 0; x < segments; x++)
            {
                if (y == 0) Triangle(P(y,x), P(y+1,x+1), P(y+1,x), material);
                else if (y == rings - 1) Triangle(P(y,x), P(y,x+1), P(y+1,x), material);
                else Quad(P(y,x), P(y,x+1), P(y+1,x+1), P(y+1,x), material);
            }
        }

        public void Racket(Vector3 grip, int material = 0)
        {
            Cylinder(grip, grip + Vector3.up * .23f, .025f, 8, material);
            var center = grip + Vector3.up * .43f;
            for (int i = 0; i < 16; i++)
            {
                float a = i * Mathf.PI / 8, b = (i + 1) * Mathf.PI / 8;
                var from = center + new Vector3(Mathf.Sin(a) * .13f, Mathf.Cos(a) * .19f, 0);
                var to = center + new Vector3(Mathf.Sin(b) * .13f, Mathf.Cos(b) * .19f, 0);
                Cylinder(from, to, .015f, 5, material);
            }
        }

        public Mesh Build(string name)
        {
            var mesh = new Mesh { name = name, indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetUVs(0, uv);
            mesh.subMeshCount = triangles.Length;
            for (int i = 0; i < triangles.Length; i++) mesh.SetTriangles(triangles[i], i);
            mesh.RecalculateBounds(); mesh.RecalculateTangents();
            return mesh;
        }
    }
}
