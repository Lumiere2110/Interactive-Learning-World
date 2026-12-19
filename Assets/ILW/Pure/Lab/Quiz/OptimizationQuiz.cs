using System.Collections.Generic;
using System.Linq;
using ILW.Algo.Applied;
using ILW.Algo.Core;
using ILW.Lab.Content;

namespace ILW.Lab.Quiz
{
    /// <summary>
    /// 最適化研究室（第 6 段階②）の「処理結果の予測」：最後の操作（pay・schedule・pack・queens）が返す値。正解はエンジンの記録。
    /// 間違いの選択肢は、理由に書いたとおりのよくある勘違いの計算で作る（テストで、エンジンとは別の計算で確かめる）。
    /// </summary>
    public static partial class AlgorithmQuiz
    {
        public static QuizQuestion PredictGrid(IGridAlgorithm g, AlgorithmContent content, int number)
        {
            var variant = g.VariantIds[number % g.VariantIds.Count];
            for (var attempt = 0; ; attempt++)
            {
                var rng = new SplitMix64((ulong)(number * 7919 + attempt * 104729 + 71));
                var ops = g.RandomOps(rng, 0, variant);
                if (g is Queens) ops = new[] { StructureOps.Encode(1, 4 + (number + attempt) % 3) };
                var t = g.Run(ops, variant);
                var result = t.Events.Last(e => e.Kind == EventKind.Return).Result;
                var (why, wrongs) = GridWrongs(g, variant, ops, result);
                var choices = g is AStar ? Choices(Way(result), why, wrongs) : Choices(Ret(result), why, wrongs);
                if (choices.Count < 3) continue;
                var last = StructureOps.Format(g, ops.Last());
                var prompt = content.Title + (g.VariantIds.Count > 1 ? "（" + content.Variant(variant).Label + "）" : "") + "：" + g.ProblemText(ops, variant) + "。" + last + " が返す値は？";
                return new QuizQuestion(QuizKinds.Predict, number, prompt, ops, null, Shuffle(choices, number));
            }
        }

        private static string Ret(int v) => v < 0 ? "−1（払えない）" : S(v);

        /// <summary>A* の返す値（道が無ければ −1）。</summary>
        public static string Way(int v) => v < 0 ? "−1（道が無い）" : S(v);

        private static (string why, List<(string, string)> wrongs) GridWrongs(IGridAlgorithm g, string variant, int[] ops, int result)
        {
            var d = ops.Select(StructureOps.Decode).ToList();
            var wrongs = new List<(string, string)>();
            if (g is AStar astar)
            {
                var m = astar.MapOf(ops);
                var manhattan = System.Math.Abs(m.Sx - m.Gx) + System.Math.Abs(m.Sy - m.Gy);
                var count = astar.Examined(ops, variant);
                wrongs.Add((Way(manhattan), "壁を無視して、横と縦の差の合計（マンハッタン距離 h）を数えた場合。h は見込みで、壁があると実際の歩数はもっと多い。"));
                wrongs.Add((Way(count), "調べたマスの数（count）。返すのはゴールまでの歩数。"));
                if (result >= 0) wrongs.Add((Way(result + 1), "経路のマスの数を、スタートも数えた場合。歩数は動いた回数なので 1 少ない。"));
                return (result < 0 ? "壁に囲まれて、スタートからゴールへの道が無い（候補が無くなる）。" : "スタートからゴールまでの最短の歩数は " + result + "（壁をよけて、上下左右に 1 歩ずつ）。", wrongs);
            }
            if (g is Queens)
            {
                var n = d.Last().a;
                wrongs.Add((S(Factorial(n)), "斜めを調べず、列が重ならないことだけを確かめた場合（" + n + "! 通り）。"));
                wrongs.Add((S(QueensCount(n, true)), "斜めを片方の向き（右下がり）だけ調べた場合。"));
                wrongs.Add(("1", "最初の解を見つけたところで止めた場合。この教材は解をすべて数える。"));
                return (n + " × " + n + " の盤では、どの 2 つのクイーンも同じ行・列・斜めに並ばない置き方が " + result + " 通りある。", wrongs);
            }
            if (variant == "coin")
            {
                var coins = d.Where(x => x.code == 1).Select(x => x.a).ToList();
                var x = d.Last().a;
                if (g is Greedy)
                {
                    wrongs.Add((Ret(OptimizationBase.MinCoins(coins, x)), "最少の枚数（動的計画法で求める値）。大きい硬貨から使う方法は、最少になるとは限らない。"));
                    wrongs.Add((Ret(SmallFirst(coins, x)), "小さい硬貨から払える限り使った場合。"));
                    wrongs.Add((S(x / coins.Max()), "いちばん大きい硬貨の枚数だけを数えた場合（残りを小さい硬貨で払うのを忘れている）。"));
                    return (result < 0 ? "大きい硬貨から使うと、払いきれない金額が残る。" : "大きい硬貨から払える限り使うと " + result + " 枚。", wrongs);
                }
                wrongs.Add((Ret(OptimizationBase.GreedyCoins(coins, x)), "大きい硬貨から払える限り使った枚数（貪欲法）。最少になるとは限らない。"));
                var min = result;
                wrongs.Add((Ret(min < 0 ? -1 : min + 1), "dp[0] = 1 から始めた場合（金額 0 は硬貨 0 枚で払える）。"));
                wrongs.Add((Ret(SmallFirst(coins, x)), "小さい硬貨から払える限り使った場合。"));
                return (result < 0 ? "どの組み合わせでも " + x + " ちょうどは払えない。" : "dp[" + x + "] = " + result + "。金額 " + x + " を払う最少の枚数。", wrongs);
            }
            if (variant == "interval")
            {
                var tasks = d.Where(x => x.code == 3).Select(x => (x.a, x.b)).ToList();
                wrongs.Add((S(PickBy(tasks, t => t.a * 100 + t.b)), "開始がいちばん早い予定から選んだ場合。長い予定を先に選ぶと、ほかの予定が入らなくなる。"));
                wrongs.Add((S(PickBy(tasks, t => (t.b - t.a) * 100 + t.a)), "いちばん短い予定から選んだ場合。短い予定が 2 つの予定にまたがると数が減る。"));
                wrongs.Add((S(tasks.Count), "重なりを気にせず、予定の数をそのまま数えた場合。"));
                return ("いちばん早く終わる予定を選び続けると " + result + " 個。これが選べる最大の数。", wrongs);
            }
            var items = d.Where(x => x.code == 3).Select(x => (x.a, x.b)).ToList();
            var cap = d.Last().a;
            wrongs.Add((S(KnapGreedy(items, cap, (w, v) => v * 1000 - w)), "価値の大きい品物から、入るものを入れた場合（貪欲法）。"));
            wrongs.Add((S(KnapGreedy(items, cap, (w, v) => v * 1000 / w)), "重さあたりの価値が大きい品物から、入るものを入れた場合（貪欲法）。"));
            wrongs.Add((S(Unbounded(items, cap)), "同じ品物を何個でも入れられるとした場合（dp[i - 1] ではなく dp[i] の行を使った場合）。"));
            return ("dp[" + items.Count + "][" + cap + "] = " + result + "。容量 " + cap + " に入る組み合わせのうち、価値の合計の最大。", wrongs);
        }

