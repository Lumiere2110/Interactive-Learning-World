using System.Collections.Generic;
using ILW.Visualization.LowPoly;
using ILW.Visualization.Text;
using UnityEngine;

namespace ILW.PhysicsBoard
{
    /// <summary>盤の上の立体の部品（2 階以上の実験で使う）。位置はステージのローカル座標（3D の m）で受け取る。</summary>
    public sealed partial class BoardStage
    {
        /// <summary>作った形を 1 つの色で置く。</summary>
        public Transform Part(string name, MeshBuilder shape, Color color, float emission = 0f, bool shadow = true)
        {
            var mesh = shape.Build(name);
            var go = Palette.CreateMeshObject(name, mesh, color, transform, emission);
            if (!shadow) go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            AddMesh(go, name, mesh);
            return go.transform;
        }

        /// <summary>立体の矢印（どの向きでも）。</summary>
        public void Arrow3D(string name, Vector3 start, Vector3 direction, float length, Color color, float thickness = 0.007f)
        {
            if (length <= 0f || direction.sqrMagnitude < 1e-12f) return;
            var head = Mathf.Min(thickness * 7f, length * 0.45f);
            var b = new MeshBuilder();
            b.Prism(Vector3.zero, thickness, thickness, length - head, 8);
            b.Prism(new Vector3(0f, length - head, 0f), thickness * 2.6f, 0f, head, 8);
            var t = Part(name, b, color, 0.8f, false);
            t.localPosition = start;
            t.localRotation = Quaternion.FromToRotation(Vector3.up, direction.normalized);
            arrows[name] = (start, direction.normalized, length);
        }

        /// <summary>まっすぐな丸い棒。</summary>
        public Transform Rod(string name, Vector3 from, Vector3 to, float radius, Color color, float emission = 0f)
        {
            var b = new MeshBuilder();
            b.Prism(Vector3.zero, radius, radius, Vector3.Distance(from, to), 10);
            var t = Part(name, b, color, emission, false);
            t.localPosition = from;
            t.localRotation = Quaternion.FromToRotation(Vector3.up, (to - from).normalized);
            return t;
        }

        /// <summary>立体の折れ線（四角い断面の細い管）。</summary>
        public void Tube(string name, IReadOnlyList<Vector3> points, float radius, Color color, float emission = 0f)
        {
            var b = new MeshBuilder();
            for (var i = 0; i + 1 < points.Count; i++)
            {
                Vector3 a = points[i], c = points[i + 1], d = c - a;
                if (d.sqrMagnitude < 1e-10f) continue;
                d.Normalize();
                var u = Vector3.Cross(d, Mathf.Abs(d.y) < 0.9f ? Vector3.up : Vector3.right).normalized * radius;
                var w = Vector3.Cross(d, u);
                Vector3[] k = { u, w, -u, -w };
                for (var s = 0; s < 4; s++)
                {
                    Vector3 p = k[s], q = k[(s + 1) % 4];
                    b.Quad(a + p, c + p, c + q, a + q);
                    b.Quad(a + q, c + q, c + p, a + p);
                }
            }
            if (b.VertexCount == 0) return;
            Part(name, b, color, emission, false);
            LineCount++;
        }

        /// <summary>輪（中心・軸の向き・半径）。</summary>
        public void Ring(string name, Vector3 center, Vector3 axis, float radius, float thickness, Color color, float emission = 0f, float fromDegrees = 0f, float toDegrees = 360f)
        {
            var turn = Quaternion.FromToRotation(Vector3.up, axis.normalized);
            var n = Mathf.Max(8, Mathf.CeilToInt((toDegrees - fromDegrees) / 7.5f));
            var pts = new List<Vector3>();
            for (var i = 0; i <= n; i++)
            {
                var t = Mathf.Lerp(fromDegrees, toDegrees, i / (float)n) * Mathf.Deg2Rad;
                pts.Add(center + turn * new Vector3(Mathf.Cos(t) * radius, 0f, Mathf.Sin(t) * radius));
            }
            Tube(name, pts, thickness, color, emission);
        }

        /// <summary>盤に寝かせた文字を、高さを指定して置く。</summary>
        public void LabelAt(string name, string text, Vector3 position)
        {
            var t = Fonts.CreateWorldText(name, text, transform, position, LabelSize, BoardStyle.Label);
            t.transform.localRotation = BoardStyle.FlatOnBoard;
            Add(t.gameObject, name);
        }
    }
}
