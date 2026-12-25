using System.Collections.Generic;
using System.Linq;
using ILW.DiagramBoard;
using ILW.Learning.Core;
using ILW.LearningUI;
using ILW.Lessons.Math.Discrete;
using ILW.Models.Math.Functions;
using UnityEngine;

namespace ILW.LessonViews.Math.Discrete
{
    /// <summary>「述語論理と写像」の図：集合を縦の列、対応を矢印で描く。</summary>
    [LessonView(FunctionLesson.IdText)]
    public sealed class FunctionView : DiscreteView
    {
        private static readonly Color Plain = new Color(0.28f, 0.34f, 0.44f);
        private const float Radius = 0.21f;

        private static Vector2 At(float x, int i, int count)
        {
            var gap = count <= 1 ? 0f : Mathf.Min(0.72f, 3f / (count - 1));
            return new Vector2(x, 0.05f + gap * (count - 1) / 2f - gap * i);
        }

        protected override void Draw(object result, bool answers)
        {
            var r = (FunctionResult)result;
            Board.Clear();
            var compose = r.Case == FunctionCase.Compose;
            var mode = (int)r.Case;
            float xa = compose ? -2.1f : -1.6f, xb = compose ? 0f : 1.6f, xc = 2.1f;
            Set("A", r.Case == FunctionCase.Quantifier ? "x" : "A", xa, r.R.Count, FunctionLesson.A, i => !answers ? Plain : Source(r, r.R, i));
            Set("B", r.Case == FunctionCase.Quantifier ? "y" : "B", xb, r.R.Width, i => FunctionLesson.B(mode, i), i => !answers ? Plain : compose ? Source(r, r.G, i) : Target(r, r.R, i));
            Arrows("f", r, r.R, xa, xb, answers);
            Board.Text("NameF", r.Case == FunctionCase.Quantifier ? "R(x, y)" : "f", new Vector2((xa + xb) / 2f, 1.88f), 0.24f, DiagramStage.Mark);
            if (!compose) return;
            Set("C", "C", xc, r.G.Width, FunctionLesson.C, i => answers && r.G.IsMap && r.G.Sources(i).Count == 0 ? DiagramStage.Bad : Plain);
            Arrows("g", r, r.G, xb, xc, answers);
            Board.Text("NameG", "g", new Vector2((xb + xc) / 2f, 1.88f), 0.24f, DiagramStage.Mark);
            if (answers && r.Composite != null)
                Board.Text("Composite", Lab.Text("board.composite") + "：" + string.Join("、", Enumerable.Range(0, r.Composite.Count).Select(x => FunctionLesson.A(x) + " → " + FunctionLesson.C(r.Composite.Apply(x)))),
                    new Vector2(0f, -1.88f), 0.23f, maxWidth: 5.2f);
        }

        /// <summary>行き先が無い・2 つ以上ある要素は赤。</summary>
        private static Color Source(FunctionResult r, FiniteRelation f, int i)
        {
            var n = f.Targets(i).Count;
            return n == 0 || (n > 1 && r.Case != FunctionCase.Quantifier) ? DiagramStage.Bad : Plain;
        }

        private static Color Target(FunctionResult r, FiniteRelation f, int i)
        {
            if (r.Case == FunctionCase.Quantifier) return f.CommonTarget != null && f.Sources(i).Count == f.Count ? DiagramStage.Good : Plain;
            return f.IsMap && f.Sources(i).Count == 0 ? DiagramStage.Bad : Plain;
        }

        private void Set(string id, string title, float x, int count, System.Func<int, string> name, System.Func<int, Color> color)
        {
            Board.Text("Name" + "Set" + id, title, new Vector2(x, 1.88f), 0.24f, DiagramStage.Faint);
            for (var i = 0; i < count; i++)
            {
                Board.Disc(id + "_" + i, At(x, i, count), Radius, color(i));
                Board.Text(id + "_" + i + "_text", name(i), At(x, i, count), 0.26f);
            }
        }

        private void Arrows(string id, FunctionResult r, FiniteRelation f, float from, float to, bool answers)
        {
            for (var x = 0; x < f.Count; x++)
                foreach (var y in f.Targets(x))
                {
                    var c = DiagramStage.Ink;
                    if (answers && r.Case == FunctionCase.Quantifier && f.Sources(y).Count == f.Count) c = DiagramStage.Good;
                    if (answers && r.Case != FunctionCase.Quantifier && f.IsMap && f.Sources(y).Count > 1) c = DiagramStage.Mark;
                    Board.Arrow("Arrow_" + id + "_" + x + "_" + y, At(from, x, f.Count), At(to, y, f.Width), c, 0.035f, Radius, Radius + 0.02f);
                }
        }
    }
}
