using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Algo.Core;
using ILW.Lab.Content;
using ILW.Lab.Quiz;
using ILW.LearningUI;
using UnityEngine;
using UnityEngine.UI;

namespace ILW.Lab.Runtime
{
    /// <summary>記録の From から To へ、要素が場所を移る動き。画面を描き直しても続きから動くよう、進み具合をここに持つ。</summary>
    internal sealed class BubbleMotion
    {
        public const float Seconds = 0.6f;
        public GuidedBubbleScenario Scenario;
        public int From, To;
        /// <summary>0（動く前）〜 1（着いた）。</summary>
        public float Progress;
        /// <summary>授業の自動再生の動きか（一時停止で止める）。</summary>
        public bool Guided;
        public bool Paused;
        /// <summary>着いたとき（次の比較の印を描き直す）。</summary>
        public Action Arrived;
        public bool Covers(GuidedBubbleScenario s, int position) => ReferenceEquals(s, Scenario) && To == position && Progress < 1f;
    }

    /// <summary>棒の横の位置だけを、動きの進み具合に合わせて動かす。値や順序は計算しない。</summary>
    public sealed class BubbleBars : MonoBehaviour
    {
        private BubbleMotion motion;
        private RectTransform[] bars;
        private int[] from, to;
        private float[] heights;
        private const float Gap = 0.08f, Lift = 0.10f;

        /// <summary>動いている途中か。</summary>
        public bool Moving => motion != null && motion.Progress < 1f;
        public float Progress => motion?.Progress ?? 1f;
        /// <summary>元の番号 origin の要素の、いまの横の位置（0 〜 n−1。動いている途中は小数）。</summary>
        public float SlotOf(int origin) => bars[origin].anchorMin.x * bars.Length - Gap;

        internal void Set(RectTransform[] items, float[] relativeHeights, int[] fromSlots, int[] toSlots, BubbleMotion m)
        {
            bars = items; heights = relativeHeights; from = fromSlots; to = toSlots; motion = m;
            Place();
        }

        private void Update()
        {
            if (!Moving || (motion.Guided && motion.Paused)) return;
            motion.Progress = Mathf.Min(1f, motion.Progress + Time.unscaledDeltaTime / BubbleMotion.Seconds);
            Place();
            if (motion.Progress >= 1f) { var done = motion.Arrived; motion.Arrived = null; done?.Invoke(); }
        }

        private void Place()
        {
            var t = Mathf.SmoothStep(0f, 1f, Progress);
            for (var k = 0; k < bars.Length; k++)
            {
                var x = Mathf.Lerp(from[k], to[k], t);
                // 左へ動くほうを少し持ち上げて、すれ違いを見えるようにする
                var y = to[k] < from[k] ? Lift * Mathf.Sin(Mathf.PI * t) : 0f;
                bars[k].anchorMin = new Vector2((x + Gap) / bars.Length, y);
                bars[k].anchorMax = new Vector2((x + 1f - Gap) / bars.Length, y + heights[k]);
            }
        }
    }

    /// <summary>バブルソートの授業の図。値・回数・真偽はすべて記録と <see cref="BubbleBoardModel"/> から受け取る。</summary>
    internal sealed class GuidedBubbleBoard
    {
        internal static readonly Color Compared = new Color(0.25f, 0.48f, 0.85f);
        internal static readonly Color Swapped = new Color(0.80f, 0.45f, 0.12f);
        internal static readonly Color Fixed = new Color(0.16f, 0.48f, 0.28f);
        internal static readonly Color Plain = new Color(0.36f, 0.43f, 0.54f);
        private static readonly Color Sunken = new Color(0.04f, 0.06f, 0.10f, 0.75f);

        private readonly AlgorithmContent content;
        private readonly Func<string, CCode> code;

        public GuidedBubbleBoard(AlgorithmContent content, Func<string, CCode> code) { this.content = content; this.code = code; }

        private static Text Line(Transform root, string name, string value, int size, Color? color = null)
        {
            var t = UiKit.Label(root, name, "", size, color ?? UiKit.TextColor);
            t.supportRichText = false;
            UiKit.SetWrapped(t, value);
            return t;
        }

