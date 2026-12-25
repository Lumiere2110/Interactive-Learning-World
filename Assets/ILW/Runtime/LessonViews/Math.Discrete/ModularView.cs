using System.Collections.Generic;
using System.Linq;
using ILW.DiagramBoard;
using ILW.Learning.Core;
using ILW.LearningUI;
using ILW.Lessons.Math.Discrete;
using ILW.Models.Math.Numbers;
using TMPro;
using UnityEngine;

namespace ILW.LessonViews.Math.Discrete
{
    /// <summary>「剰余算と合同式」の図：余りを時計盤に、互除法と 2 乗の繰り返しを表にする。</summary>
    [LessonView(ModularLesson.IdText)]
    public sealed class ModularView : DiscreteView
    {
        private static readonly Vector2 Center = new Vector2(-1.28f, -0.05f);
        private const float ClockRadius = 1.15f;
        /// <summary>数字を全部書く法の上限。</summary>
        private const int AllNumbers = 24;

        protected override void Draw(object result, bool answers)
        {
            var r = (ModularResult)result;
            Board.Clear();
            switch (r.Case)
            {
                case ModularCase.Remainder: Remainder(r, answers); break;
                case ModularCase.Euclid: Euclid(r, answers); break;
                case ModularCase.Linear: Linear(r, answers); break;
                default: Power(r, answers); break;
            }
        }

        private static Vector2 Point(int k, int m, float radius = ClockRadius)
        {
            var t = 2f * Mathf.PI * k / m;
            return Center + new Vector2(Mathf.Sin(t), Mathf.Cos(t)) * radius;
        }

        /// <summary>上付きの指数。</summary>
        private static string Sup(int e) => "<sup>" + e + "</sup>";

        private void Clock(int m)
        {
            Board.Ring("Clock", Center, ClockRadius, DiagramStage.Faint, 0.02f);
            var skip = m <= AllNumbers ? 1 : 5;
            for (var k = 0; k < m; k++)
            {
                Board.Disc("Tick_" + k, Point(k, m), m <= AllNumbers ? 0.045f : 0.028f, DiagramStage.Faint);
                if (k % skip == 0 && (k == 0 || m - k >= skip * 0.6f)) Board.Text("Number_" + k, k.ToString(), Point(k, m, ClockRadius + 0.21f), m <= 12 ? 0.24f : 0.18f);
            }
            Board.Text("Modulus", "mod " + m, Center, 0.22f, DiagramStage.Faint);
        }

        private void Lines(float x, float top, float gap, float height, params (string name, string text, Color color)[] lines)
        {
            for (var i = 0; i < lines.Length; i++) Board.Text(lines[i].name, lines[i].text, new Vector2(x, top - gap * i), height, lines[i].color, TextAlignmentOptions.Left, 2.65f - x);
        }

        private void Remainder(ModularResult r, bool answers)
        {
            Clock(r.M);
            string a = ModularLesson.N(r.A), b = ModularLesson.N(r.B);
            if (!answers)
            {
                Lines(0.55f, 0.35f, 0.5f, 0.26f, ("GivenA", "a = " + a, DiagramStage.Orange));
                // 1 つの数だけの問題では、同じ数を 2 回書かない
                if (r.A != r.B) Lines(0.55f, -0.15f, 0.5f, 0.26f, ("GivenB", "b = " + b, DiagramStage.Sky));
                return;
            }
            // 同じ所に来たら、a の丸を小さくして両方見せる
            Board.Disc("RemainderB", Point(r.RemainderB, r.M), 0.14f, DiagramStage.Sky, 2);
            Board.Disc("RemainderA", Point(r.RemainderA, r.M), r.Congruent ? 0.08f : 0.14f, DiagramStage.Orange, 3);
            string Div(string x, int n, int rest) => x + " = " + ModularLesson.P(Integers.Quotient(n, r.M)) + " × " + r.M + " + " + rest;
            Lines(0.45f, 0.85f, 0.42f, 0.22f, ("DivideA", Div(a, r.A, r.RemainderA), DiagramStage.Orange), ("DivideB", Div(b, r.B, r.RemainderB), DiagramStage.Sky), ("Space", " ", DiagramStage.Ink),
                ("Congruent", a + (r.Congruent ? " ≡ " : " ≢ ") + b + " (mod " + r.M + ")", DiagramStage.Ink));
        }

