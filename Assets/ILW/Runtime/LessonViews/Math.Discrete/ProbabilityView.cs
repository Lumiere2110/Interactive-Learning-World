using ILW.DiagramBoard;
using ILW.Learning.Core;
using ILW.LearningUI;
using ILW.Lessons.Math.Discrete;
using ILW.Models.Math.Numbers;
using ILW.Models.Math.Probability;
using TMPro;
using UnityEngine;

namespace ILW.LessonViews.Math.Discrete
{
    /// <summary>「離散確率とベイズの定理」の図：面積図（横の幅 × 縦の割合）・陽性の人の内わけ・二項分布の棒。</summary>
    [LessonView(ProbabilityLesson.IdText)]
    public sealed class ProbabilityView : DiscreteView
    {
        private static readonly Color Pale = new Color(0.48f, 0.30f, 0.22f);

        protected override void Draw(object result, bool answers)
        {
            var r = (ProbabilityResult)result;
            Board.Clear();
            if (r.Case == ProbabilityCase.Test) Test(r, answers);
            else if (r.Case == ProbabilityCase.Events) Events(r, answers);
            else Binomial(r, answers);
        }

        private void Label(string name, string text, float x, float y, float height, Color? color = null, float width = 2.6f) => Board.Text(name, text, new Vector2(x, y), height, color, TextAlignmentOptions.Left, width);

        /// <summary>左の列が A、右の列が A でない。どちらの列も、上が B、下が B でない。幅 0・高さ 0 の四角は描かない。</summary>
        private void Mosaic(JointTable t, Rect area)
        {
            var a = (float)t.A.ToDouble();
            void Column(string name, float x0, float x1, Ratio? share, Color up, Color down)
            {
                if (share == null || x1 <= x0) return;
                // とても細い列も、線として見えるようにする
                var width = Mathf.Max(0.014f, x1 - x0);
                var h = area.height * (float)share.Value.ToDouble();
                var x = Mathf.Min(x0 + width / 2f, area.xMax - width / 2f);
                if (h > 0f) Board.Box(name + "_up", new Vector2(x, area.yMax - h / 2f), new Vector2(width, h), up);
                if (h < area.height) Board.Box(name + "_down", new Vector2(x, area.yMin + (area.height - h) / 2f), new Vector2(width, area.height - h), down);
            }
            var split = Mathf.Lerp(area.xMin, area.xMax, a);
            Column("NotA", split, area.xMax, t.BGivenNotA, DiagramStage.Sky, DiagramStage.Cell);
            Column("A", area.xMin, split, t.BGivenA, DiagramStage.Orange, Pale);
            Board.Frame("Border", area.center, area.size, DiagramStage.Faint, 0.014f);
        }

        private static string People(Ratio share) => ((long)(share * ProbabilityLesson.People).Numerator).ToString("#,0", System.Globalization.CultureInfo.InvariantCulture);

        private void Test(ProbabilityResult r, bool answers)
        {
            var t = r.Table;
            Mosaic(t, Rect.MinMaxRect(-2.65f, -1.25f, -0.35f, 1.75f));
            Board.Text("Width", Lab.Text("board.width").Replace("{p}", "P(" + Lab.Text("board.sick") + ") = " + ProbabilityLesson.Pct(t.A)), new Vector2(-1.5f, 1.91f), 0.15f, DiagramStage.Faint, maxWidth: 2.4f);
            var key = new[] { (Lab.Text("board.sick") + "・" + Lab.Text("board.positive"), DiagramStage.Orange), (Lab.Text("board.sick") + "・" + Lab.Text("board.negative"), Pale), (Lab.Text("board.well") + "・" + Lab.Text("board.positive"), DiagramStage.Sky), (Lab.Text("board.well") + "・" + Lab.Text("board.negative"), DiagramStage.Cell) };
            for (var i = 0; i < 4; i++)
            {
                var at = new Vector2(i % 2 == 0 ? -2.58f : -1.27f, i < 2 ? -1.46f : -1.74f);
                Board.Box("Key_" + i, at, Vector2.one * 0.13f, key[i].Item2);
                Label("Key_" + i + "_text", key[i].Item1, at.x + 0.11f, at.y, 0.145f, width: 1.05f);
            }
            string Of(Ratio x) => Lab.Text("board.people").Replace("{n}", answers ? People(x) : "?");
            Label("Sick", Lab.Text("board.sick") + "  " + Lab.Text("board.people").Replace("{n}", People(t.A)), 0.05f, 1.70f, 0.21f, DiagramStage.Orange);
            Label("Hit", Lab.Text("board.positive") + " " + Of(t.Both) + "、" + Lab.Text("board.negative") + " " + Of(t.OnlyA), 0.05f, 1.43f, 0.18f);
            Label("Well", Lab.Text("board.well") + "  " + Lab.Text("board.people").Replace("{n}", People(Ratio.One - t.A)), 0.05f, 1.06f, 0.21f, DiagramStage.Sky);
            Label("Alarm", Lab.Text("board.positive") + " " + Of(t.OnlyB) + "、" + Lab.Text("board.negative") + " " + Of(t.Neither), 0.05f, 0.79f, 0.18f);
            Label("InsideName", Lab.Text("board.inside"), 0.05f, 0.35f, 0.19f, DiagramStage.Faint);
            if (!answers) { Board.Frame("Inside_unknown", new Vector2(1.35f, 0.05f), new Vector2(2.6f, 0.26f), DiagramStage.Faint, 0.014f); Board.Text("Inside_unknown_text", "?", new Vector2(1.35f, 0.05f), 0.2f); return; }
            for (var i = 1; i < r.Chain.Count; i++)
            {
                var y = 0.05f - 0.42f * (i - 1);
                var w = 1.45f * (float)r.Chain[i].ToDouble();
                if (w > 0f) Board.Box("Inside_" + i + "_yes", new Vector2(0.05f + w / 2f, y), new Vector2(w, 0.24f), DiagramStage.Orange);
                if (w < 1.45f) Board.Box("Inside_" + i + "_no", new Vector2(0.05f + w + (1.45f - w) / 2f, y), new Vector2(1.45f - w, 0.24f), DiagramStage.Sky);
                Label("Inside_" + i + "_text", Lab.Text("board.nth").Replace("{n}", i.ToString()) + " " + ProbabilityLesson.Pct(r.Chain[i]), 1.56f, y, 0.17f, DiagramStage.Mark, 1.17f);
            }
        }