        private static Text At(Transform root, string name, string value, int size, Color color, float x0, float x1, float y0, float y1,
            TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            var t = UiKit.CreateText(name, root, value, size, color, anchor, new Vector2(x0, y0), new Vector2(x1, y1), Vector2.zero, Vector2.zero);
            t.supportRichText = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        private static Image Box(Transform root, string name, Color color, float x0, float x1, float y0, float y1)
        {
            var p = UiKit.CreatePanel(name, root, new Vector2(x0, y0), new Vector2(x1, y1), Vector2.zero, Vector2.zero, color);
            p.raycastTarget = false;
            return p;
        }

        private static RectTransform Pane(Transform row, string name, float weight)
        {
            var p = UiKit.CreatePanel(name, row, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Sunken);
            p.raycastTarget = false;
            var le = p.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = 0f; le.flexibleWidth = weight;
            return p.rectTransform;
        }

        private static void AutoHeight(Component model)
        {
            var le = model.GetComponent<LayoutElement>() ?? model.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = -1f; le.flexibleHeight = 0f;
        }

        /// <summary>問題を出している間の図。答えにつながるもの（回数・コード・確定・条件の真偽）は出さない。</summary>
        public void DrawQuestion(RectTransform root, GuidedBubbleScenario s, int position, bool markPair)
        {
            AutoHeight(root);
            Line(root, "Variant", VariantName(s) + "　" + (s.Trace.CountersAt(position).Comparisons == 0 ? "並べる前の配列" : "並べている途中の配列"), 22);
            var row = UiKit.Row(root, "BubbleMain", UiKit.Pick(260f, 170f));
            Bars(Pane(row, "BubbleBarsPane", 1f), s, position, null, markPair ? s.FocusEvent : null, true);
        }

        public void Draw(RectTransform root, GuidedBubbleScenario s, int position, BubbleMotion motion, AlgoEvent ahead)
        {
            AutoHeight(root);
            var b = new BubbleBoardModel(s.Trace, position);
            var e = s.Trace.EventAt(position);
            // 条件は図のすぐ上に置く（スマホでも、動いている図と一緒に見えるように）
            if (!UiKit.SmallScreen) Line(root, "Variant", VariantName(s), 20);
            Line(root, "LoopInfo", (UiKit.SmallScreen ? VariantName(s) + "　" : "") + LoopText(b), 20);
            Line(root, "Condition", ConditionText(s, position, b), 21, b.Condition.HasValue ? UiKit.WarningColor : UiKit.SubTextColor);
            var row = UiKit.Row(root, "BubbleMain", UiKit.Pick(320f, 210f));
            Bars(Pane(row, "BubbleBarsPane", 3f), s, position, motion, ahead ?? e, false);
            Code(Pane(row, "BubbleCodePane", 2f), s, e);
            Line(root, "Event", e?.TextKey != null && content.Texts.ContainsKey(e.TextKey) ? content.Text(e.TextKey, e.TextArgs) : content.Text("start", new Dictionary<string, string>()), 20);
            var facts = UiKit.Row(root, "BubbleFacts", UiKit.Pick(132f, 118f));
            Map(Pane(facts, "BubbleMapPane", 1f), b);
            Counters(Pane(facts, "BubbleCountPane", 1f), s, position, b);
            var order = StabilityText(s, position);
            if (order != null) Line(root, "Stability", order, 19);
        }

        internal static string VariantName(GuidedBubbleScenario s) => s.Variant == "basic" ? "基本形" : "早期終了形";

        private static string LoopText(BubbleBoardModel b)
        {
            if (b.Pass < 0) return "外側のくり返し：まだ始まっていない";
            if (b.Finished) return "終わり：" + (b.StoppedEarly ? (b.Pass + 1) + " 回目のパスで早期終了（全部で " + b.PassCount + " 回の予定）" : b.PassCount + " 回のパスがすべて終わった");
            return "外側 i = " + b.Pass + "（パス " + (b.Pass + 1) + " / " + b.PassCount + "）　" +
                   (b.Inner < 0 ? "内側 j：これから" : "内側 j = " + b.Inner + "（" + (b.Inner + 1) + " / " + b.RangeLast + "）") +
                   "　比べる範囲 a[0] 〜 a[" + b.RangeLast + "]";
        }

        private static string ConditionText(GuidedBubbleScenario s, int position, BubbleBoardModel b)
        {
            var e = s.Trace.EventAt(position);
            if (b.Condition.HasValue)
            {
                var a = s.Trace.StateAt(e.Kind == EventKind.Swap ? position - 1 : position);
                return "条件 a[" + e.A + "] > a[" + e.B + "]：" + a[e.A] + " > " + a[e.B] + (b.Condition.Value ? " は真 → 入れ替える" : " は偽 → 入れ替えない");
            }
            if (e?.Kind == EventKind.CheckSwapped)
                return "条件 !swapped：swapped = " + e.Result + (b.StoppedEarly ? " なので真 → ここで終わる" : " なので偽 → 次のパスへ");
            return b.Finished ? "条件を調べる比較は、もう無い" : "条件 a[j] > a[j + 1]：比べるときに調べる";
        }

        private static string StabilityText(GuidedBubbleScenario s, int position)
        {
            var labels = BubbleLabels.Of(s.Input);
            var now = s.Origins.OriginsAt(position);
            var groups = Enumerable.Range(0, s.Input.Count).GroupBy(i => s.Input[i]).Where(g => g.Count() > 1).OrderBy(g => g.Key).ToList();
            if (groups.Count == 0) return null;
            return "同じ値の順序　" + string.Join("　", groups.Select(g =>
            {
                var order = now.Where(g.Contains).ToList();
                return string.Join(" → ", order.Select(o => labels[o])) + (order.SequenceEqual(g) ? "（元のまま）" : "（変わった）");
            }));
        }

        // ---------------------------------------------------------------- 棒

        private static void Bars(RectTransform pane, GuidedBubbleScenario s, int position, BubbleMotion motion, AlgoEvent marked, bool question)
        {
            var n = s.Input.Count;
            var array = s.Trace.StateAt(position);
            var now = s.Origins.OriginsAt(position);
            var before = motion != null && motion.Covers(s, position) ? s.Origins.OriginsAt(motion.From) : now;
            var labels = BubbleLabels.Of(s.Input);
            var small = UiKit.Pick(17, 15);
            // 下から：範囲の線・矢印（j）・位置・棒
            var area = UiKit.CreateRect("Bars", pane, new Vector2(0.02f, 0f), new Vector2(0.98f, 1f), new Vector2(0f, UiKit.Pick(84f, 66f)), new Vector2(0f, -UiKit.Pick(34f, 24f)));
            var foot = UiKit.CreateRect("BarsFoot", pane, new Vector2(0.02f, 0f), new Vector2(0.98f, 0f), new Vector2(0f, 4f), new Vector2(0f, UiKit.Pick(82f, 64f)));
            var pair = marked != null && (marked.Kind == EventKind.Compare || marked.Kind == EventKind.Swap) ? marked : null;
            var ranks = s.Input.Distinct().OrderBy(v => v).ToList();
            var bars = new RectTransform[n]; var heights = new float[n]; var from = new int[n]; var to = new int[n];
            for (var i = 0; i < n; i++)
            {
                var origin = now[i];
                var hit = pair != null && (pair.A == i || pair.B == i);
                var done = !question && array.IsFixed(i);
                var bar = UiKit.CreatePanel("Bar_" + origin, area, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                    hit ? (pair.Kind == EventKind.Swap ? Swapped : Compared) : done ? Fixed : Plain);
                bar.raycastTarget = false;
                if (hit)
                {
                    var edge = bar.gameObject.AddComponent<Outline>();
                    edge.effectColor = UiKit.WarningColor; edge.effectDistance = new Vector2(3f, 3f); edge.useGraphicAlpha = false;
                }
                var label = At(bar.transform, "BarLabel", labels[origin], UiKit.Pick(24, 18), UiKit.TextColor, 0f, 1f, 1f, 1f);
                label.rectTransform.offsetMin = new Vector2(0f, 2f); label.rectTransform.offsetMax = new Vector2(0f, UiKit.Pick(32f, 22f));
                // 高さは値の小さい順の番号（負の数でも、小さい値ほど低い棒になる）
                heights[origin] = 0.18f + 0.66f * (ranks.Count == 1 ? 1f : ranks.IndexOf(s.Input[origin]) / (float)(ranks.Count - 1));
                bars[origin] = bar.rectTransform; to[origin] = i;
                var x0 = i / (float)n; var x1 = (i + 1) / (float)n;
                At(foot, "Index_" + i, i.ToString(), small, UiKit.SubTextColor, x0, x1, 0.68f, 1f);
                if (hit) At(foot, pair.A == i ? "PointerJ" : "PointerJ1", question ? "▲" : pair.A == i ? "▲j" : "▲j+1", small, UiKit.WarningColor, x0, x1, 0.34f, 0.66f);
                if (done) At(foot, "FixedMark_" + i, "確定", small, new Color(0.55f, 0.90f, 0.65f), x0, x1, 0f, 0.32f);
            }
            for (var i = 0; i < n; i++) from[before[i]] = i;
            // 動いている棒を手前に描く
            for (var k = 0; k < n; k++) if (from[k] != to[k]) bars[k].SetAsLastSibling();
            pane.gameObject.AddComponent<BubbleBars>().Set(bars, heights, from, to, motion != null && motion.Covers(s, position) ? motion : null);
            if (question) return;
            var model = new BubbleBoardModel(s.Trace, position);
            if (model.RangeLast <= 0 || model.PassEnded) return;
            var end = (model.RangeLast + 1f) / n;
            Box(foot, "RangeLine", UiKit.AccentColor, 0.005f, end - 0.005f, 0.28f, 0.33f);
            At(foot, "RangeText", "比べる範囲", small, UiKit.AccentColor, 0f, end, 0f, 0.27f);
        }

        // ---------------------------------------------------------------- コード

        /// <summary>いまの処理の行（0 から数える）。入れ替えは 3 行。コードに印の無い処理は空。</summary>
        internal static IReadOnlyList<int> ActiveLines(CCode script, AlgoEvent e)
        {
            var mark = e?.LineId == null ? null : script.Mark(e.LineId);
            if (mark == null) return new int[0];
            return Enumerable.Range(mark.Line, e.Kind == EventKind.Swap ? 3 : 1).ToList();
        }

        private void Code(RectTransform pane, GuidedBubbleScenario s, AlgoEvent e)
        {
            var script = code(content.Variant(s.Variant).CodeFile);
            if (script == null) { At(pane, "CodeMissing", "コードを読み込めない", 18, UiKit.WarningColor, 0f, 1f, 0f, 1f); return; }
            var active = ActiveLines(script, e);
            var first = Enumerable.Range(0, script.Lines.Count).First(i => script.Lines[i].TrimStart().StartsWith("for", StringComparison.Ordinal));
            var last = script.Lines.Count - 1;
            while (last > first && (script.Lines[last].Trim().Length == 0 || script.Lines[last] == "}")) last--;
            if (UiKit.SmallScreen)
            {
                // スマホは、いまの行の前後だけを大きい文字で出す
                const int window = 8;
                var middle = active.Count > 0 ? active[0] : first;
                first = Mathf.Clamp(middle - 3, first, Mathf.Max(first, last - window + 1));
                last = Mathf.Min(last, first + window - 1);
            }
            var rows = last - first + 1;
            var size = UiKit.Pick(rows > 12 ? 16 : 19, 15);
            for (var i = first; i <= last; i++)
            {
                var y1 = 1f - (i - first) / (float)rows; var y0 = 1f - (i - first + 1) / (float)rows;
                var on = active.Contains(i);
                if (on) Box(pane, "CodeHighlight", new Color(0.50f, 0.36f, 0.08f), 0f, 1f, y0, y1);
                At(pane, on ? "CodeLine" : "CodeText", (on ? "▶" : "　") + (i + 1).ToString().PadLeft(2, ' ') + "  " + script.Lines[i].Replace(' ', ' '),
                    size, on ? UiKit.WarningColor : UiKit.TextColor, 0.01f, 1f, y0, y1, TextAnchor.MiddleLeft);
            }
        }

        // ---------------------------------------------------------------- 比較の地図・回数

        private static void Map(RectTransform pane, BubbleBoardModel b)
        {
            var title = At(pane, "MapTitle", "比較の地図（縦：パス i、横：j）", UiKit.Pick(16, 15), UiKit.SubTextColor, 0.02f, 1f, 1f, 1f, TextAnchor.UpperLeft);
            title.rectTransform.offsetMin = new Vector2(0f, -22f); title.rectTransform.offsetMax = new Vector2(0f, -2f);
            var legend = At(pane, "MapLegend", "⇄ 入れ替えた　－ そのまま　▶ いま" + (b.StoppedEarly ? "　× 省いた" : ""), UiKit.Pick(16, 15), UiKit.SubTextColor, 0.02f, 1f, 0f, 0f, TextAnchor.LowerLeft);
            legend.rectTransform.offsetMin = new Vector2(0f, 2f); legend.rectTransform.offsetMax = new Vector2(0f, 22f);
            var area = UiKit.CreateRect("Map", pane, Vector2.zero, Vector2.one, new Vector2(8f, 24f), new Vector2(-8f, -24f));
            var rows = b.Map.Count;
            if (rows == 0) return;
            for (var i = 0; i < rows; i++)
            {
                var y1 = 1f - i / (float)rows; var y0 = 1f - (i + 1f) / rows;
                if (rows <= 5) At(area, "MapRow_" + i, "i=" + i, 14, UiKit.SubTextColor, 0f, 0.1f, y0, y1, TextAnchor.MiddleLeft);
                for (var j = 0; j < b.Map[i].Count; j++)
                {
                    var c = b.Map[i][j];
                    var w = 0.9f / System.Math.Max(rows, 4);
                    var cell = Box(area, "Map_" + i + "_" + j, CellColor(c), 0.1f + j * w, 0.1f + (j + 1) * w, y0, y1);
                    cell.rectTransform.offsetMin = Vector2.one; cell.rectTransform.offsetMax = -Vector2.one;
                    if (rows <= 5 && CellMark(c).Length > 0) At(cell.transform, "MapMark", CellMark(c), 15, UiKit.TextColor, 0f, 1f, 0f, 1f);
                }
            }
        }

        private static Color CellColor(BubbleCell c)
        {
            switch (c)
            {
                case BubbleCell.Current: return Compared;
                case BubbleCell.Swapped: return Swapped;
                case BubbleCell.Kept: return Plain;
                case BubbleCell.Skipped: return new Color(0.12f, 0.20f, 0.16f);
                default: return new Color(0.16f, 0.19f, 0.25f);
            }
        }

        private static string CellMark(BubbleCell c) =>
            c == BubbleCell.Current ? "▶" : c == BubbleCell.Swapped ? "⇄" : c == BubbleCell.Kept ? "－" : c == BubbleCell.Skipped ? "×" : "";

        private static void Counters(RectTransform pane, GuidedBubbleScenario s, int position, BubbleBoardModel b)
        {
            var count = s.Trace.CountersAt(position);
            var all = b.Map.Sum(r => r.Count);
            At(pane, "Counters", "比較 " + count.Comparisons + " 回　交換 " + count.Swaps + " 回", UiKit.Pick(21, 18), UiKit.TextColor, 0.03f, 1f, 0.74f, 1f, TextAnchor.MiddleLeft);
            void Meter(string name, string caption, int value, Color color, float y0, float y1)
            {
                At(pane, name + "Caption", caption, UiKit.Pick(16, 15), UiKit.SubTextColor, 0.03f, 0.16f, y0, y1, TextAnchor.MiddleLeft);
                Box(pane, name + "Track", new Color(0.16f, 0.19f, 0.25f), 0.17f, 0.97f, y0 + 0.03f, y1 - 0.03f);
                if (value > 0) Box(pane, name + "Meter", color, 0.17f, 0.17f + 0.80f * value / System.Math.Max(1, all), y0 + 0.03f, y1 - 0.03f);
            }
            Meter("Comparison", "比較", count.Comparisons, Compared, 0.50f, 0.72f);
            Meter("Swap", "交換", count.Swaps, Swapped, 0.27f, 0.49f);
            var saved = b.CountOf(BubbleCell.Skipped);
            At(pane, "CounterNote", saved > 0 ? "早期終了で " + saved + " 回の比較を省いた" : "棒の右端が n(n−1)÷2 = " + all + " 回", UiKit.Pick(16, 15),
                saved > 0 ? UiKit.WarningColor : UiKit.SubTextColor, 0.03f, 1f, 0f, 0.25f, TextAnchor.MiddleLeft);
        }

        // ---------------------------------------------------------------- 計算量

        /// <summary>入力の並びと n を変えて、2 つの書き方の比較回数を比べる図。</summary>
        public void DrawCost(Transform root, BubbleCase kind, int n, Action<BubbleCase, int> change)
        {
            var panel = UiKit.PlainColumn(root, "CostExplorer", 5f);
            Line(panel, "CostTitle", "n を変えたときの比較の回数（青：基本形、橙：早期終了形）", 19, UiKit.SubTextColor);
            var chart = UiKit.CreatePanel("CostChart", panel, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Sunken);
            chart.raycastTarget = false;
            UiKit.Height(chart, UiKit.Pick(170f, 140f));
            var groups = BubbleCost.MaxSize - BubbleCost.MinSize + 1;
            var top = (float)BubbleCost.Count(BubbleCase.Reversed, BubbleCost.MaxSize, "basic").comparisons;
            for (var m = BubbleCost.MinSize; m <= BubbleCost.MaxSize; m++)
            {
                var g = m - BubbleCost.MinSize;
                float X(float u) => (g + u) / groups;
                if (m == n) Box(chart.transform, "CostSelected", new Color(0.20f, 0.26f, 0.36f), X(0f), X(1f), 0f, 1f);
                At(chart.transform, "CostN_" + m, (m == n ? "▶" : "") + "n=" + m, 16, m == n ? UiKit.WarningColor : UiKit.SubTextColor, X(0f), X(1f), 0f, 0.16f);
                var k = 0;
                foreach (var variant in new[] { "basic", "early" })
                {
                    var c = BubbleCost.Count(kind, m, variant).comparisons;
                    var h = 0.17f + 0.68f * c / top;
                    Box(chart.transform, "Cost_" + variant + "_" + m, k == 0 ? Compared : Swapped, X(0.16f + 0.35f * k), X(0.48f + 0.35f * k), 0.17f, h);
                    At(chart.transform, "CostValue_" + variant + "_" + m, c.ToString(), 15, UiKit.TextColor, X(0.16f + 0.35f * k), X(0.48f + 0.35f * k), h, h + 0.13f);
                    k++;
                }
            }
            var b = BubbleCost.Count(kind, n, "basic"); var e = BubbleCost.Count(kind, n, "early");
            Line(panel, "CostText", CaseName(kind) + " [" + string.Join(", ", BubbleCost.Input(kind, n)) + "]　基本形：比較 " + b.comparisons + "・交換 " + b.swaps +
                "　早期終了形：比較 " + e.comparisons + "・交換 " + e.swaps, 19);
            var bc = content.Variant("basic").Complexity; var ec = content.Variant("early").Complexity;
            Line(panel, "Complexity", "比較の増え方　基本形：最良 " + bc.Best + "・平均 " + bc.Average + "・最悪 " + bc.Worst +
                "　早期終了形：最良 " + ec.Best + "・平均 " + ec.Average + "・最悪 " + ec.Worst + "　追加の記憶 " + ec.Space, 19);
            var row = UiKit.Row(panel, "CostControls", 44);
            foreach (BubbleCase x in Enum.GetValues(typeof(BubbleCase)))
                UiKit.SetSelected(UiKit.Button(row, "CostCase_" + x, CaseName(x), () => change(x, n), 19), x == kind);
            UiKit.Button(row, "CostLess", "n を減らす", () => change(kind, n - 1), 19).interactable = n > BubbleCost.MinSize;
            UiKit.Button(row, "CostMore", "n を増やす", () => change(kind, n + 1), 19).interactable = n < BubbleCost.MaxSize;
        }

        private static string CaseName(BubbleCase kind) => kind == BubbleCase.Sorted ? "整列済み" : kind == BubbleCase.Reversed ? "逆順" : "混ざった並び";
    }
}
