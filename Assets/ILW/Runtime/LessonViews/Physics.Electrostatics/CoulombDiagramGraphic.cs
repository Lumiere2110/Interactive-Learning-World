using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ILW.LessonViews.Physics.Electrostatics
{
    /// <summary>
    /// クーロンの法則の2D図（円形の電荷・距離の目盛り線・幾何学的な力の矢印）を解像度に依存せず鮮明に描く部品。
    /// 計算は行わず、Pure層から渡された座標・半径・長さ・向きをそのまま描画する。
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class CoulombDiagramGraphic : MaskableGraphic
    {
        public readonly struct Circle
        {
            public Circle(Vector2 center, float radius, Color fill, Color ring)
            { Center = center; Radius = radius; Fill = fill; Ring = ring; }
            public readonly Vector2 Center;
            public readonly float Radius;
            public readonly Color Fill;
            public readonly Color Ring;
        }

        public readonly struct Arrow
        {
            public Arrow(Vector2 start, Vector2 end, float width, float headLength, float headWidth, Color color)
            { Start = start; End = end; Width = width; HeadLength = headLength; HeadWidth = headWidth; Color = color; }
            public readonly Vector2 Start;
            public readonly Vector2 End;
            public readonly float Width;
            public readonly float HeadLength;
            public readonly float HeadWidth;
            public readonly Color Color;
        }

        public readonly struct Segment
        {
            public Segment(Vector2 a, Vector2 b, float width, Color color)
            { A = a; B = b; Width = width; Color = color; }
            public readonly Vector2 A;
            public readonly Vector2 B;
            public readonly float Width;
            public readonly Color Color;
        }

        private readonly List<Circle> circles = new List<Circle>();
        private readonly List<Arrow> arrows = new List<Arrow>();
        private readonly List<Segment> segments = new List<Segment>();

        public int CircleCount => circles.Count;
        public int ArrowCount => arrows.Count;

        public void Set(IEnumerable<Segment> newSegments, IEnumerable<Circle> newCircles, IEnumerable<Arrow> newArrows)
        {
            segments.Clear();
            if (newSegments != null) segments.AddRange(newSegments);
            circles.Clear();
            if (newCircles != null) circles.AddRange(newCircles);
            arrows.Clear();
            if (newArrows != null) arrows.AddRange(newArrows);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var rect = GetPixelAdjustedRect();
            var origin = rect.center;

            foreach (var s in segments)
                AddQuad(vh, origin + s.A, origin + s.B, s.Width, s.Color);

            foreach (var c in circles)
            {
                AddDisc(vh, origin + c.Center, c.Radius + 3f, c.Ring, 28);
                AddDisc(vh, origin + c.Center, c.Radius, c.Fill, 28);
                var highlight = new Color(1f, 1f, 1f, 0.14f);
                AddDisc(vh, origin + c.Center + new Vector2(-c.Radius * 0.38f, c.Radius * 0.38f), c.Radius * 0.18f, highlight, 14);
            }

            foreach (var a in arrows)
            {
                var start = origin + a.Start;
                var end = origin + a.End;
                var delta = end - start;
                float len = delta.magnitude;
                if (len < 1e-3f) continue;
                var dir = delta / len;
                var perp = new Vector2(-dir.y, dir.x);
                float head = Mathf.Min(a.HeadLength, len * 0.55f);
                var neck = end - dir * head;
                if (len > head + 0.5f)
                    AddQuad(vh, start, neck, a.Width, a.Color);
                int idx = vh.currentVertCount;
                vh.AddVert(end, a.Color, Vector2.zero);
                vh.AddVert(neck + perp * (a.HeadWidth * 0.5f), a.Color, Vector2.zero);
                vh.AddVert(neck - perp * (a.HeadWidth * 0.5f), a.Color, Vector2.zero);
                vh.AddTriangle(idx, idx + 1, idx + 2);
            }
        }

        private static void AddQuad(VertexHelper vh, Vector2 a, Vector2 b, float width, Color color)
        {
            var d = b - a;
            if (d.sqrMagnitude < 1e-6f) return;
            d.Normalize();
            var side = new Vector2(-d.y, d.x) * (width * 0.5f);
            int i = vh.currentVertCount;
            vh.AddVert(a - side, color, Vector2.zero);
            vh.AddVert(a + side, color, Vector2.zero);
            vh.AddVert(b + side, color, Vector2.zero);
            vh.AddVert(b - side, color, Vector2.zero);
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i, i + 2, i + 3);
        }

        private static void AddDisc(VertexHelper vh, Vector2 center, float radius, Color color, int segmentsCount)
        {
            int centerIndex = vh.currentVertCount;
            vh.AddVert(center, color, Vector2.zero);
            for (int k = 0; k < segmentsCount; k++)
            {
                float angle = k * 2f * Mathf.PI / segmentsCount;
                vh.AddVert(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius, color, Vector2.zero);
            }
            for (int k = 0; k < segmentsCount; k++)
                vh.AddTriangle(centerIndex, centerIndex + 1 + (k + 1) % segmentsCount, centerIndex + 1 + k);
        }
    }
}
