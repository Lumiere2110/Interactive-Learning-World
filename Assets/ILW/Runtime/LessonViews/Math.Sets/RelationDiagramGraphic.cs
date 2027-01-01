using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ILW.LessonViews.Math.Sets
{
    /// <summary>
    /// 集合と二項関係の有向グラフ・ハッセ図を高精細に描画する MaskableGraphic。
    /// 円形頂点・同値類の島ハロー・実線/破線矢印・幾何学矢じり・無向ハッセ線・
    /// 比較不能ペアの破線表示・自己ループ・辺の伸長アニメーション（DrawRatio）を描画する。
    /// </summary>
    public sealed class RelationDiagramGraphic : MaskableGraphic
    {
        public struct NodeSpec
        {
            public Vector2 Pos;
            public Color Fill;
            public bool Highlight;
            public bool IsRelay;
            public Color RingColor;
        }

        public struct EdgeSpec
        {
            public int From;
            public int To;
            public Color Color;
            public bool Missing;
            public bool Bidirectional;
            public bool Emphasized;
            public bool Undirected;
            /// <summary>0 以下なら 1.0 扱い。モデル解説の伸長アニメーション用 (0..1)。</summary>
            public float DrawRatio;
        }

        public struct ClusterSpec
        {
            public Vector2 Center;
            public float Radius;
            public Color Color;
        }

        public struct IncomparableSpec
        {
            public int A;
            public int B;
            public Color Color;
        }

        private readonly List<NodeSpec> nodes = new List<NodeSpec>();
        private readonly List<EdgeSpec> edges = new List<EdgeSpec>();
        private readonly List<ClusterSpec> clusters = new List<ClusterSpec>();
        private readonly List<IncomparableSpec> incomparables = new List<IncomparableSpec>();
        private float nodeRadius = 15f;

        public void SetDiagram(IReadOnlyList<NodeSpec> nodeList, IReadOnlyList<EdgeSpec> edgeList,
            IReadOnlyList<ClusterSpec> clusterList, float radius,
            IReadOnlyList<IncomparableSpec> incomparableList = null)
        {
            nodes.Clear();
            edges.Clear();
            clusters.Clear();
            incomparables.Clear();
            if (nodeList != null) nodes.AddRange(nodeList);
            if (edgeList != null) edges.AddRange(edgeList);
            if (clusterList != null) clusters.AddRange(clusterList);
            if (incomparableList != null) incomparables.AddRange(incomparableList);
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

            // 2. 比較不能なペアの破線＋×印（ハッセ図で「上下にたどれない」ことを可視化）
            for (int i = 0; i < incomparables.Count; i++)
            {
                var inc = incomparables[i];
                if (inc.A < 0 || inc.A >= nodes.Count || inc.B < 0 || inc.B >= nodes.Count) continue;
                var a = nodes[inc.A].Pos;
                var b = nodes[inc.B].Pos;
                var d = b - a;
                float dist = d.magnitude;
                if (dist < nodeRadius * 2f + 6f) continue;
                var dir = d / dist;
                var s = a + dir * (nodeRadius + 4f);
                var e = b - dir * (nodeRadius + 4f);
                AddDashedSegment(vh, s, e, 2.2f, inc.Color, 5f, 5f);
                // 中央に小さな × 印
                var mid = (s + e) * 0.5f;
                AddSegment(vh, mid + new Vector2(-5f, -5f), mid + new Vector2(5f, 5f), 2.4f, inc.Color);
                AddSegment(vh, mid + new Vector2(-5f, 5f), mid + new Vector2(5f, -5f), 2.4f, inc.Color);
            }

            // 3. 辺と矢じり（有向・無向ハッセ線・2ホップ強調・欠落破線・伸長アニメ）
            for (int i = 0; i < edges.Count; i++)
            {
                var e = edges[i];
                if (e.From < 0 || e.From >= nodes.Count || e.To < 0 || e.To >= nodes.Count) continue;
                var a = nodes[e.From].Pos;
                var b = nodes[e.To].Pos;
                float ratio = e.DrawRatio > 0f ? Mathf.Clamp01(e.DrawRatio) : 1f;
                if (e.From == e.To)
                {
                    DrawSelfLoop(vh, a, e.Color, e.Missing, e.Emphasized, ratio);
                    continue;
                }
                DrawEdge(vh, a, b, e.Color, e.Missing, e.Bidirectional, e.Emphasized, e.Undirected, ratio);
            }

            // 4. 頂点（中継点リング・ハイライト縁取り付き）
            for (int i = 0; i < nodes.Count; i++)
            {
                var n = nodes[i];
                if (n.RingColor.a > 0.01f)
                    AddRing(vh, n.Pos, nodeRadius + 2f, nodeRadius + 5.5f, n.RingColor, 24);
                else if (n.IsRelay)
                    AddRing(vh, n.Pos, nodeRadius + 2.5f, nodeRadius + 6f, new Color(0.98f, 0.82f, 0.24f, 0.92f), 24);
                else if (n.Highlight)
                    AddRing(vh, n.Pos, nodeRadius + 1.5f, nodeRadius + 4.5f, new Color(1f, 0.72f, 0.22f, 0.92f), 24);

                AddCircle(vh, n.Pos, nodeRadius, n.Fill, 24);
                var rim = Color.Lerp(n.Fill, Color.white, 0.45f);
                AddRing(vh, n.Pos, nodeRadius - 1.8f, nodeRadius, rim, 24);
            }
        }

        private void DrawEdge(VertexHelper vh, Vector2 a, Vector2 b, Color col, bool missing, bool bidir,
            bool emphasized, bool undirected, float ratio)
        {
            var delta = b - a;
            float dist = delta.magnitude;
            if (dist < 1f) return;
            var dir = delta / dist;
            var perp = new Vector2(-dir.y, dir.x);
            float offset = (!undirected && bidir) ? 5.5f : 0f;
            float thickness = emphasized ? 4.0f : (missing ? 2.6f : (undirected ? 3.0f : 2.6f));

            var start = a + dir * (nodeRadius + 2f) + perp * offset;
            var fullEnd = b - dir * (nodeRadius + 2f) + perp * offset;
            var tip = Vector2.Lerp(start, fullEnd, ratio);

            if (undirected)
            {
                if (missing) AddDashedSegment(vh, start, tip, thickness, col, 6f, 4.5f);
                else AddSegment(vh, start, tip, thickness, col);
                return;
            }

            float headLen = emphasized ? 11.5f : 9.5f;
            float headHalf = emphasized ? 6.2f : 5.0f;
            var shaftEnd = tip - dir * (headLen - 1.5f);
            if (Vector2.Dot(shaftEnd - start, dir) <= 1f) shaftEnd = start;

            if (missing) AddDashedSegment(vh, start, shaftEnd, thickness, col, 6f, 4.5f);
            else AddSegment(vh, start, shaftEnd, thickness, col);

            if (ratio > 0.15f)
                AddTriangle(vh, tip, tip - dir * headLen + perp * headHalf, tip - dir * headLen - perp * headHalf, col);
        }

        private void DrawSelfLoop(VertexHelper vh, Vector2 center, Color col, bool missing, bool emphasized, float ratio)
        {
            var outward = center.sqrMagnitude > 4f ? center.normalized : Vector2.up;
            float loopR = Mathf.Max(9f, nodeRadius * 0.72f);
            var loopCenter = center + outward * (nodeRadius + loopR * 0.65f);
            float thickness = emphasized ? 3.4f : 2.4f;
            const int segs = 18;
            int drawCount = Mathf.Max(1, Mathf.RoundToInt(segs * ratio));
            for (int k = 0; k < drawCount; k++)
            {
                if (missing && k % 2 == 1) continue;
                float u = 2f * Mathf.PI * k / segs;
                float v = 2f * Mathf.PI * (k + 1) / segs;
                var p0 = loopCenter + new Vector2(Mathf.Cos(u), Mathf.Sin(u)) * loopR;
                var p1 = loopCenter + new Vector2(Mathf.Cos(v), Mathf.Sin(v)) * loopR;
                AddSegment(vh, p0, p1, thickness, col);
            }
            if (ratio > 0.5f)
            {
                var tangent = new Vector2(-outward.y, outward.x);
                var tip = loopCenter + outward * loopR + tangent * 2f;
                AddTriangle(vh, tip, tip - tangent * 8f + outward * 4.5f, tip - tangent * 8f - outward * 4.5f, col);
            }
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
