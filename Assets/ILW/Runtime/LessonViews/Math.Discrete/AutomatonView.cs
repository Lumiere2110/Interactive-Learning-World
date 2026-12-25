using System.Collections.Generic;
using System.Linq;
using ILW.DiagramBoard;
using ILW.Learning.Core;
using ILW.LearningUI;
using ILW.Lessons.Math.Discrete;
using ILW.Models.Math.Languages;
using TMPro;
using UnityEngine;

namespace ILW.LessonViews.Math.Discrete
{
    /// <summary>「オートマトンと形式言語」の図：状態遷移図と読む文字列、部分集合の表、導出木。</summary>
    [LessonView(AutomatonLesson.IdText)]
    public sealed class AutomatonView : DiscreteView
    {
        private static readonly Color Dark = new Color(0.08f, 0.10f, 0.14f);

        protected override void Draw(object result, bool answers)
        {
            var r = (AutomatonResult)result;
            Board.Clear();
            if (r.Case == AutomatonCase.Grammar) { Tree(r, answers); return; }
            if (r.Case == AutomatonCase.Subset) { Subset(r, answers); return; }
            Tape(r, answers);
            var m4 = r.Shown.StateCount == 4; // 曲がる矢印が高くなるので、少し小さくする
            Machine(r.Shown, answers ? r.Trace[r.Read] : 0, new Vector2(0f, m4 ? 0f : -0.12f), m4 ? 0.9f : 1f, r.Shown.StateCount == 2 ? 2.2f : r.Shown.StateCount == 3 ? 1.7f : 1.25f);
            if (r.Expression != null) Board.Text("Expression", r.Expression + "（" + Lab.Text("board.least") + "）", new Vector2(0f, -1.52f), 0.22f, DiagramStage.Faint, maxWidth: 5.2f);
            else if (answers) Board.Text("Now", Lab.Text("board.now") + " " + AutomatonLesson.SetText(r.Trace[r.Read]), new Vector2(0f, -1.52f), 0.22f, DiagramStage.Mark, maxWidth: 5.2f);
            if (answers && r.Read == r.Word.Length) Board.Text("Verdict", Lab.Text(r.Accepted ? "board.accept" : "board.reject"), new Vector2(0f, -1.85f), 0.27f, r.Accepted ? DiagramStage.Good : DiagramStage.Bad);
        }

        private void Tape(AutomatonResult r, bool answers)
        {
            const float size = 0.38f;
            Board.Text("WordName", Lab.Text("board.word"), new Vector2(-2.68f, 1.80f), 0.18f, DiagramStage.Faint, TextAlignmentOptions.Left, 0.9f);
            if (r.Word == "") { Board.Text("Word_empty", "ε", new Vector2(0f, 1.80f), 0.27f); return; }
            float X(int i) => size * (i - (r.Word.Length - 1) / 2f);
            for (var i = 0; i < r.Word.Length; i++) Cell("Word_" + i, r.Word[i].ToString(), new Vector2(X(i), 1.80f), Vector2.one * size, answers && i < r.Read ? DiagramStage.On : DiagramStage.Cell, 0.24f);
            var next = answers ? r.Read : 0;
            if (next < r.Word.Length) Board.Arrow("Pointer", new Vector2(X(next), 1.38f), new Vector2(X(next), 1.60f), DiagramStage.Mark, 0.025f);
        }

