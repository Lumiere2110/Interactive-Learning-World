using System.Linq;
using ILW.DiagramBoard;
using ILW.Learning.Core;
using ILW.LearningUI;
using ILW.Lessons.Math.Discrete;
using ILW.Models.Math.Information;
using TMPro;
using UnityEngine;

namespace ILW.LessonViews.Math.Discrete
{
    /// <summary>「情報量と符号理論」の図：ハフマン木と表、送った語・届いた語・検査のマス。</summary>
    [LessonView(CodeLesson.IdText)]
    public sealed class CodeView : DiscreteView
    {
        protected override void Draw(object result, bool answers)
        {
            var r = (CodeResult)result;
            Board.Clear();
            if (r.Case == CodeCase.Huffman) Huffman(r, answers); else Word(r, answers);
        }

        private void Huffman(CodeResult r, bool answers)
        {
            float[] widths = { 0.40f, 0.42f, 0.52f, 0.55f, 0.62f };
            var names = new[] { "symbol", "count", "p", "self", "code" }.Select(n => Lab.Text("board." + n)).ToArray();
            const float left = 0.18f, h = 0.40f;
            void Row(string name, float y, string[] cells, Color color, float letter)
            {
                var x = left;
                for (var i = 0; i < widths.Length; i++) { Cell(name + "_" + i, cells[i], new Vector2(x + widths[i] / 2f, y), new Vector2(widths[i], h), color, letter); x += widths[i]; }
            }
            Row("Head", 1.62f, names, DiagramStage.On, 0.15f);
            for (var i = 0; i < r.Used.Count; i++)
            {
                var s = r.Used[i];
                Row("Row_" + s, 1.62f - h * (i + 1), new[] { CodeLesson.Letter(s), r.Weights[s].ToString(), r.P(s).ToString(), answers ? Entropy.SelfInformation(r.P(s)).ToString("0.##") : "?", answers ? r.Code.Codes[s] : "?" }, DiagramStage.Cell, 0.18f);
            }
            var bottom = 1.62f - h * (r.Used.Count + 1) - 0.08f;
            Board.Text("H", "H = " + (answers ? CodeLesson.Bits(r.H) : "?"), new Vector2(left, bottom), 0.22f, DiagramStage.Mark, TextAlignmentOptions.Left, 2.5f);
            Board.Text("L", "L = " + (answers ? CodeLesson.Average(r) : "?"), new Vector2(left, bottom - 0.32f), 0.22f, DiagramStage.Ink, TextAlignmentOptions.Left, 2.5f);
            if (!answers) return;

            Board.Text("TreeName", Lab.Text("board.tree"), new Vector2(-1.35f, 1.86f), 0.17f, DiagramStage.Faint, maxWidth: 2.6f);
            int Depth(HuffmanNode n) => n.IsLeaf ? 0 : 1 + Mathf.Max(Depth(n.Zero), Depth(n.One));
            var down = Mathf.Min(0.78f, 3.1f / Mathf.Max(1, Depth(r.Code.Root)));
            var gap = Mathf.Min(0.75f, 2.35f / Mathf.Max(1, r.Used.Count - 1));
            var next = 0;
            Vector2 Node(HuffmanNode n, int depth, string code)
            {
                Vector2 at;
                var y = 1.42f - down * depth;
                if (n.IsLeaf) at = new Vector2(-1.35f + gap * (next++ - (r.Used.Count - 1) / 2f), y);
                else
                {
                    Vector2 a = Node(n.Zero, depth + 1, code + "0"), b = Node(n.One, depth + 1, code + "1");
                    at = new Vector2((a.x + b.x) / 2f, y);
                    foreach (var (to, bit) in new[] { (a, "0"), (b, "1") })
                    {
                        Board.Line("Branch_" + code + bit, at, to, DiagramStage.Faint);
                        Board.Text("Bit_" + code + bit, bit, Vector2.Lerp(at, to, 0.5f) + new Vector2(bit == "0" ? -0.11f : 0.11f, 0.04f), 0.18f, DiagramStage.Mark);
                    }
                }
                Board.Disc("Node_" + (n.IsLeaf ? CodeLesson.Letter(n.Symbol) : "in" + code), at, 0.165f, n.IsLeaf ? DiagramStage.On : DiagramStage.Cell);
                Board.Text("Node_" + code + "_text", n.IsLeaf ? CodeLesson.Letter(n.Symbol) : n.Weight.ToString(), at, 0.19f);
                return at;
            }
            Node(r.Code.Root, 0, "");
        }

