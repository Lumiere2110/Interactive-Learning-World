using System.Collections.Generic;
using System.Linq;
using ILW.Algo.Core;
using ILW.Algo.Graphs;
using ILW.Lab.Content;

namespace ILW.Lab.Quiz
{
    /// <summary>
    /// グラフの教材の「処理結果の予測」：乱数のグラフで実行の操作（bfs s など）の結果を問う。
    /// 正解はエンジンの記録。間違いの選択肢は、別のアルゴリズムのエンジンで実際に出した結果か、理由に書いたとおりの計算（よくある勘違い）で作る。
    /// </summary>
    public static partial class AlgorithmQuiz
    {
        public static QuizQuestion PredictGraph(IGraphAlgorithm g, AlgorithmContent content, int number)
        {
            var variant = g.VariantIds[0];
            for (var attempt = 0; ; attempt++)
            {
                var rng = new SplitMix64((ulong)(number * 7919 + attempt * 104729 + 41));
                var ops = g.RandomOps(rng, 0, variant);
                var spec = GraphSpec.FromOps(g, ops);
                var t = g.Run(ops, variant);
                var result = t.Events.Last(e => e.Kind == EventKind.Return).Result;
                var (what, correct, why, wrongs) = Candidates(g, spec, t, result);
                var choices = new List<QuizChoice> { new QuizChoice("a", correct, true, why) };
                foreach (var (text, reason) in wrongs)
                    if (choices.All(c => c.Text != text))
                        choices.Add(new QuizChoice(((char)('b' + choices.Count - 1)).ToString(), text, false, reason));
                if (choices.Count < 3) continue;
                var runText = StructureOps.Format(g, ops[ops.Length - 1]);
                var prompt = content.Title + "（" + content.Variant(variant).Label + "）：" + g.GraphText(t.Final, variant) + "で " + runText + " を行う。" + what + "は？";
                return new QuizQuestion(QuizKinds.Predict, number, prompt, ops, null, Shuffle(choices, number));
            }
        }

        private static string Seq(IEnumerable<int> items) => string.Join(", ", items.Select(S));

        /// <summary>別のアルゴリズムのエンジンで、同じグラフを実行した最後の状態。</summary>
        private static ArrayState RunOther(IGraphAlgorithm other, string variant, GraphSpec spec) => other.Run(spec.ToOps(other, variant), variant).Final;