        /// <summary>
        /// 状態を横に並べた図。前へ進む矢印は上、戻る矢印は下に曲げ、自分に戻る矢印は状態の上に付ける。k は全体の大きさ、gap は状態の間。
        /// </summary>
        private void Machine(Nfa m, int lit, Vector2 center, float k, float gap)
        {
            float r = 0.26f * k, line = Mathf.Max(0.016f, 0.026f * k), letter = Mathf.Max(0.13f, 0.2f * k);
            Vector2 At(int q) => center + new Vector2(gap * (q - (m.StateCount - 1) / 2f) + 0.12f * k, 0f);
            Board.Path("Start", new[] { At(0) + Vector2.left * (r + 0.36f * k), At(0) + Vector2.left * (r + 0.02f) }, DiagramStage.Faint, line);
            for (var a = 0; a < m.StateCount; a++)
                for (var b = 0; b < m.StateCount; b++)
                {
                    var symbols = string.Join(",", "01ε".Where(c => (m.Targets(a, c) >> b & 1) != 0));
                    if (symbols == "") continue;
                    var name = "Move_" + a + "_" + b;
                    if (a == b)
                    {
                        var c = At(a) + Vector2.up * (r + 0.13f * k);
                        var points = Enumerable.Range(0, 25).Select(i => { var t = Mathf.Lerp(-55f, 235f, i / 24f) * Mathf.Deg2Rad; return c + new Vector2(Mathf.Cos(t), Mathf.Sin(t)) * (0.2f * k); }).ToList();
                        Board.Path(name, points, DiagramStage.Ink, line);
                        Board.Text(name + "_text", symbols, c + Vector2.up * (0.2f * k + letter * 0.62f), letter, DiagramStage.Mark);
                        continue;
                    }
                    var far = Mathf.Abs(b - a);
                    // 2 つ以上先へ進む矢印は、途中の状態の輪と文字をまたぐ高さにする
                    var peak = k * (b > a ? far == 1 ? 0.14f : far == 2 ? 0.98f : 1.28f : -(far == 1 ? 0.24f : far == 2 ? 0.80f : 1.20f));
                    Vector2 from = At(a), to = At(b), mid = (from + to) / 2f + Vector2.up * (peak * 2f);
                    var curve = Enumerable.Range(0, 41).Select(i => { var t = i / 40f; return (1 - t) * (1 - t) * from + 2 * t * (1 - t) * mid + t * t * to; }).Where(p => (p - from).magnitude > r + 0.005f && (p - to).magnitude > r + 0.025f * k).ToList();
                    Board.Path(name, curve, DiagramStage.Ink, line);
                    Board.Text(name + "_text", symbols, (from + to) / 2f + Vector2.up * (peak + Mathf.Sign(peak) * letter * 0.68f), letter, DiagramStage.Mark);
                }
            for (var q = 0; q < m.StateCount; q++)
            {
                var on = (lit >> q & 1) != 0;
                Board.Disc("State_" + q, At(q), r, on ? DiagramStage.Mark : DiagramStage.On, 2);
                if ((m.AcceptMask >> q & 1) != 0) Board.Ring("Accept_" + q, At(q), r * 0.80f, on ? Dark : DiagramStage.Ink, Mathf.Max(0.014f, 0.028f * k), 3);
                Board.Text("State_" + q + "_text", AutomatonLesson.Q(q), At(q), Mathf.Max(0.12f, 0.2f * k), on ? Dark : DiagramStage.Ink);
            }
        }

        private void Subset(AutomatonResult r, bool answers)
        {
            var size = new[] { 0.8f, 0.8f, 0.8f, 0.72f, 0.62f }[r.Nfa.StateCount];
            Machine(r.Nfa, 0, new Vector2(-1.38f, -0.1f), size, new[] { 0f, 0f, 1.35f, 0.86f, 0.66f }[r.Nfa.StateCount]);
            var d = r.Dfa;
            var h = Mathf.Min(0.40f, 3.8f / (d.StateCount + 1));
            float[] widths = { 0.92f, 0.82f, 0.82f };
            void Row(string name, float y, string[] cells, Color color)
            {
                var x = 0.16f;
                for (var i = 0; i < 3; i++) { Cell(name + "_" + i, cells[i], new Vector2(x + widths[i] / 2f, y), new Vector2(widths[i], h), i == 0 ? color : name == "Head" ? DiagramStage.On : DiagramStage.Cell, h * 0.5f); x += widths[i]; }
            }
            var top = Mathf.Min(1.72f, h * (d.StateCount + 1) / 2f);
            Row("Head", top, new[] { Lab.Text("board.from"), "0", "1" }, DiagramStage.On);
            if (!answers) { Board.Text("Unknown", "?", new Vector2(1.43f, top - 0.6f), 0.4f, DiagramStage.Faint); return; }
            string Set(int i) => AutomatonLesson.SetText(d.Sources[i]);
            for (var i = 0; i < d.StateCount; i++) Row("Set_" + i, top - h * (i + 1), new[] { (i == 0 ? "→ " : "") + Set(i), Set(d.Next(i, '0')), Set(d.Next(i, '1')) }, d.IsAccepting(i) ? DiagramStage.Good : DiagramStage.Cell);
        }