        private void Word(CodeResult r, bool answers)
        {
            var parity = r.Case == CodeCase.Parity;
            const float size = 0.42f, left = -1.28f;
            Vector2 At(int place, float y) => new Vector2(left + size * (place - 0.5f), y);
            void Name(string name, string text, float y) => Board.Text(name, text, new Vector2(-2.68f, y), 0.2f, DiagramStage.Faint, TextAlignmentOptions.Left, 1.32f);
            bool Check(int place) => parity ? place == 5 : place == 1 || place == 2 || place == 4;
            void Row(string name, string word, float y, System.Func<int, Color> color)
            {
                for (var p = 1; p <= word.Length; p++) Cell(name + "_" + p, word[p - 1].ToString(), At(p, y), Vector2.one * size, color(p), 0.26f);
            }
            for (var p = 1; p <= r.Sent.Length; p++) Board.Text("Place_" + p, p.ToString(), At(p, 1.80f), 0.17f, Check(p) ? DiagramStage.Mark : DiagramStage.Faint);
            Name("SentName", Lab.Text("board.sent"), 1.45f);
            Row("Sent", r.Sent, 1.45f, p => Check(p) ? DiagramStage.Good : DiagramStage.On);
            Board.Box("Key_data", new Vector2(1.80f, 1.55f), Vector2.one * 0.13f, DiagramStage.On);
            Board.Text("Key_data_text", Lab.Text("board.data"), new Vector2(1.92f, 1.55f), 0.16f, null, TextAlignmentOptions.Left, 0.8f);
            Board.Box("Key_check", new Vector2(1.80f, 1.32f), Vector2.one * 0.13f, DiagramStage.Good);
            Board.Text("Key_check_text", Lab.Text("board.parity"), new Vector2(1.92f, 1.32f), 0.16f, null, TextAlignmentOptions.Left, 0.8f);
            Name("ReceivedName", Lab.Text("board.received"), 0.88f);
            Row("Received", r.Received, 0.88f, p => r.Flips.Contains(p) ? DiagramStage.Bad : DiagramStage.Cell);
            if (parity)
            {
                Board.Text("Ones", answers ? Lab.Text("board.ones").Replace("{n}", r.Received.Count(c => c == '1').ToString()) + "：" + Lab.Text(ErrorCodes.ParityHolds(r.Received) ? "word.even" : "word.odd") : "?", new Vector2(0f, 0.15f), 0.27f, answers ? ErrorCodes.ParityHolds(r.Received) ? DiagramStage.Good : DiagramStage.Bad : DiagramStage.Ink);
                if (answers) Board.Text("Verdict", Lab.Text("choice." + r.Verdict), new Vector2(0f, -0.55f), 0.3f, DiagramStage.Mark, maxWidth: 5.2f);
                return;
            }
            var y = 0.30f;
            foreach (var check in new[] { 1, 2, 4 })
            {
                Name("Check_" + check + "_name", Lab.Text("board.check").Replace("{p}", check.ToString()), y);
                foreach (var p in Enumerable.Range(1, 7))
                    if (Hamming74.Covered(check).Contains(p)) Cell("Check_" + check + "_" + p, r.Received[p - 1].ToString(), At(p, y), new Vector2(size, 0.38f), DiagramStage.Cell, 0.23f);
                var ok = (r.Syndrome & check) == 0;
                Board.Text("Check_" + check + "_text", answers ? Lab.Text(ok ? "word.even" : "word.odd") : "?", new Vector2(1.76f, y), 0.18f, !answers ? DiagramStage.Ink : ok ? DiagramStage.Sky : DiagramStage.Orange, TextAlignmentOptions.Left, 0.96f);
                y -= 0.42f;
            }
            if (!answers) return;
            Name("FixedName", Lab.Text("board.fixed"), -1.12f);
            Row("Fixed", r.Corrected, -1.12f, p => r.Syndrome == p ? DiagramStage.Good : DiagramStage.Cell);
            Board.Text("Verdict", Lab.Text("choice." + r.Verdict), new Vector2(0f, -1.68f), 0.27f, DiagramStage.Mark, maxWidth: 5.2f);
        }
    }
}
