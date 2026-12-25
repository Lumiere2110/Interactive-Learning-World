using System.Collections.Generic;
using System.Linq;
using ILW.DiagramBoard;
using ILW.Learning.Core;
using ILW.LearningUI;
using ILW.Lessons.Math.Discrete;
using ILW.Models.Math.Counting;
using TMPro;
using UnityEngine;

namespace ILW.LessonViews.Math.Discrete
{
    /// <summary>「場合の数と数え上げ」の図：樹形図・書き出し・パスカルの三角形・ベン図・箱。</summary>
    [LessonView(CountingLesson.IdText)]
    public sealed class CountingView : DiscreteView
    {
        /// <summary>樹形図にする葉の数の上限（多いと字が小さくなるので、並べた書き出しにする）。</summary>
        public const int TreeLimit = 21;
        private static readonly Color Dark = new Color(0.08f, 0.10f, 0.14f);

        private static string Letters(IEnumerable<int> items) => string.Concat(items.Select(i => (char)('a' + i)));

        protected override void Draw(object result, bool answers)
        {
            var r = (CountingResult)result;
            Board.Clear();
            if (r.Case == CountingCase.Inclusion) Venn(r.Union, answers);
            else if (r.Case == CountingCase.Pigeonhole) Boxes(r, answers);
            else if (r.Pascal) Pascal(r, answers);
            else if (!answers) Elements(r);
            else if (r.List == null) Board.Text("Many", Lab.Text("board.many"), Vector2.zero, 0.3f);
            else if (r.List.Count == 0) Board.Text("Zero", Lab.Text("board.zero"), Vector2.zero, 0.3f);
            else if (r.R >= 1 && r.R <= 5 && r.List.Count <= TreeLimit) Tree(r);
            else List(r);
        }

        private void Title(string text) => Board.Text("Title", text, new Vector2(0f, 1.86f), 0.22f, DiagramStage.Faint);

        /// <summary>選ぶ前の要素と、選ぶ数だけのます。</summary>
        private void Elements(CountingResult r)
        {
            var gap = Mathf.Min(0.6f, 5f / r.N);
            for (var i = 0; i < r.N; i++)
            {
                var at = new Vector2(gap * (i - (r.N - 1) / 2f), 0.7f);
                Board.Disc("Element_" + i, at, gap * 0.4f, DiagramStage.On);
                Board.Text("Element_" + i + "_text", Letters(new[] { i }), at, gap * 0.5f);
            }
            for (var i = 0; i < r.R; i++) Board.Frame("Slot_" + i, new Vector2(Mathf.Min(0.6f, 5f / r.R) * (i - (r.R - 1) / 2f), -0.6f), Vector2.one * Mathf.Min(0.48f, 4f / r.R), DiagramStage.Faint, 0.02f);
        }

        private void Tree(CountingResult r)
        {
            Title(Lab.Text("board.tree"));
            const float left = -2.5f, right = 1.7f, top = 1.55f, bottom = -1.95f;
            var h = Mathf.Min(0.42f, (top - bottom) / r.List.Count);
            var middle = (top + bottom) / 2f;
            float LeafY(int i) => middle + h * ((r.List.Count - 1) / 2f - i);
            float X(int depth) => Mathf.Lerp(left, right, depth / (float)r.R);
            var letter = Mathf.Min(0.24f, h * 0.85f);
            // 書き出しは頭の文字の順に並んでいるので、同じ頭を持つ続きの行が 1 つの枝になる
            Vector2 Branch(int from, int to, int depth)
            {
                float yFrom = 0f, yTo = 0f;
                var children = new List<(Vector2 at, int item)>();
                if (depth == r.R) return new Vector2(X(depth), LeafY(from));
                for (var i = from; i < to;)
                {
                    var j = i;
                    while (j < to && r.List[j][depth] == r.List[i][depth]) j++;
                    children.Add((Branch(i, j, depth + 1), r.List[i][depth]));
                    i = j;
                }
                yFrom = children[0].at.y; yTo = children[children.Count - 1].at.y;
                var at = new Vector2(X(depth), (yFrom + yTo) / 2f);
                foreach (var (c, item) in children)
                {
                    Board.Line("Branch_" + from + "_" + depth + "_" + item, at + Vector2.right * (depth == 0 ? 0f : letter * 0.55f), c - Vector2.right * (letter * 0.55f), DiagramStage.Faint, 0.014f);
                    Board.Text("Item_" + from + "_" + depth + "_" + item, Letters(new[] { item }), c, letter);
                }
                return at;
            }
            Branch(0, r.List.Count, 0);
            for (var i = 0; i < r.List.Count; i++) Board.Text("Leaf_" + i, Letters(r.List[i]), new Vector2(right + 0.3f, LeafY(i)), letter, DiagramStage.Mark, TextAlignmentOptions.Left);
        }