        private void Tree(AutomatonResult r, bool answers)
        {
            Board.Text("Word", r.Text, new Vector2(answers ? -1f : 0f, 1.85f), 0.25f, DiagramStage.Mark, maxWidth: 3.2f);
            if (!answers)
            {
                Board.Text("RulesName", Lab.Text("board.rules"), new Vector2(0f, 0.85f), 0.2f, DiagramStage.Faint);
                var rules = AutomatonLesson.RulesText(r.GrammarIndex).Split('\n');
                for (var i = 0; i < rules.Length; i++) Board.Text("Rule_" + i, rules[i], new Vector2(0f, 0.35f - 0.45f * i), 0.32f, maxWidth: 5.2f);
                return;
            }
            int Leaves(ParseNode n) => n.Children.Count == 0 ? 1 : n.Children.Sum(Leaves);
            int Depth(ParseNode n) => n.Rule < 0 ? 0 : 1 + (n.Children.Count == 0 ? 1 : n.Children.Max(Depth));
            float down = Mathf.Min(0.62f, 3.35f / Mathf.Max(1, Depth(r.Tree))), gap = Mathf.Min(0.62f, 3.3f / Leaves(r.Tree)), letter = Mathf.Min(0.26f, down * 0.55f, gap * 0.75f);
            var count = Leaves(r.Tree);
            var next = 0;
            var id = 0;
            Vector2 Node(ParseNode n, int depth)
            {
                var me = id++;
                var y = 1.45f - down * depth;
                var spots = n.Children.Select(c => Node(c, depth + 1)).ToList();
                var at = new Vector2(spots.Count > 0 ? (spots[0].x + spots[spots.Count - 1].x) / 2f : -1f + gap * (next++ - (count - 1) / 2f), y);
                if (n.Rule >= 0 && spots.Count == 0)
                {
                    spots.Add(at + Vector2.down * down);
                    Board.Text("Empty_" + me, "ε", spots[0], letter, DiagramStage.Faint);
                }
                for (var i = 0; i < spots.Count; i++)
                {
                    var d = (spots[i] - at).normalized * (letter * 0.62f);
                    Board.Line("Branch_" + me + "_" + i, at + d, spots[i] - d, DiagramStage.Faint, 0.016f);
                }
                Board.Text((n.Rule < 0 ? "Leaf_" : "Node_") + me, n.Symbol.ToString(), at, letter, n.Rule < 0 ? DiagramStage.Mark : DiagramStage.Ink);
                return at;
            }
            Node(r.Tree, 0);
            Board.Text("DerivationName", Lab.Text("board.derivation"), new Vector2(0.95f, 1.85f), 0.18f, DiagramStage.Faint, TextAlignmentOptions.Left, 1.7f);
            var rows = Grammar.LeftmostDerivation(r.Tree);
            var h = Mathf.Min(0.32f, 3.4f / rows.Count);
            for (var i = 0; i < rows.Count; i++) Board.Text("Derivation_" + i, (i == 0 ? "" : "⇒ ") + (rows[i] == "" ? "ε" : rows[i]), new Vector2(0.95f, 1.50f - h * i), Mathf.Min(0.2f, h * 0.78f), null, TextAlignmentOptions.Left, 1.72f);
        }
    }
}
