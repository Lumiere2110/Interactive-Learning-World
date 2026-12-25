using System.Collections.Generic;
using System.Linq;
using ILW.DiagramBoard;
using ILW.Learning.Core;
using ILW.LearningUI;
using ILW.Lessons.Math.Discrete;
using UnityEngine;

namespace ILW.LessonViews.Math.Discrete
{
    /// <summary>「グラフ理論の基礎」の図：円に並べたグラフ。平面グラフのときは、交わらない描き方に置き直す。</summary>
    [LessonView(GraphLesson.IdText)]
    public sealed class GraphView : DiscreteView
    {
        private const float Dot = 0.2f;
        private static readonly Color[] Paint =
        {
            DiagramStage.On, DiagramStage.Orange, DiagramStage.Good, new Color(0.56f, 0.34f, 0.80f), new Color(0.10f, 0.52f, 0.62f), new Color(0.80f, 0.28f, 0.52f), new Color(0.50f, 0.42f, 0.14f), new Color(0.40f, 0.44f, 0.52f),
        };

        /// <summary>点 q から線分 ab までの距離。</summary>
        private static float Distance(Vector2 q, Vector2 a, Vector2 b) => (q - Vector2.Lerp(a, b, Vector2.Dot(q - a, b - a) / (b - a).sqrMagnitude)).magnitude;

        protected override void Draw(object result, bool answers)
        {
            var r = (GraphResult)result;
            var g = r.Graph;
            Board.Clear();
            var center = new Vector2(0f, -0.12f);
            var at = Enumerable.Range(0, g.VertexCount).Select(v => { var t = 2f * Mathf.PI * v / g.VertexCount; return center + new Vector2(Mathf.Sin(t) * 1.65f, Mathf.Cos(t) * 1.4f); }).ToArray();
            string title = null;
            if (answers && r.Look == GraphLook.Planar)
            {
                title = Lab.Text(r.Drawing == null ? "board.crossing" : "board.redrawn");
                if (r.Drawing != null)
                {
                    float x0 = r.Drawing.Min(p => p.x), x1 = r.Drawing.Max(p => p.x), y0 = r.Drawing.Min(p => p.y), y1 = r.Drawing.Max(p => p.y);
                    var k = Mathf.Min(0.9f, 4.6f / Mathf.Max(1f, x1 - x0), 3.1f / Mathf.Max(1f, y1 - y0));
                    at = r.Drawing.Select(p => center + new Vector2(p.x - (x0 + x1) / 2f, p.y - (y0 + y1) / 2f) * k).ToArray();
                }
            }
            if (r.Look == GraphLook.Degree) title = Lab.Text("board.degree");
            if (title != null) Board.Text("Title", title, new Vector2(0f, 1.88f), 0.2f, answers && r.Look == GraphLook.Planar ? r.Drawing == null ? DiagramStage.Bad : DiagramStage.Good : DiagramStage.Faint);

            // 目立たせる道（ハミルトン路、奇数の閉路）
            var path = !answers ? null : r.Look == GraphLook.Hamilton ? r.HamiltonCycle ?? r.HamiltonPath : r.Look == GraphLook.Color ? r.OddCycle : null;
            var closed = path != null && (r.Look == GraphLook.Color || r.HamiltonCycle != null);
            bool OnPath(int a, int b) => path != null && Enumerable.Range(0, path.Count - (closed ? 0 : 1)).Any(i => { int x = path[i], y = path[(i + 1) % path.Count]; return x == a && y == b || x == b && y == a; });
            foreach (var (a, b) in g.Edges)
            {
                var mark = OnPath(a, b);
                Board.Line("Edge_" + a + "_" + b, at[a], at[b], mark ? r.Look == GraphLook.Color ? DiagramStage.Bad : DiagramStage.Mark : DiagramStage.Faint, mark ? 0.065f : 0.028f);
            }
            var trail = answers && r.Look == GraphLook.Euler && g.EdgeCount > 0 ? r.Trail : null;
            if (trail != null)
            {
                var placed = new List<Vector2>();
                for (var i = 0; i + 1 < trail.Count; i++)
                {
                    // ほかの辺・頂点・番号からいちばん離れた所に置く（辺の交わる所に置くと、どの辺の番号か分からない）
                    int from = trail[i], to = trail[i + 1];
                    float Room(Vector2 q) => g.Edges.Where(e => !(e.a == from && e.b == to || e.a == to && e.b == from)).Select(e => Distance(q, at[e.a], at[e.b]))
                        .Concat(placed.Select(x => (x - q).magnitude * 0.6f)).Concat(at.Select(x => (x - q).magnitude - Dot)).Min();
                    var p = Enumerable.Range(0, 25).Select(k => Vector2.Lerp(at[from], at[to], 0.26f + 0.02f * k)).OrderByDescending(Room).First();
                    placed.Add(p);
                    Board.Disc("Order_" + i, p, 0.115f, DiagramStage.Mark, 2);
                    Board.Text("Order_" + i + "_text", (i + 1).ToString(), p, 0.15f, new Color(0.08f, 0.10f, 0.14f));
                }
            }
            for (var v = 0; v < at.Length; v++)
            {
                var color = answers && r.Look == GraphLook.Color ? Paint[r.Coloring[v]] : trail != null && v == trail[0] ? DiagramStage.Good : trail != null && v == trail[trail.Count - 1] ? DiagramStage.Orange : DiagramStage.On;
                Board.Disc("Vertex_" + v, at[v], Dot, color, 3);
                Board.Text("Vertex_" + v + "_text", GraphLesson.Name(v), at[v], 0.24f);
                var side = answers && r.Look == GraphLook.Color ? (r.Coloring[v] + 1).ToString() : r.Look == GraphLook.Degree ? answers ? g.Degree(v).ToString() : "?" : null;
                if (side != null) Board.Text("Side_" + v, side, at[v] + (at[v] - center).normalized * 0.34f, 0.22f, DiagramStage.Mark);
            }
        }
    }
}