        private void List(CountingResult r)
        {
            Title(Lab.Text("board.list"));
            if (r.R == 0) { Board.Text("Nothing", "（ ）", Vector2.zero, 0.3f); return; }
            // 字の大きさを、全部が収まるまで小さくする。1 列を 1 つの文字の部品にして、部品の数を減らす
            float letter = 0.30f, width = 0f;
            int rows = 1, columns = 1;
            for (; letter > 0.06f; letter -= 0.01f)
            {
                width = letter * (0.64f * r.R + 0.9f);
                rows = Mathf.FloorToInt(3.5f / (letter * 1.45f));
                columns = (r.List.Count + rows - 1) / rows;
                if (columns * width <= 5.3f) break;
            }
            rows = Mathf.Min(rows, r.List.Count);
            for (var c = 0; c < columns; c++)
            {
                var lines = Enumerable.Range(c * rows, rows).Select(i => i < r.List.Count ? Letters(r.List[i]) : "\u00A0");
                Board.Text("Column_" + c, string.Join("\n", lines), new Vector2(width * (c - (columns - 1) / 2f), -0.2f), letter);
            }
        }

        private void Pascal(CountingResult r, bool answers)
        {
            Title(Lab.Text("board.pascal"));
            float h = Mathf.Min(0.42f, 3.5f / (r.N + 1)), w = Mathf.Min(0.62f, 5.3f / (r.N + 1));
            for (var n = 0; n <= r.N; n++)
                for (var k = 0; k <= n; k++)
                {
                    var here = n == r.N && k == r.R;
                    var parent = n == r.N - 1 && (k == r.R || k == r.R - 1);
                    var at = new Vector2(w * (k - n / 2f), 1.45f - h * n);
                    Cell("P_" + n + "_" + k, here && !answers ? "?" : Combinatorics.Combinations(n, k).ToString(), at, new Vector2(w, h), here ? DiagramStage.Mark : parent ? DiagramStage.Orange : DiagramStage.Cell, Mathf.Min(h * 0.7f, 0.24f), here ? Dark : (Color?)null);
                }
        }

        private void Venn(MultiplesUnion u, bool answers)
        {
            const float radius = 1.12f;
            var centers = new[] { new Vector2(-0.6f, 0.42f), new Vector2(0.6f, 0.42f), new Vector2(0f, -0.62f) };
            var colors = new[] { DiagramStage.Orange, DiagramStage.Sky, DiagramStage.Good };
            var names = new[] { new Vector2(-1.75f, 1.82f), new Vector2(1.75f, 1.82f), new Vector2(-1.75f, -1.55f) };
            for (var i = 0; i < 3; i++)
            {
                Board.Ring("Circle_" + i, centers[i], radius, colors[i], 0.045f);
                Board.Text("Name_" + i, "ABC"[i] + "：" + u.Of[i] + " の倍数", names[i], 0.22f, colors[i]);
            }
            var at = new Dictionary<int, Vector2>
            {
                { 1, new Vector2(-1.12f, 0.72f) }, { 2, new Vector2(1.12f, 0.72f) }, { 4, new Vector2(0f, -1.22f) }, { 3, new Vector2(0f, 0.92f) }, { 6, new Vector2(0.68f, -0.28f) }, { 5, new Vector2(-0.68f, -0.28f) }, { 7, new Vector2(0f, 0.06f) },
            };
            var n = u.Regions();
            foreach (var kv in at) Board.Text("Region_" + kv.Key, answers ? n[kv.Key].ToString() : "?", kv.Value, 0.27f);
            Board.Text("Outside", Lab.Text("board.outside").Replace("{n}", answers ? n[0].ToString() : "?"), new Vector2(1.75f, -1.55f), 0.22f, DiagramStage.Faint);
        }

        private void Boxes(CountingResult r, bool answers)
        {
            Title(Lab.Text("board.boxes"));
            float slot = 5.3f / r.Boxes, w = Mathf.Min(1.2f, slot * 0.9f);
            const float height = 2.9f, bottom = -1.75f;
            for (var b = 0; b < r.Boxes; b++)
            {
                var x = slot * (b - (r.Boxes - 1) / 2f);
                var count = r.Items / r.Boxes + (b < r.Items % r.Boxes ? 1 : 0);
                Board.Frame("Box_" + b, new Vector2(x, bottom + height / 2f), new Vector2(w, height), answers && count == r.Least ? DiagramStage.Mark : DiagramStage.Faint, 0.03f);
                if (!answers || count == 0) continue;
                // 全部入る、いちばん大きい丸にする
                var best = (size: 0f, columns: 1);
                for (var c = 1; c <= count; c++)
                {
                    var size = Mathf.Min((w - 0.08f) / c, (height - 0.1f) / ((count + c - 1) / c), 0.45f);
                    if (size > best.size + 1e-4f) best = (size, c);
                }
                for (var i = 0; i < count; i++)
                    Board.Disc("Item_" + b + "_" + i, new Vector2(x + best.size * (i % best.columns - (best.columns - 1) / 2f), bottom + 0.05f + best.size * (i / best.columns + 0.5f)), best.size * 0.42f, DiagramStage.Sky);
                Board.Text("Count_" + b, count.ToString(), new Vector2(x, 1.38f), 0.24f, count == r.Least ? DiagramStage.Mark : DiagramStage.Ink);
            }
        }
    }
}