        private void Events(ProbabilityResult r, bool answers)
        {
            var t = r.Table;
            var area = Rect.MinMaxRect(-2.1f, -1.6f, 1.0f, 1.5f);
            Mosaic(t, area);
            var split = Mathf.Lerp(area.xMin, area.xMax, (float)t.A.ToDouble());
            void Top(string name, string text, float from, float to) { if (to - from > 0.12f) Board.Text(name, text, new Vector2((from + to) / 2f, 1.68f), 0.2f, maxWidth: to - from); }
            Top("NameA", Lab.Text("board.a"), area.xMin, split);
            Top("NameNotA", Lab.Text("board.nota"), split, area.xMax);
            void Share(string name, Ratio? given, Ratio up, Ratio down, float from, float to)
            {
                if (given == null) return;
                var h = area.height * (float)given.Value.ToDouble();
                if (h > 0.2f) Board.Text(name + "_upText", up.ToString(), new Vector2((from + to) / 2f, area.yMax - h / 2f), 0.22f, maxWidth: (to - from) * 0.9f);
                if (area.height - h > 0.2f) Board.Text(name + "_downText", down.ToString(), new Vector2((from + to) / 2f, area.yMin + (area.height - h) / 2f), 0.22f, maxWidth: (to - from) * 0.9f);
            }
            Share("A", t.BGivenA, t.Both, t.OnlyA, area.xMin, split);
            Share("NotA", t.BGivenNotA, t.OnlyB, t.Neither, split, area.xMax);
            Board.Text("NameB", Lab.Text("board.b"), new Vector2(-2.4f, 1.2f), 0.2f, maxWidth: 0.55f);
            Board.Text("NameNotB", Lab.Text("board.notb"), new Vector2(-2.4f, -1.3f), 0.2f, maxWidth: 0.55f);
            // 全体での B の割合。独立なら、左右の境目がこの線にそろう
            var level = area.yMax - area.height * (float)t.B.ToDouble();
            Board.Line("LevelB", new Vector2(area.xMin - 0.08f, level), new Vector2(area.xMax + 0.12f, level), DiagramStage.Mark, 0.025f, 3);
            Label("LevelB_text", "P(B) = " + t.B, area.xMax + 0.18f, level, 0.18f, DiagramStage.Mark, 1.45f);
            var y = level > 0f ? -0.75f : 1.1f;
            foreach (var (name, text) in new[] { ("GivenAB", "P(A | B) = " + (answers ? t.AGivenB?.ToString() ?? "–" : "?")), ("GivenBA", "P(B | A) = " + (answers ? t.BGivenA?.ToString() ?? "–" : "?")) }) { Label(name, text, area.xMax + 0.18f, y, 0.18f, width: 1.45f); y -= 0.34f; }
        }

        private void Binomial(ProbabilityResult r, bool answers)
        {
            const float left = -2.45f, right = 2.45f, floor = -1.5f, height = 2.75f;
            Board.Line("Floor", new Vector2(left - 0.1f, floor), new Vector2(right + 0.1f, floor), DiagramStage.Faint);
            var step = (right - left) / (r.N + 1);
            float X(float k) => left + step * (k + 0.5f);
            var top = 0f;
            for (var k = 0; k <= r.N; k++) top = Mathf.Max(top, (float)r.Counts.Of(k).ToDouble());
            for (var k = 0; k <= r.N; k++)
            {
                if (r.N <= 12 || k % 2 == 0) Board.Text("Number_" + k, k.ToString(), new Vector2(X(k), floor - 0.18f), 0.2f, k == r.K ? DiagramStage.Mark : DiagramStage.Ink);
                if (!answers) continue;
                var h = height * (float)r.Counts.Of(k).ToDouble() / top;
                if (h > 0.004f) Board.Box("Bar_" + k, new Vector2(X(k), floor + h / 2f), new Vector2(step * 0.78f, h), k == r.K ? DiagramStage.Mark : DiagramStage.On);
            }
            if (!answers) { Board.Text("Unknown", "?", new Vector2(0f, 0.1f), 0.5f, DiagramStage.Faint); return; }
            var mean = (float)r.Counts.Mean.ToDouble();
            // 棒の上に書くと隣の棒に重なるので、平均の線と反対側の、棒より高い所に書く
            Board.Text("Bar_text", "P(X = " + r.K + ") = " + ProbabilityLesson.Pct(r.Counts.Of(r.K)), new Vector2(X(mean) > 0f ? -1.5f : 1.5f, 1.5f), 0.22f, DiagramStage.Mark, maxWidth: 2.4f);
            Board.Line("Mean", new Vector2(X(mean), floor), new Vector2(X(mean), 1.6f), DiagramStage.Orange, 0.018f, 3);
            Board.Text("Mean_text", Lab.Text("board.mean").Replace("{x}", ProbabilityLesson.Decimal(r.Counts.Mean)), new Vector2(Mathf.Clamp(X(mean), -2f, 2f), 1.78f), 0.2f, DiagramStage.Orange);
        }
    }
}
