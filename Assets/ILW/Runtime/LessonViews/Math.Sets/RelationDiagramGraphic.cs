using System;
using System.Collections.Generic;
using ILW.Lessons.Math.Sets;
using ILW.Visualization.Graph;
using UnityEngine;
using UnityEngine.UI;

namespace ILW.LessonViews.Math.Sets
{
    /// <summary>
    /// 集合と二項関係の有向グラフを高精細に描画する MaskableGraphic。
    /// 円形頂点・同値類の島ハロー・実線/破線矢印・幾何学矢じり・自己ループ・2ホップ経路強調を描画する。
    /// </summary>
    public sealed class RelationDiagramGraphic : MaskableGraphic
    {
        public struct NodeSpec
        {
            public Vector2 Pos;
            public Color Fill;
            public bool Highlight;
            public bool IsRelay;
        }

        public struct EdgeSpec
        {
            public int From;
            public int To;
            public Color Color;
            public bool Missing;
            public bool Bidirectional;
            public bool Emphasized;
        }

        public struct ClusterSpec
        {
            public Vector2 Center;
            public float Radius;
            public Color Color;
        }

        private readonly List<NodeSpec> nodes = new List<NodeSpec>();
        private readonly List<EdgeSpec> edges = new List<EdgeSpec>();
        private readonly List<ClusterSpec> clusters = new List<ClusterSpec>();
        private float nodeRadius = 15f;

        public void SetDiagram(IReadOnlyList<NodeSpec> nodeList, IReadOnlyList<EdgeSpec> edgeList,
            IReadOnlyList<ClusterSpec> clusterList, float radius)
        {
            nodes.Clear();
            edges.Clear();
            clusters.Clear();
            if (nodeList != null) nodes.AddRange(nodeList);
            if (edgeList != null) edges.AddRange(edgeList);
            if (clusterList != null) clusters.AddRange(clusterList);
            nodeRadius = Mathf.Max(8f, radius);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (nodes.Count == 0) return;

            // 1. 同値類の島ハロー（最背面）
            for (int i = 0; i < clusters.Count; i++)
            {
                var cl = clusters[i];
                var fill = new Color(cl.Color.r, cl.Color.g, cl.Color.b, 0.16f);
                var ring = new Color(cl.Color.r, cl.Color.g, cl.Color.b, 0.65f);
                AddCircle(vh, cl.Center, cl.Radius, fill, 28);
                AddRing(vh, cl.Center, cl.Radius - 2f, cl.Radius, ring, 28);
            }

            // 2. 辺と矢じり（2ホップ強調や欠落破線を含む）
            for (int i = 0; i < edges.Count; i++)
            {
                var e = edges[i];
                if (e.From < 0 || e.From >= nodes.Count || e.To < 0 || e.To >= nodes.Count) continue;
                var a = nodes[e.From].Pos;
                var b = nodes[e.To].Pos;
                if (e.From == e.To)
                {
                    DrawSelfLoop(vh, a, e.Color, e.Missing, e.Emphasized);
                    continue;
                }
                DrawDirectedEdge(vh, a, b, e.Color, e.Missing, e.Bidirectional, e.Emphasized);
            }

            // 3. 頂点（中継点リング・ハイライト縁取り付き）
            for (int i = 0; i < nodes.Count; i++)
            {
                var n = nodes[i];
                if (n.IsRelay)
                    AddRing(vh, n.Pos, nodeRadius + 2.5f, nodeRadius + 6f, new Color(0.98f, 0.82f, 0.24f, 0.92f), 24);
                else if (n.Highlight)
                    AddRing(vh, n.Pos, nodeRadius + 1.5f, nodeRadius + 4.5f, new Color(1f, 0.72f, 0.22f, 0.92f), 24);

                AddCircle(vh, n.Pos, nodeRadius, n.Fill, 24);
                var rim = Color.Lerp(n.Fill, Color.white, 0.45f);
                AddRing(vh, n.Pos, nodeRadius - 1.8f, nodeRadius, rim, 24);
            }
        }

        private void DrawDirectedEdge(VertexHelper vh, Vector2 a, Vector2 b, Color col, bool missing, bool bidir, bool emphasized)
        {
            var delta = b - a;
            float dist = delta.magnitude;
            if (dist < 1f) return;
            var dir = delta / dist;
            var perp = new Vector2(-dir.y, dir.x);
            float offset = bidir ? 5.5f : 0f;
            float headLen = emphasized ? 11f : 9f;
            float headHalf = emphasized ? 6f : 4.8f;
            float thickness = emphasized ? 3.8f : (missing ? 2.6f : 2.5f);

            var start = a + dir * (nodeRadius + 2f) + perp * offset;
            var tip = b - dir * (nodeRadius + 2f) + perp * offset;
            var shaftEnd = tip - dir * (headLen - 1.5f);
            if (Vector2.Dot(shaftEnd - start, dir) <= 1f) shaftEnd = start;

            if (missing)
                AddDashedSegment(vh, start, shaftEnd, thickness, col, 6f, 4.5f);
            else
                AddSegment(vh, start, shaftEnd, thickness, col);

            AddTriangle(vh, tip, tip - dir * headLen + perp * headHalf, tip - dir * headLen - perp * headHalf, col);
        }