        private static (string what, string correct, string why, List<(string text, string reason)> wrongs) Candidates(IGraphAlgorithm g, GraphSpec spec, Trace t, int result)
        {
            var n = spec.N;
            var wrongs = new List<(string, string)>();
            var order = t.Final.List("order").ToList();
            switch (g.Id)
            {
                case BreadthFirst.Id:
                {
                    var dist = t.Final.List("dist").Take(n).ToList();
                    wrongs.Add((Seq(RunOther(DepthFirst.Instance, "matrix.rec", spec).List("order")), "これは深さ優先探索（再帰）の順。行けるところまで奥へ進んでいる。幅優先は近い順に訪れる。"));
                    wrongs.Add((Seq(RunOther(DepthFirst.Instance, "matrix.stack", spec).List("order")), "これは深さ優先探索（スタック）の順。後に積んだ頂点から取り出している。幅優先はキューで、先に見つけた頂点から取り出す。"));
                    wrongs.Add((Seq(order.OrderBy(v => v)), "行ける頂点を番号の小さい順に並べただけ。訪れる順は番号順ではなく、キューに入った順（近い順）。"));
                    return ("訪れる順", Seq(order), "dist は " + Seq(dist.Select(d => d)) + "（-1 は行けない）。距離の小さい順に、同じ距離ならキューに入った順に訪れる。", wrongs);
                }
                case DepthFirst.Id:
                {
                    wrongs.Add((Seq(RunOther(BreadthFirst.Instance, "matrix", spec).List("order")), "これは幅優先探索の順（近い順）。深さ優先は、番号の小さい隣へ行けるところまで進んでから戻る。"));
                    wrongs.Add((Seq(RunOther(DepthFirst.Instance, "matrix.stack", spec).List("order")), "これはスタックの書き方の順。番号の小さい隣から積むので、先に取り出すのは番号の大きい隣。再帰の書き方は番号の小さい隣へ先に進む。"));
                    wrongs.Add((Seq(order.OrderBy(v => v)), "行ける頂点を番号の小さい順に並べただけ。訪れる順は、たどった道の順。"));
                    return ("訪れる順", Seq(order), "番号の小さい隣へ行けるところまで進み、行き止まりで戻って残りの隣へ進む順。", wrongs);
                }
                case Dijkstra.Id:
                {
                    var d = Dijkstra.Distances(t.Final);
                    var settled = t.Events.Where(e => e.LineId == "settle").Select(e => e.A).ToList();
                    var bfs = RunOther(BreadthFirst.Instance, "matrix", spec).List("dist").Take(n).Select(x => x < 0 ? GraphBase.Inf : x);
                    wrongs.Add((DistSeq(bfs), "辺の本数を数えた場合（幅優先探索の dist）。ダイクストラ法は辺の重みの合計で比べる。"));
                    wrongs.Add((DistSeq(NoUpdate(spec)), "最初に見つけた距離を書き直さなかった場合。後で、ほかの頂点を通るもっと短い道が見つかったら d を書き直す。"));
                    wrongs.Add((DistSeq(Enumerable.Range(0, n).Select(v => v == spec.Source ? 0 : spec.W[spec.Source, v] != 0 ? spec.W[spec.Source, v] : GraphBase.Inf)),
                        "出発点から直接の辺の重みだけを書いた場合。ほかの頂点を通る道も考える。"));
                    return ("d[0]〜d[" + (n - 1) + "]", DistSeq(d), "確定した順は " + Seq(settled) + "。確定していない中で d が一番小さい頂点を選び、そこから出る辺で d を短くする。", wrongs);
                }
                case SpanningTree.Id:
                {
                    var edges = Enumerable.Range(0, n).SelectMany(u => Enumerable.Range(u + 1, n - u - 1).Where(v => spec.W[u, v] != 0).Select(v => (u, v, w: spec.W[u, v]))).ToList();
                    wrongs.Add((S(edges.Sum(e => e.w)), "すべての辺の重みの合計。木に使うのは、輪を作らない n − 1 本だけ。"));
                    var dist = RunOther(Dijkstra.Instance, "matrix", spec).List("d").Take(n).ToList();
                    if (dist.All(x => x < GraphBase.Inf))
                        wrongs.Add((S(dist.Sum()), "出発点から各頂点への最短距離の合計（ダイクストラ法の d の合計）。最小全域木は、選んだ辺の重みを 1 回ずつ足す。"));
                    if (edges.Count >= n - 1)
                        wrongs.Add((S(edges.Select(e => e.w).OrderBy(w => w).Take(n - 1).Sum()), "輪を考えずに、軽い辺から n − 1 本を足した場合。輪ができる辺は使えない。"));
                    var tree = g.View(t.Final, g.VariantIds[0]).TreeEdges.Select(e => e.u + "–" + e.v + " (" + spec.W[e.u, e.v] + ")");
                    var why = result < 0
                        ? "全部の頂点はつながっていないので、全域木は無く -1 を返す。"
                        : "木の辺は " + string.Join("、", tree) + "（n − 1 = " + (n - 1) + " 本）。";
                    return ("返す値（木の辺の重みの合計）", S(result), why, wrongs);
                }
                default:
                    throw new KeyNotFoundException("グラフの予測の問題が無い：" + g.Id);
            }
        }

        private static string DistSeq(IEnumerable<int> d) => string.Join(", ", d.Select(GraphBase.DistText));

        /// <summary>よくある勘違い：ダイクストラ法で、d がまだ INF のときだけ書き、後で短い道が見つかっても書き直さない。</summary>
        private static int[] NoUpdate(GraphSpec spec)
        {
            var n = spec.N;
            var d = Enumerable.Repeat(GraphBase.Inf, n).ToArray();
            var done = new bool[n];
            d[spec.Source] = 0;
            for (var j = 0; j < n; j++)
            {
                var u = -1;
                for (var i = 0; i < n; i++)
                    if (!done[i] && (u == -1 || d[i] < d[u])) u = i;
                if (d[u] == GraphBase.Inf) break;
                done[u] = true;
                for (var v = 0; v < n; v++)
                    if (spec.W[u, v] != 0 && !done[v] && d[v] == GraphBase.Inf) d[v] = d[u] + spec.W[u, v];
            }
            return d;
        }
    }
}