        private void Euclid(ModularResult r, bool answers)
        {
            Board.Text("Title", "gcd(" + ModularLesson.N(r.A) + ", " + ModularLesson.N(r.B) + ")" + (answers ? " = " + r.Gcd : ""), new Vector2(0f, 1.80f), 0.28f, DiagramStage.Mark);
            if (!answers) return;
            var h = Mathf.Min(0.36f, 2.7f / Mathf.Max(1, r.Steps.Count));
            for (var i = 0; i < r.Steps.Count; i++)
            {
                var s = r.Steps[i];
                var y = 1.35f - h * i;
                var last = s.Remainder == 0;
                // 割る数と余りが、次の段の左へ移る
                foreach (var (name, text, x, color) in new[] { ("A", s.A.ToString(), -1.9f, DiagramStage.Ink), ("Eq", "=", -1.35f, DiagramStage.Faint), ("Q", s.Quotient.ToString(), -0.85f, DiagramStage.Faint), ("Times", "×", -0.35f, DiagramStage.Faint),
                             ("B", s.B.ToString(), 0.25f, last ? DiagramStage.Mark : DiagramStage.Sky), ("Plus", "+", 0.85f, DiagramStage.Faint), ("R", s.Remainder.ToString(), 1.4f, last ? DiagramStage.Faint : DiagramStage.Orange) })
                    Board.Text("Step_" + i + "_" + name, text, new Vector2(x, y), h * 0.72f, color);
            }
            Board.Text("Extended", ModularLesson.P(r.A) + " × " + ModularLesson.P(r.X) + " + " + ModularLesson.P(r.B) + " × " + ModularLesson.P(r.Y) + " = " + r.Gcd, new Vector2(0f, -1.75f), 0.25f, maxWidth: 5.2f);
        }

        private void Linear(ModularResult r, bool answers)
        {
            Clock(r.M);
            Board.Text("Equation", ModularLesson.N(r.A) + "x ≡ " + ModularLesson.N(r.B) + " (mod " + r.M + ")", new Vector2(0f, 1.80f), 0.27f, DiagramStage.Mark, maxWidth: 5.2f);
            if (!answers) return;
            foreach (var x in r.Solutions) Board.Disc("Solution_" + x, Point(x, r.M), r.M <= AllNumbers ? 0.13f : 0.07f, DiagramStage.Good, 3);
            // x = 0, 1, 2, … に a を掛けた余り（b の余りと同じになる所が解）
            Board.Text("TableName", Lab.Text("board.table"), new Vector2(1.45f, 1.42f), 0.18f, DiagramStage.Faint);
            const int perColumn = 15;
            var columns = (r.M + perColumn - 1) / perColumn;
            float w = Mathf.Min(0.8f, 2.4f / columns), h = 0.205f;
            for (var x = 0; x < r.M; x++)
            {
                var at = new Vector2(1.45f + w * (x / perColumn - (columns - 1) / 2f), 1.17f - h * (x % perColumn));
                Cell("Row_" + x, x + " → " + Integers.Mod((long)r.A * x, r.M), at, new Vector2(w, h), r.Solutions.Contains(x) ? DiagramStage.Good : DiagramStage.Cell, 0.155f);
            }
        }

        private void Power(ModularResult r, bool answers)
        {
            Clock(r.M);
            Board.Text("Equation", ModularLesson.P(r.A) + Sup(r.E) + " mod " + r.M + (answers ? " = " + r.Power : ""), new Vector2(0f, 1.80f), 0.27f, DiagramStage.Mark, maxWidth: 5.2f);
            if (!answers) return;
            // a を 1 回掛けるごとの動き。前に来た所へ戻ったら、あとは同じ繰り返し
            var powers = Integers.Powers(r.A, r.M, System.Math.Min(r.E, r.M) + 1);
            var seen = new HashSet<int> { powers[0] };
            for (var i = 1; i < powers.Count; i++)
            {
                Board.Arrow("Move_" + i, Point(powers[i - 1], r.M), Point(powers[i], r.M), DiagramStage.Sky, 0.022f, 0.06f, 0.07f);
                if (!seen.Add(powers[i])) break;
            }
            Board.Disc("Start", Point(powers[0], r.M), 0.08f, DiagramStage.Sky, 2);
            Board.Disc("Result", Point(r.Power, r.M), 0.13f, DiagramStage.Orange, 2);
            Board.Text("TableName", Lab.Text("board.square"), new Vector2(1.5f, 1.30f), 0.19f, DiagramStage.Faint);
            for (var i = 0; i < r.Squares.Count; i++)
            {
                var s = r.Squares[i];
                var y = 0.95f - 0.36f * i;
                Cell("Square_" + i, ModularLesson.P(r.A) + Sup(1 << s.Bit) + " ≡ " + s.Square, new Vector2(1.25f, y), new Vector2(1.45f, 0.34f), s.Used ? DiagramStage.On : DiagramStage.Cell, 0.21f);
                if (s.Used) Board.Text("Used_" + i, Lab.Text("board.use"), new Vector2(2.3f, y), 0.18f, DiagramStage.Mark);
            }
        }
    }
}