        /// <summary>よくある勘違い：小さい硬貨から払える限り使う（払いきれなければ −1）。</summary>
        public static int SmallFirst(IReadOnlyList<int> coins, int x)
        {
            var cnt = 0;
            foreach (var c in coins.OrderBy(c => c))
                while (c <= x) { x -= c; cnt++; }
            return x > 0 ? -1 : cnt;
        }

        /// <summary>予定を key の小さい順に見て、選んだ予定と重ならなければ選ぶ（選んだ数）。</summary>
        public static int PickBy(IReadOnlyList<(int a, int b)> tasks, System.Func<(int a, int b), int> key)
        {
            var chosen = new List<(int a, int b)>();
            foreach (var t in tasks.OrderBy(key))
                if (chosen.All(c => t.b <= c.a || c.b <= t.a)) chosen.Add(t);
            return chosen.Count;
        }

        /// <summary>品物を score の大きい順に見て、入るものを入れる（価値の合計）。</summary>
        public static int KnapGreedy(IReadOnlyList<(int w, int v)> items, int cap, System.Func<int, int, int> score)
        {
            var total = 0;
            foreach (var (w, v) in items.OrderByDescending(i => score(i.w, i.v)))
                if (w <= cap) { cap -= w; total += v; }
            return total;
        }

        /// <summary>同じ品物を何個でも入れられるとしたときの価値の最大。</summary>
        public static int Unbounded(IReadOnlyList<(int w, int v)> items, int cap)
        {
            var best = new int[cap + 1];
            for (var c = 1; c <= cap; c++)
                foreach (var (w, v) in items)
                    if (w <= c) best[c] = System.Math.Max(best[c], best[c - w] + v);
            return best[cap];
        }

        private static int Factorial(int n) => n <= 1 ? 1 : n * Factorial(n - 1);

        /// <summary>N クイーンの解の数（oneDiagonal なら斜めを右下がりの向きだけ調べる勘違い）。</summary>
        public static int QueensCount(int n, bool oneDiagonal)
        {
            var q = new int[n];
            int Go(int row)
            {
                if (row == n) return 1;
                var cnt = 0;
                for (var col = 0; col < n; col++)
                {
                    var ok = true;
                    for (var r = 0; r < row && ok; r++)
                        if (q[r] == col || col - q[r] == row - r || (!oneDiagonal && q[r] - col == row - r)) ok = false;
                    if (!ok) continue;
                    q[row] = col;
                    cnt += Go(row + 1);
                }
                return cnt;
            }
            return Go(0);
        }
    }
}
