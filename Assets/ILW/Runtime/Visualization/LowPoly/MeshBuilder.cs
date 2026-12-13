using System.Collections.Generic;
using UnityEngine;

namespace ILW.Visualization.LowPoly
{
    /// <summary>
    /// ロープリ（面ごとに平らな陰影）のメッシュを組み立てる。
    /// 頂点を面ごとに独立させるので、法線が面の向きそのままになり、角ばった見た目になる。
    /// 形は自作（外部のモデルを使わない — 設計書 D2）。
    /// </summary>
    public sealed class MeshBuilder
    {
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly List<int> triangles = new List<int>();

        public int VertexCount => vertices.Count;

        /// <summary>三角形 1 枚（反時計回りが表から見た向き…ではなく Unity は時計回りが表）。</summary>
        public void Triangle(Vector3 a, Vector3 b, Vector3 c)
        {
            var n = Vector3.Cross(b - a, c - a).normalized;
            var i = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c);
            normals.Add(n); normals.Add(n); normals.Add(n);
            triangles.Add(i); triangles.Add(i + 1); triangles.Add(i + 2);
        }

        /// <summary>四角形（a→b→c→d の順に外から見て時計回り）。</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            Triangle(a, b, c);
            Triangle(a, c, d);
        }

        /// <summary>直方体。上面を topScale 倍に縮めると台形の柱になる（胴体や台座に使う）。</summary>
        public void Box(Vector3 center, Vector3 size, float topScale = 1f)
        {
            var h = size * 0.5f;
            var t = new Vector2(h.x * topScale, h.z * topScale);
            Vector3 P(float x, float y, float z) => center + new Vector3(x, y, z);
            // 下面4点と上面4点
            var b0 = P(-h.x, -h.y, -h.z); var b1 = P(h.x, -h.y, -h.z); var b2 = P(h.x, -h.y, h.z); var b3 = P(-h.x, -h.y, h.z);
            var t0 = P(-t.x, h.y, -t.y); var t1 = P(t.x, h.y, -t.y); var t2 = P(t.x, h.y, t.y); var t3 = P(-t.x, h.y, t.y);
            Quad(b0, t0, t1, b1); // 手前 (-z)
            Quad(b1, t1, t2, b2); // 右 (+x)
            Quad(b2, t2, t3, b3); // 奥 (+z)
            Quad(b3, t3, t0, b0); // 左 (-x)
            Quad(t0, t3, t2, t1); // 上
            Quad(b0, b1, b2, b3); // 下
        }

        /// <summary>角柱（segments 角形）。radiusTop を変えると角錐台になる。</summary>
        public void Prism(Vector3 bottomCenter, float radiusBottom, float radiusTop, float height, int segments, float angleOffset = 0f)
        {
            segments = Mathf.Max(3, segments);
            var top = bottomCenter + Vector3.up * height;
            for (var i = 0; i < segments; i++)
            {
                var a0 = angleOffset + Mathf.PI * 2f * i / segments;
                var a1 = angleOffset + Mathf.PI * 2f * (i + 1) / segments;
                var d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0));
                var d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
                var bb0 = bottomCenter + d0 * radiusBottom; var bb1 = bottomCenter + d1 * radiusBottom;
                var tt0 = top + d0 * radiusTop; var tt1 = top + d1 * radiusTop;
                Quad(bb0, tt0, tt1, bb1);
                if (radiusTop > 0f) Triangle(top, tt1, tt0);
                if (radiusBottom > 0f) Triangle(bottomCenter, bb0, bb1);
            }
        }

        /// <summary>正八面体を細分しない低ポリの「宝石」（ホログラムの結晶などに使う）。</summary>
        public void Gem(Vector3 center, float radius, float height)
        {
            var top = center + Vector3.up * height * 0.5f;
            var bottom = center - Vector3.up * height * 0.5f;
            const int n = 6;
            for (var i = 0; i < n; i++)
            {
                var a0 = Mathf.PI * 2f * i / n; var a1 = Mathf.PI * 2f * (i + 1) / n;
                var p0 = center + new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * radius;
                var p1 = center + new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * radius;
                Triangle(top, p1, p0);
                Triangle(bottom, p0, p1);
            }
        }

        /// <summary>低ポリの球（緯度 rings 段 × 経度 segments 分割）。</summary>
        public void Sphere(Vector3 center, float radius, int rings = 4, int segments = 8)
        {
            rings = Mathf.Max(2, rings);
            segments = Mathf.Max(3, segments);
            Vector3 At(int r, int s)
            {
                var lat = Mathf.PI * r / rings - Mathf.PI / 2f;
                var lon = Mathf.PI * 2f * s / segments;
                return center + new Vector3(Mathf.Cos(lat) * Mathf.Cos(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Sin(lon)) * radius;
            }
            for (var r = 0; r < rings; r++)
                for (var s = 0; s < segments; s++)
                {
                    var a = At(r, s); var b = At(r + 1, s); var c = At(r + 1, s + 1); var d = At(r, s + 1);
                    if (r == 0) Triangle(a, b, c);
                    else if (r == rings - 1) Triangle(a, b, d);
                    else Quad(a, b, c, d);
                }
        }

        public Mesh Build(string name)
        {
            var mesh = new Mesh { name = name };
            if (vertices.Count > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