        private void DrawSelfLoop(VertexHelper vh, Vector2 center, Color col, bool missing, bool emphasized)
        {
            var outward = center.sqrMagnitude > 4f ? center.normalized : Vector2.up;
            float loopR = Mathf.Max(9f, nodeRadius * 0.72f);
            var loopCenter = center + outward * (nodeRadius + loopR * 0.65f);
            float thickness = emphasized ? 3.2f : 2.3f;
            const int segs = 18;
            for (int k = 0; k < segs; k++)
            {
                if (missing && k % 2 == 1) continue;
                float u = 2f * Mathf.PI * k / segs;
                float v = 2f * Mathf.PI * (k + 1) / segs;
                var p0 = loopCenter + new Vector2(Mathf.Cos(u), Mathf.Sin(u)) * loopR;
                var p1 = loopCenter + new Vector2(Mathf.Cos(v), Mathf.Sin(v)) * loopR;
                AddSegment(vh, p0, p1, thickness, col);
            }
            var tangent = new Vector2(-outward.y, outward.x);
            var tip = loopCenter + outward * loopR + tangent * 2f;
            AddTriangle(vh, tip, tip - tangent * 8f + outward * 4.5f, tip - tangent * 8f - outward * 4.5f, col);
        }

        private static void AddDashedSegment(VertexHelper vh, Vector2 from, Vector2 to, float width, Color col, float dashLen, float gapLen)
        {
            var d = to - from;
            float total = d.magnitude;
            if (total < 1f) return;
            var dir = d / total;
            float pos = 0f;
            while (pos < total)
            {
                float end = Mathf.Min(total, pos + dashLen);
                AddSegment(vh, from + dir * pos, from + dir * end, width, col);
                pos += dashLen + gapLen;
            }
        }

        private static void AddSegment(VertexHelper vh, Vector2 a, Vector2 b, float width, Color col)
        {
            var d = b - a;
            float len = d.magnitude;
            if (len < 0.01f) return;
            var n = new Vector2(-d.y, d.x) * (width * 0.5f / len);
            int idx = vh.currentVertCount;
            vh.AddVert(a - n, col, Vector2.zero);
            vh.AddVert(a + n, col, Vector2.zero);
            vh.AddVert(b + n, col, Vector2.zero);
            vh.AddVert(b - n, col, Vector2.zero);
            vh.AddTriangle(idx, idx + 1, idx + 2);
            vh.AddTriangle(idx, idx + 2, idx + 3);
        }

        private static void AddTriangle(VertexHelper vh, Vector2 p0, Vector2 p1, Vector2 p2, Color col)
        {
            int idx = vh.currentVertCount;
            vh.AddVert(p0, col, Vector2.zero);
            vh.AddVert(p1, col, Vector2.zero);
            vh.AddVert(p2, col, Vector2.zero);
            vh.AddTriangle(idx, idx + 1, idx + 2);
        }

        private static void AddCircle(VertexHelper vh, Vector2 c, float r, Color col, int segs)
        {
            int centerIdx = vh.currentVertCount;
            vh.AddVert(c, col, Vector2.zero);
            for (int i = 0; i <= segs; i++)
            {
                float ang = 2f * Mathf.PI * i / segs;
                vh.AddVert(c + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * r, col, Vector2.zero);
            }
            for (int i = 0; i < segs; i++)
                vh.AddTriangle(centerIdx, centerIdx + 1 + i, centerIdx + 2 + i);
        }

        private static void AddRing(VertexHelper vh, Vector2 c, float innerR, float outerR, Color col, int segs)
        {
            int start = vh.currentVertCount;
            for (int i = 0; i <= segs; i++)
            {
                float ang = 2f * Mathf.PI * i / segs;
                var dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                vh.AddVert(c + dir * innerR, col, Vector2.zero);
                vh.AddVert(c + dir * outerR, col, Vector2.zero);
            }
            for (int i = 0; i < segs; i++)
            {
                int i0 = start + i * 2;
                vh.AddTriangle(i0, i0 + 1, i0 + 3);
                vh.AddTriangle(i0, i0 + 3, i0 + 2);
            }
        }
    }
}
