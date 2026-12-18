using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Algo.Core;
using static ILW.Algo.Core.AlgoArgs;

namespace ILW.Algo.Applied
{
    /// <summary>最適化研究室の教材の共通部分（操作の並び・書き方ごとの操作・硬貨の操作・表の読み方）。</summary>
    public abstract class OptimizationBase : StructureBase
    {
        public const int MaxKinds = 4, MaxCoin = 20, MaxPay = 20;

        public abstract IReadOnlyList<string> VariantIds { get; }
        public abstract IReadOnlyList<StructureOp> Operations { get; }
        public IReadOnlyList<string> PointerNames { get; } = new string[0];
        public bool UsesLinks(string variantId) => false;
        public string ArrayName(string variantId) => null;
        public IReadOnlyList<(string label, string pointer)> Chains(string variantId) => new (string, string)[0];

        protected abstract IReadOnlyDictionary<string, int[]> Codes { get; }

        public IReadOnlyList<int> OpCodes(string variantId) =>
            Codes.TryGetValue(variantId, out var c) ? c : throw new ArgumentException("書き方 " + variantId + " は無い（" + string.Join("・", VariantIds) + "）。");

        public int RunCode(string variantId) => OpCodes(variantId).Last();

        /// <summary>操作が今の書き方のものか（違えば例外）。</summary>
        protected void CheckOp(int code, string variantId)
        {
            if (!OpCodes(variantId).Contains(code))
                throw new ArgumentException("操作の種類 " + code + " は、書き方 " + variantId + " では使えない。");
        }

        public (int comparisons, int swaps, int[] sorted) Count(IReadOnlyList<int> input, string variantId, int target = 0)
        {
            var t = ((IArrayAlgorithm)this).Run(input, variantId, target);
            return (t.Totals.Comparisons, t.Totals.Swaps, new int[0]);
        }

        protected static List<int> Arr(ArrayState s, string name, int count)
        {
            var l = s.List(name);
            return Enumerable.Range(0, count).Select(i => i < l.Count ? l[i] : 0).ToList();
        }

        protected static int P(ArrayState s, string name, int otherwise = 0) => s.Pointers.TryGetValue(name, out var v) ? v : otherwise;

        protected static string Join(IEnumerable<int> xs) => string.Concat(xs.Select(x => " " + S(x)));

        // ---- 硬貨（貪欲法と動的計画法で同じ） ----

        protected static void AddCoin(OpRecorder r, int v)
        {
            var nc = r.Ptr["nc"];
            if (nc == MaxKinds) throw new InvalidOperationException("硬貨の種類は " + MaxKinds + " つまで。");
            if (v < 1 || v > MaxCoin) throw new InvalidOperationException("硬貨の値は 1〜" + MaxCoin + "。");
            if (nc > 0 && r.Get("coins", nc - 1) >= v)
                throw new InvalidOperationException("硬貨は小さい順に足す（" + v + " は前の硬貨 " + r.Get("coins", nc - 1) + " より大きくする）。");
            r.Set("coins", nc, v, "cadd", V("v", v), "cadd", T("v", S(v), "k", S(nc + 1)));
            r.Point("nc", nc + 1, null, null, "nc_up", T("n", S(nc + 1)));
        }

        protected static void CheckPay(OpRecorder r, int x)
        {
            if (r.Ptr["nc"] == 0) throw new InvalidOperationException("硬貨の種類を 1 つ以上足してから払う。");
            if (x > MaxPay) throw new InvalidOperationException("金額は 0〜" + MaxPay + "。");
        }

        public static List<int> Coins(ArrayState s) => Arr(s, "coins", P(s, "nc"));

        protected static string CoinSet(IEnumerable<int> coins) => string.Join("・", coins.Select(S));

        /// <summary>硬貨の操作の並び（硬貨を足し、最後に pay x）。</summary>
        protected static int[] CoinOps(IReadOnlyList<int> coins, int x) =>
            coins.Select(c => StructureOps.Encode(1, c)).Append(StructureOps.Encode(2, x)).ToArray();

        protected static (List<int> coins, int x) CoinsOf(IReadOnlyList<int> ops)
        {
            var coins = new List<int>();
            var x = 0;
            foreach (var op in ops)
            {
                var (code, a, _) = StructureOps.Decode(op);
                if (code == 1) coins.Add(a);
                else if (code == 2) x = a;
            }
            return (coins, x);
        }

        protected static IReadOnlyList<GridParam> CoinParams() =>
            new[] { new GridParam("硬貨の種類", "count", 1, MaxKinds) }
                .Concat(Enumerable.Range(0, MaxKinds).Select(k => new GridParam("硬貨 " + (k + 1), "値", 1, MaxCoin, k)))
                .Append(new GridParam("払う金額", "x", 0, MaxPay)).ToList();

        protected static int[] CoinParamsOf(IReadOnlyList<int> ops)
        {
            var (coins, x) = CoinsOf(ops);
            var v = new List<int> { Math.Max(1, coins.Count) };
            for (var k = 0; k < MaxKinds; k++) v.Add(k < coins.Count ? coins[k] : Math.Min(MaxCoin, (coins.Count > 0 ? coins.Last() : 0) + (k - coins.Count + 1)));
            v.Add(x);
            return v.ToArray();
        }

        protected static int[] CoinOpsOf(IReadOnlyList<int> v) => CoinOps(v.Skip(1).Take(v[0]).ToList(), v[MaxKinds + 1]);

        protected static int[] RandomCoins(SplitMix64 rng)
        {
            var kinds = rng.NextInt(2, MaxKinds);
            var coins = new SortedSet<int>();
            if (rng.NextInt(0, 3) > 0) coins.Add(1);
            while (coins.Count < kinds) coins.Add(rng.NextInt(1, 10));
            return CoinOps(coins.ToList(), rng.NextInt(1, MaxPay));
        }

        /// <summary>最少の枚数（払えなければ −1）。表示の参考と問題の確かめに使う（テストで総当たりと突き合わせる）。</summary>
        public virtual string ExampleNote(IReadOnlyList<int> ops, string variantId) => "";

        public static int MinCoins(IReadOnlyList<int> coins, int x)
        {
            var dp = new int[x + 1];
            for (var v = 1; v <= x; v++)
            {
                dp[v] = int.MaxValue;
                foreach (var c in coins)
                    if (c <= v && dp[v - c] != int.MaxValue) dp[v] = Math.Min(dp[v], dp[v - c] + 1);
            }
            return dp[x] == int.MaxValue ? -1 : dp[x];
        }

        /// <summary>大きい硬貨から使う枚数（払いきれなければ −1）。</summary>
        public static int GreedyCoins(IReadOnlyList<int> coins, int x)
        {
            var cnt = 0;
            foreach (var c in coins.OrderByDescending(c => c))
                while (c <= x) { x -= c; cnt++; }
            return x > 0 ? -1 : cnt;
        }
    }

    /// <summary>
    /// 貪欲法（最適化研究室、第 6 段階②）：その時点で最もよく見えるものを選び続ける。
    /// 書き方 coin は硬貨の両替（大きい硬貨から払える限り使う。{1, 3, 4} で 6 を払うと 4 + 1 + 1 の 3 枚で、最少の 3 + 3 の 2 枚にならない）。
    /// 書き方 interval は区間スケジューリング（今までに選んだ予定の終わり以後に始まる予定のうち、いちばん早く終わるものを選び続ける。こちらは最大の数を選べる）。
    /// 処理と行の印は表示する C のコードと一対一で、gcc で一致をテストしている。
    /// </summary>
    public sealed class Greedy : OptimizationBase, IGridAlgorithm
    {
        public const string Id = "info.opt.greedy";
        public const int MaxTasks = 6, MaxTime = 12;
        public static readonly Greedy Instance = new Greedy();

        string IArrayAlgorithm.Id => Id;
        public override IReadOnlyList<string> VariantIds { get; } = new[] { "coin", "interval" };
        public IReadOnlyList<(string yes, string no)> Outcomes { get; } = new[] { ("fit_yes", "fit_no"), ("cand_yes", "cand_no") };
        public int Capacity => MaxTasks;

        public override IReadOnlyList<StructureOp> Operations { get; } = new[]
        {
            new StructureOp(1, "coin", "硬貨の種類を足す（小さい順）", "v"),
            new StructureOp(2, "pay", "金額 x を払う", "x"),
            new StructureOp(3, "task", "予定を足す（a 時〜b 時）", "a", "b"),
            new StructureOp(4, "schedule", "予定を選ぶ"),
        };

        protected override IReadOnlyDictionary<string, int[]> Codes { get; } = new Dictionary<string, int[]> { ["coin"] = new[] { 1, 2 }, ["interval"] = new[] { 3, 4 } };

        private static string[] Fit => new[] { "c", "r" };
        private static string[] Cand => new[] { "i", "a", "b", "last", "eb" };

        public IReadOnlyDictionary<string, IReadOnlyCollection<string>> TextKeys { get; } =
            new Dictionary<string, IReadOnlyCollection<string>>
            {
                ["start"] = new string[0], ["op"] = new[] { "k", "op" }, ["ret"] = new[] { "op", "r" },
                ["cadd"] = new[] { "v", "k" }, ["nc_up"] = new[] { "n" },
                // 硬貨
                ["pay_x"] = new[] { "x" }, ["rx"] = new[] { "x" }, ["cnt0"] = new string[0],
                ["kind_yes"] = new[] { "i", "c" }, ["kind_no"] = new[] { "i" }, ["zero"] = new[] { "c" },
                ["fit_yes"] = Fit, ["fit_no"] = Fit, ["take"] = new[] { "c", "r", "m" }, ["used_up"] = new[] { "c", "u" }, ["cnt_up"] = new[] { "n", "c" },
                ["left_yes"] = new[] { "r" }, ["left_no"] = new string[0], ["fail"] = new[] { "r" }, ["done"] = new[] { "n" },
                // 区間
                ["tadd"] = new[] { "i", "a", "b" }, ["tadd_e"] = new[] { "i", "b" }, ["n_up"] = new[] { "n" },
                ["reset"] = new string[0], ["last0"] = new string[0], ["round"] = new[] { "last" },
                ["scan_yes"] = new[] { "i", "n" }, ["scan_no"] = new[] { "i", "n" },
                ["cand_early"] = new[] { "i", "a", "last" }, ["cand_yes"] = Cand, ["cand_no"] = Cand, ["better"] = new[] { "i", "b" },
                ["none_yes"] = new string[0], ["none_no"] = new[] { "best", "b" },
                ["pick"] = new[] { "best", "a", "b" }, ["pcnt_up"] = new[] { "n" }, ["last_set"] = new[] { "last" },
            };

        public Trace Run(IReadOnlyList<int> input, string variantId, int target = 0)
        {
            OpCodes(variantId);
            var r = new OpRecorder();
            var initial = new Dictionary<string, int> { ["nc"] = 0, ["n"] = 0, ["cnt"] = 0 };
            foreach (var kv in initial) r.Ptr[kv.Key] = kv.Value;
            for (var k = 0; k < input.Count; k++)
            {
                var (code, a, b) = StructureOps.Decode(input[k]);
                CheckOp(code, variantId);
                var opText = StructureOps.Format(this, input[k]);
                r.Op(k, opText);
                switch (code)
                {
                    case 1: AddCoin(r, a); r.Return(0, opText); break;
                    case 2: CheckPay(r, a); r.Return(Pay(r, a), opText); break;
                    case 3: AddTask(r, a, b); r.Return(0, opText); break;
                    default: r.Return(Schedule(r), opText); break;
                }
            }
            return r.Build(new ArrayState(new int[0], pointers: initial));
        }

        private static int Pay(OpRecorder r, int x)
        {
            var nc = r.Ptr["nc"];
            r.Point("x", x, null, null, "pay_x", T("x", S(x)));
            r.Point("r", x, "start", V("x", x), "rx", T("x", S(x)));
            r.Clear("paid", null, null, "cnt0", T());
            var rest = x;
            for (var i = nc - 1; ; i--)
            {
                var go = i >= 0;
                r.Point("i", i, "kind", V("i", i), go ? "kind_yes" : "kind_no", go ? T("i", S(i), "c", S(r.Get("coins", i))) : T("i", S(i)));
                if (!go) break;
                var c = r.Get("coins", i);
                r.Set("used", i, 0, "zero", V("i", i), "zero", T("c", S(c)));
                while (true)
                {
                    var fit = c <= rest;
                    r.Compare(i, rest, fit, "fit", V("i", i, "r", rest), fit ? "fit_yes" : "fit_no", T("c", S(c), "r", S(rest)));
                    if (!fit) break;
                    r.Point("r", rest - c, "take", V("i", i, "r", rest), "take", T("c", S(c), "r", S(rest), "m", S(rest - c)));
                    rest -= c;
                    var u = r.Get("used", i) + 1;
                    r.Set("used", i, u, null, null, "used_up", T("c", S(c), "u", S(u)));
                    r.Push("paid", c, null, null, "cnt_up", T("n", S(r.ListOf("paid").Count + 1), "c", S(c)));
                }
            }
            var cnt = r.ListOf("paid").Count;
            var left = rest > 0;
            r.Step("left", V("r", rest), left ? "left_yes" : "left_no", left ? T("r", S(rest)) : T());
            if (left)
            {
                r.Step("fail", V("r", rest), "fail", T("r", S(rest)));
                return -1;
            }
            r.Step("done", V("cnt", cnt), "done", T("n", S(cnt)));
            return cnt;
        }

        private static void AddTask(OpRecorder r, int a, int b)
        {
            var n = r.Ptr["n"];
            if (n == MaxTasks) throw new InvalidOperationException("予定は " + MaxTasks + " 個まで。");
            if (a < 0 || b > MaxTime || a >= b) throw new InvalidOperationException("予定は 0 ≦ 開始 < 終了 ≦ " + MaxTime + "（" + a + " 時〜" + b + " 時は使えない）。");
            r.Set("s", n, a, "tadd", V("a", a, "b", b), "tadd", T("i", S(n), "a", S(a), "b", S(b)));
            r.Set("e", n, b, null, null, "tadd_e", T("i", S(n), "b", S(b)));
            r.Point("n", n + 1, null, null, "n_up", T("n", S(n + 1)));
        }

        private static int Schedule(OpRecorder r)
        {
            var n = r.Ptr["n"];
            r.Point("cnt", 0, "reset", null, "reset", T());
            r.Point("last", 0, null, null, "last0", T());
            var last = 0;
            while (true)
            {
                r.Point("best", -1, "round", V("last", last), "round", T("last", S(last)));
                var best = -1;
                for (var i = 0; ; i++)
                {
                    var go = i < n;
                    r.Point("i", i, "scan", V("i", i), go ? "scan_yes" : "scan_no", T("i", S(i), "n", S(n)));
                    if (!go) break;
                    int a = r.Get("s", i), b = r.Get("e", i);
                    var eb = best < 0 ? -1 : r.Get("e", best);
                    var ok = a >= last && (best < 0 || b < eb);
                    var key = a < last ? "cand_early" : ok ? "cand_yes" : "cand_no";
                    r.Compare(i, best, ok, "cand", V("i", i, "best", best), key,
                        a < last ? T("i", S(i), "a", S(a), "last", S(last)) : T("i", S(i), "a", S(a), "b", S(b), "last", S(last), "eb", best < 0 ? "なし" : S(eb)));
                    if (!ok) continue;
                    best = i;
                    r.Point("best", i, "better", V("i", i), "better", T("i", S(i), "b", S(b)));
                }
                var none = best < 0;
                r.Step("none", V("best", best), none ? "none_yes" : "none_no", none ? T() : T("best", S(best), "b", S(r.Get("e", best))));
                if (none) break;
                var cnt = r.Ptr["cnt"];
                r.Set("pick", cnt, best, "pick", V("best", best), "pick", T("best", S(best), "a", S(r.Get("s", best)), "b", S(r.Get("e", best))));
                r.Point("cnt", cnt + 1, null, null, "pcnt_up", T("n", S(cnt + 1)));
                last = r.Get("e", best);
                r.Point("last", last, "last", V("best", best), "last_set", T("last", S(last)));
            }
            return r.Ptr["cnt"];
        }

        // ---- 状態の読み方 ----

        /// <summary>C のテスト用の main と同じ形（硬貨：" nc / coins / used"、区間：" n cnt / s / e / pick"）。</summary>
        public string Dump(ArrayState s, string variantId)
        {
            if (variantId == "coin")
            {
                var nc = P(s, "nc");
                return " " + S(nc) + " /" + Join(Arr(s, "coins", nc)) + " /" + Join(Arr(s, "used", nc));
            }
            int n = P(s, "n"), cnt = P(s, "cnt");
            return " " + S(n) + " " + S(cnt) + " /" + Join(Arr(s, "s", n)) + " /" + Join(Arr(s, "e", n)) + " /" + Join(Arr(s, "pick", cnt));
        }

        public static List<(int a, int b)> Tasks(ArrayState s) => Enumerable.Range(0, P(s, "n")).Select(i => (Arr(s, "s", i + 1)[i], Arr(s, "e", i + 1)[i])).ToList();

        public string Show(ArrayState s, string variantId)
        {
            if (variantId == "coin")
                return "硬貨 " + CoinSet(Coins(s)) + (s.Pointers.ContainsKey("r") ? "。残り r = " + P(s, "r") + "、使った硬貨 [" + string.Join(", ", s.List("paid").Select(S)) + "]" : "");
            return "予定 " + string.Join("、", Tasks(s).Select((t, i) => i + "（" + t.a + "〜" + t.b + "）")) +
                   "。選んだ予定 [" + string.Join(", ", Arr(s, "pick", P(s, "cnt")).Select(S)) + "]";
        }

        public string ProblemText(IReadOnlyList<int> ops, string variantId)
        {
            if (variantId == "coin")
            {
                var (coins, x) = CoinsOf(ops);
                return "硬貨 " + CoinSet(coins) + " で " + x + " を払う";
            }
            var tasks = TasksOf(ops);
            return "予定 " + string.Join("、", tasks.Select((t, i) => i + "（" + t.a + "〜" + t.b + " 時）"));
        }

        private static List<(int a, int b)> TasksOf(IReadOnlyList<int> ops) =>
            ops.Select(StructureOps.Decode).Where(d => d.code == 3).Select(d => (d.a, d.b)).ToList();

        public GridView View(ArrayState s, AlgoEvent e, string variantId) => variantId == "coin" ? CoinView(s, e) : IntervalView(s, e);

        /// <summary>硬貨の両替は、最少の枚数（動的計画法で求める値）とくらべる。</summary>
        public override string ExampleNote(IReadOnlyList<int> ops, string variantId)
        {
            if (variantId != "coin") return "";
            var (coins, x) = CoinsOf(ops);
            int g = GreedyCoins(coins, x), best = MinCoins(coins, x);
            return "（くらべる）最少の枚数は " + (best < 0 ? "払えない" : best + " 枚") + (best == g ? "。この問題では貪欲法も最少になる。" : "。貪欲法は最少にならない。");
        }

        private static GridView CoinView(ArrayState s, AlgoEvent e)
        {
            var coins = Coins(s);
            var paid = s.List("paid").ToList();
            var paying = s.Pointers.ContainsKey("r");
            var cols = Math.Max(1, Math.Max(coins.Count, paid.Count));
            var g = GridView.Make(2, cols);
            g.RowLabels[0] = "硬貨（大きい順）";
            g.RowLabels[1] = "使った硬貨";
            var i = P(s, "i", -1);
            for (var k = 0; k < coins.Count; k++)
            {
                var idx = coins.Count - 1 - k; // 大きい順の k 番目は coins[idx]
                var role = !paying ? GridRole.Normal : idx == i ? GridRole.Compared : idx > i ? GridRole.Dim : GridRole.Normal;
                if (e != null && e.Kind == EventKind.Assign && e.Name == "coins" && e.A == idx) role = GridRole.Written;
                g.Put(0, k, S(coins[idx]), role);
            }
            for (var k = 0; k < paid.Count; k++)
                g.Put(1, k, S(paid[k]), e != null && e.Kind == EventKind.Push && k == paid.Count - 1 ? GridRole.Written : GridRole.Chosen);
            if (paying)
            {
                var x = P(s, "x");
                g.Lines.Add("払う金額 x = " + x + "　残り r = " + P(s, "r") + "　使った枚数 cnt = " + paid.Count);
                if (i < 0 && e != null && (e.LineId == "left" || e.LineId == "fail" || e.LineId == "done" || e.Kind == EventKind.Return))
                {
                    var best = MinCoins(coins, x);
                    g.Lines.Add("（くらべる）最少の枚数は " + (best < 0 ? "払えない" : best + " 枚") + "（求め方は動的計画法の教材）");
                }
            }
            else g.Lines.Add("pay を行うと、大きい硬貨から使っていく");
            return g;
        }

        private static GridView IntervalView(ArrayState s, AlgoEvent e)
        {
            var tasks = Tasks(s);
            var g = GridView.Make(Math.Max(1, tasks.Count), MaxTime);
            for (var c = 0; c < MaxTime; c++) g.ColLabels[c] = S(c);
            var picks = Arr(s, "pick", P(s, "cnt"));
            var scheduling = s.Pointers.ContainsKey("last");
            int last = P(s, "last"), best = P(s, "best", -1), cur = P(s, "i", -1);
            var scanning = e != null && (e.LineId == "cand" || e.LineId == "better");
            for (var t = 0; t < tasks.Count; t++)
            {
                g.RowLabels[t] = "予定 " + t;
                var role = picks.Contains(t) ? GridRole.Chosen
                    : scheduling && scanning && t == cur ? GridRole.Compared
                    : scheduling && t == best ? GridRole.Pointed
                    : scheduling && tasks[t].a < last ? GridRole.Dim : GridRole.Normal;
                if (e != null && e.Kind == EventKind.Assign && e.Name == "s" && e.A == t) role = GridRole.Written;
                for (var c = tasks[t].a; c < tasks[t].b; c++) g.Put(t, c, c == tasks[t].a ? S(tasks[t].a) + "〜" + S(tasks[t].b) : "", role);
            }
            if (tasks.Count == 0) g.Lines.Add("task で予定を足す");
            if (scheduling)
            {
                g.Lines.Add("last = " + last + "（これより前に始まる予定は選べない）" + (best >= 0 ? "　今の候補 best = 予定 " + best : ""));
                g.Lines.Add("選んだ予定：" + (picks.Count == 0 ? "まだ無い" : string.Join("、", picks.Select(p => "予定 " + p))));
            }
            return g;
        }

        public IReadOnlyList<GridParam> Params(string variantId)
        {
            if (variantId == "coin") return CoinParams();
            OpCodes(variantId);
            return new[] { new GridParam("予定の数", "count", 1, MaxTasks) }
                .Concat(Enumerable.Range(0, MaxTasks).SelectMany(k => new[]
                {
                    new GridParam("予定 " + k, "開始", 0, MaxTime - 1, k), new GridParam("予定 " + k, "終了", 1, MaxTime, k),
                })).ToList();
        }

        public int[] ParamsOf(IReadOnlyList<int> ops, string variantId)
        {
            if (variantId == "coin") return CoinParamsOf(ops);
            var tasks = TasksOf(ops);
            var v = new List<int> { Math.Max(1, tasks.Count) };
            for (var k = 0; k < MaxTasks; k++)
            {
                var (a, b) = k < tasks.Count ? tasks[k] : (k, k + 2);
                v.Add(a);
                v.Add(b);
            }
            return v.ToArray();
        }

        public int[] OpsOf(IReadOnlyList<int> v, string variantId)
        {
            if (variantId == "coin") return CoinOpsOf(v);
            return Enumerable.Range(0, v[0]).Select(k => StructureOps.Encode(3, v[1 + 2 * k], v[2 + 2 * k])).Append(StructureOps.Encode(4)).ToArray();
        }

        public int[] RandomOps(SplitMix64 rng, int count, string variantId)
        {
            if (variantId == "coin") return RandomCoins(rng);
            OpCodes(variantId);
            var n = rng.NextInt(3, MaxTasks);
            var ops = new List<int>();
            for (var k = 0; k < n; k++)
            {
                var a = rng.NextInt(0, MaxTime - 2);
                ops.Add(StructureOps.Encode(3, a, rng.NextInt(a + 1, Math.Min(MaxTime, a + 5))));
            }
            ops.Add(StructureOps.Encode(4));
            return ops.ToArray();
        }
    }

    /// <summary>
    /// 動的計画法（最適化研究室、第 6 段階②）：小さい部分問題の答えを表に書き、その表を使い回して大きい問題の答えを求める。
    /// 書き方 coin は硬貨の最少枚数（dp[v] = 金額 v を払う最少枚数。1 次元の表）。書き方 knap は 0/1 ナップサック
    /// （dp[i][c] = 品物 1〜i から選び、重さの合計が c 以下のときの価値の合計の最大。2 次元の表）。
    /// 処理と行の印は表示する C のコードと一対一で、gcc で一致をテストしている。
    /// </summary>
    public sealed class DynamicProgramming : OptimizationBase, IGridAlgorithm
    {
        public const string Id = "info.opt.dp";
        public const int Inf = 99, MaxItems = 5, MaxWeight = 6, MaxValue = 30, MaxCap = 10;
        private const int Width = MaxCap + 1;
        public static readonly DynamicProgramming Instance = new DynamicProgramming();

        string IArrayAlgorithm.Id => Id;
        public override IReadOnlyList<string> VariantIds { get; } = new[] { "coin", "knap" };
        public IReadOnlyList<(string yes, string no)> Outcomes { get; } = new[] { ("use_yes", "use_no"), ("take_yes", "take_no") };
        public int Capacity => MaxItems;

        public override IReadOnlyList<StructureOp> Operations { get; } = new[]
        {
            new StructureOp(1, "coin", "硬貨の種類を足す（小さい順）", "v"),
            new StructureOp(2, "pay", "金額 x を払う最少枚数", "x"),
            new StructureOp(3, "item", "品物を足す（重さ a・価値 b）", "a", "b"),
            new StructureOp(4, "pack", "容量 c のナップサックに詰める", "c"),
        };

        protected override IReadOnlyDictionary<string, int[]> Codes { get; } = new Dictionary<string, int[]> { ["coin"] = new[] { 1, 2 }, ["knap"] = new[] { 3, 4 } };

        private static string[] Use => new[] { "c", "v", "d", "cur" };
        private static string[] Take => new[] { "i", "c", "w", "b", "d", "cur" };

        public IReadOnlyDictionary<string, IReadOnlyCollection<string>> TextKeys { get; } =
            new Dictionary<string, IReadOnlyCollection<string>>
            {
                ["start"] = new string[0], ["op"] = new[] { "k", "op" }, ["ret"] = new[] { "op", "r" },
                ["cadd"] = new[] { "v", "k" }, ["nc_up"] = new[] { "n" },
                // 硬貨
                ["pay_x"] = new[] { "x" }, ["base"] = new string[0],
                ["amount_yes"] = new[] { "v", "x" }, ["amount_no"] = new[] { "v", "x" }, ["inf"] = new[] { "v" },
                ["kind_yes"] = new[] { "i", "c" }, ["kind_no"] = new[] { "i" },
                ["use_big"] = new[] { "c", "v" }, ["use_yes"] = Use, ["use_no"] = Use, ["set"] = new[] { "v", "c", "m" },
                ["check_yes"] = new[] { "x" }, ["check_no"] = new[] { "x", "m" }, ["fail"] = new[] { "x" }, ["done"] = new[] { "x", "m" },
                // ナップサック
                ["iadd"] = new[] { "k", "a", "b" }, ["vadd"] = new[] { "k", "b" }, ["n_up"] = new[] { "n" },
                ["pack_c"] = new[] { "c" }, ["row0_begin"] = new string[0],
                ["row0_yes"] = new[] { "c", "cap" }, ["row0_no"] = new[] { "c", "cap" }, ["zero"] = new[] { "c" },
                ["item_yes"] = new[] { "i", "w", "b" }, ["item_no"] = new[] { "i", "n" },
                ["cap_yes"] = new[] { "i", "c" }, ["cap_no"] = new[] { "i", "c", "cap" },
                ["skip"] = new[] { "i", "c", "d" },
                ["take_heavy"] = new[] { "i", "c", "w" }, ["take_yes"] = Take, ["take_no"] = Take, ["put"] = new[] { "i", "c", "m" },
                ["pdone"] = new[] { "n", "cap", "m" },
            };

        public Trace Run(IReadOnlyList<int> input, string variantId, int target = 0)
        {
            OpCodes(variantId);
            var r = new OpRecorder();
            var initial = new Dictionary<string, int> { ["nc"] = 0, ["n"] = 0 };
            foreach (var kv in initial) r.Ptr[kv.Key] = kv.Value;
            for (var k = 0; k < input.Count; k++)
            {
                var (code, a, b) = StructureOps.Decode(input[k]);
                CheckOp(code, variantId);
                var opText = StructureOps.Format(this, input[k]);
                r.Op(k, opText);
                switch (code)
                {
                    case 1: AddCoin(r, a); r.Return(0, opText); break;
                    case 2: CheckPay(r, a); r.Return(Pay(r, a), opText); break;
                    case 3: AddItem(r, a, b); r.Return(0, opText); break;
                    default: r.Return(Pack(r, a), opText); break;
                }
            }
            return r.Build(new ArrayState(new int[0], pointers: initial));
        }

        public static string Num(int v) => v >= Inf ? "∞" : S(v);

        private static int Pay(OpRecorder r, int x)
        {
            var nc = r.Ptr["nc"];
            r.Point("x", x, null, null, "pay_x", T("x", S(x)));
            r.Set("dp", 0, 0, "base", null, "base", T());
            for (var v = 1; ; v++)
            {
                var go = v <= x;
                r.Point("v", v, "amount", V("v", v), go ? "amount_yes" : "amount_no", T("v", S(v), "x", S(x)));
                if (!go) break;
                r.Set("dp", v, Inf, "inf", V("v", v), "inf", T("v", S(v)));
                for (var i = 0; ; i++)
                {
                    var more = i < nc;
                    r.Point("i", i, "kind", V("v", v, "i", i), more ? "kind_yes" : "kind_no", more ? T("i", S(i), "c", S(r.Get("coins", i))) : T("i", S(i)));
                    if (!more) break;
                    var c = r.Get("coins", i);
                    if (c > v)
                    {
                        r.Compare(v, i, false, "use", V("v", v, "i", i), "use_big", T("c", S(c), "v", S(v)));
                        continue;
                    }
                    int d = r.Get("dp", v - c), cur = r.Get("dp", v);
                    var better = d + 1 < cur;
                    r.Compare(v, i, better, "use", V("v", v, "i", i), better ? "use_yes" : "use_no", T("c", S(c), "v", S(v), "d", Num(d), "cur", Num(cur)));
                    if (better) r.Set("dp", v, d + 1, "set", V("v", v, "i", i), "set", T("v", S(v), "c", S(c), "m", S(d + 1)));
                }
            }
            var m = r.Get("dp", x);
            var inf = m == Inf;
            r.Step("check", V("x", x), inf ? "check_yes" : "check_no", inf ? T("x", S(x)) : T("x", S(x), "m", S(m)));
            if (inf)
            {
                r.Step("fail", V("x", x), "fail", T("x", S(x)));
                return -1;
            }
            r.Step("done", V("x", x), "done", T("x", S(x), "m", S(m)));
            return m;
        }

        private static void AddItem(OpRecorder r, int a, int b)
        {
            var n = r.Ptr["n"];
            if (n == MaxItems) throw new InvalidOperationException("品物は " + MaxItems + " 個まで。");
            if (a < 1 || a > MaxWeight) throw new InvalidOperationException("重さは 1〜" + MaxWeight + "。");
            if (b < 1 || b > MaxValue) throw new InvalidOperationException("価値は 1〜" + MaxValue + "。");
            r.Set("w", n, a, "iadd", V("a", a, "b", b), "iadd", T("k", S(n + 1), "a", S(a), "b", S(b)));
            r.Set("val", n, b, null, null, "vadd", T("k", S(n), "b", S(b)));
            r.Point("n", n + 1, null, null, "n_up", T("n", S(n + 1)));
        }

        private static int Pack(OpRecorder r, int cap)
        {
            if (cap > MaxCap) throw new InvalidOperationException("容量は 0〜" + MaxCap + "。");
            var n = r.Ptr["n"];
            r.Point("cap", cap, null, null, "pack_c", T("c", S(cap)));
            r.Point("i", 0, null, null, "row0_begin", T());
            for (var c = 0; ; c++)
            {
                var go = c <= cap;
                r.Point("c", c, "init", V("c", c), go ? "row0_yes" : "row0_no", T("c", S(c), "cap", S(cap)));
                if (!go) break;
                r.Set("dp", c, 0, "zero", V("c", c), "zero", T("c", S(c)));
            }
            for (var i = 1; ; i++)
            {
                var go = i <= n;
                r.Point("i", i, "item", V("i", i), go ? "item_yes" : "item_no",
                    go ? T("i", S(i), "w", S(r.Get("w", i - 1)), "b", S(r.Get("val", i - 1))) : T("i", S(i), "n", S(n)));
                if (!go) break;
                int w = r.Get("w", i - 1), b = r.Get("val", i - 1);
                for (var c = 0; ; c++)
                {
                    var more = c <= cap;
                    r.Point("c", c, "cap", V("i", i, "c", c), more ? "cap_yes" : "cap_no", more ? T("i", S(i), "c", S(c)) : T("i", S(i), "c", S(c), "cap", S(cap)));
                    if (!more) break;
                    var up = r.Get("dp", (i - 1) * Width + c);
                    r.Set("dp", i * Width + c, up, "skip", V("i", i, "c", c), "skip", T("i", S(i), "c", S(c), "d", S(up)));
                    if (w > c)
                    {
                        r.Compare(i, c, false, "take", V("i", i, "c", c), "take_heavy", T("i", S(i), "c", S(c), "w", S(w)));
                        continue;
                    }
                    var d = r.Get("dp", (i - 1) * Width + c - w);
                    var take = d + b > up;
                    r.Compare(i, c, take, "take", V("i", i, "c", c), take ? "take_yes" : "take_no",
                        T("i", S(i), "c", S(c), "w", S(w), "b", S(b), "d", S(d), "cur", S(up)));
                    if (take) r.Set("dp", i * Width + c, d + b, "put", V("i", i, "c", c), "put", T("i", S(i), "c", S(c), "m", S(d + b)));
                }
            }
            var m = r.Get("dp", n * Width + cap);
            r.Step("done", V("cap", cap), "pdone", T("n", S(n), "cap", S(cap), "m", S(m)));
            return m;
        }

        // ---- 状態の読み方 ----

        /// <summary>C のテスト用の main と同じ形（硬貨：" nc / coins / dp[0..20]"、ナップサック：" n / w / val / dp[0..5][0..10]"）。</summary>
        public string Dump(ArrayState s, string variantId)
        {
            if (variantId == "coin")
            {
                var nc = P(s, "nc");
                return " " + S(nc) + " /" + Join(Arr(s, "coins", nc)) + " /" + Join(Arr(s, "dp", MaxPay + 1));
            }
            var n = P(s, "n");
            return " " + S(n) + " /" + Join(Arr(s, "w", n)) + " /" + Join(Arr(s, "val", n)) + " /" + Join(Arr(s, "dp", (MaxItems + 1) * Width));
        }

        public static List<(int w, int v)> Items(ArrayState s)
        {
            var n = P(s, "n");
            var w = Arr(s, "w", n);
            var v = Arr(s, "val", n);
            return Enumerable.Range(0, n).Select(i => (w[i], v[i])).ToList();
        }

        public string Show(ArrayState s, string variantId)
        {
            if (variantId == "coin")
                return "硬貨 " + CoinSet(Coins(s)) + (s.Pointers.ContainsKey("x") ? "。dp = [" + string.Join(", ", Arr(s, "dp", P(s, "x") + 1).Select(Num)) + "]" : "");
            return "品物 " + string.Join("、", Items(s).Select((t, i) => (i + 1) + "（重さ " + t.w + "・価値 " + t.v + "）"));
        }

        public string ProblemText(IReadOnlyList<int> ops, string variantId)
        {
            if (variantId == "coin")
            {
                var (coins, x) = CoinsOf(ops);
                return "硬貨 " + CoinSet(coins) + " で " + x + " を払う";
            }
            var (items, cap) = ItemsOf(ops);
            return "品物 " + string.Join("、", items.Select((t, i) => (i + 1) + "（重さ " + t.w + "・価値 " + t.v + "）")) + "、容量 " + cap;
        }

        private static (List<(int w, int v)> items, int cap) ItemsOf(IReadOnlyList<int> ops)
        {
            var items = new List<(int, int)>();
            var cap = 0;
            foreach (var op in ops)
            {
                var (code, a, b) = StructureOps.Decode(op);
                if (code == 3) items.Add((a, b));
                else if (code == 4) cap = a;
            }
            return (items, cap);
        }

        public GridView View(ArrayState s, AlgoEvent e, string variantId) => variantId == "coin" ? CoinView(s, e) : KnapView(s, e);

        private static GridView CoinView(ArrayState s, AlgoEvent e)
        {
            var coins = Coins(s);
            if (!s.Pointers.ContainsKey("x"))
            {
                var empty = GridView.Make(1, Math.Max(1, coins.Count));
                empty.RowLabels[0] = "硬貨";
                for (var k = 0; k < coins.Count; k++) empty.Put(0, k, S(coins[k]), GridRole.Normal);
                empty.Lines.Add("pay を行うと、dp の表を金額の小さい順に作る");
                return empty;
            }
            var x = P(s, "x");
            var v = P(s, "v", 0);
            // 状態は今の処理の後。pay を始めた直後（x を決めた）は空の表、dp[0] を書いた直後は dp[0] だけ。
            // それ以外は v より前の金額と、dp[v] = INF を書いた後の今の v（金額の条件を調べた直後はまだ）
            var fresh = e != null && e.Kind == EventKind.Point && e.Name == "x";
            var atBase = e != null && e.LineId == "base";
            var g = GridView.Make(1, x + 1);
            g.RowLabels[0] = "dp[v]";
            for (var c = 0; c <= x; c++)
            {
                g.ColLabels[c] = S(c);
                var shown = !fresh && (atBase ? c == 0 : c < v || (c == v && (e == null || e.LineId != "amount")) || v > x);
                if (shown) g.Put(0, c, Num(Arr(s, "dp", c + 1)[c]), GridRole.Normal);
            }
            if (e != null && e.Kind == EventKind.Assign && e.Name == "dp") g.Put(0, e.A, Num(Arr(s, "dp", e.A + 1)[e.A]), GridRole.Written);
            if (e != null && e.LineId == "use" && e.TextKey != "use_big")
            {
                var c = Arr(s, "coins", P(s, "nc"))[e.B];
                g.Mark(0, e.A - c, GridRole.Compared);
                g.Mark(0, e.A, GridRole.Pointed);
            }
            else if (v <= x && v >= 1 && e != null && e.LineId != "amount" && g.Roles[0, v] == GridRole.Normal) g.Mark(0, v, GridRole.Pointed);
            g.Lines.Add("硬貨 " + CoinSet(coins) + "　dp[v] は金額 v を払う最少枚数（∞ は払えない）");
            if (v >= 1 && v <= x && e != null && e.LineId != "amount")
                g.Lines.Add("今の金額 v = " + v + "：硬貨 c を最後に使うなら dp[v − c] + 1 枚");
            return g;
        }

        private static GridView KnapView(ArrayState s, AlgoEvent e)
        {
            var items = Items(s);
            if (!s.Pointers.ContainsKey("cap"))
            {
                var g0 = GridView.Make(Math.Max(1, items.Count), 2);
                g0.ColLabels[0] = "重さ";
                g0.ColLabels[1] = "価値";
                for (var k = 0; k < items.Count; k++)
                {
                    g0.RowLabels[k] = "品物 " + (k + 1);
                    g0.Put(k, 0, S(items[k].w), GridRole.Normal);
                    g0.Put(k, 1, S(items[k].v), GridRole.Normal);
                }
                g0.Lines.Add("pack を行うと、dp の表を 1 行ずつ作る");
                return g0;
            }
            int cap = P(s, "cap"), n = items.Count, i = P(s, "i", 0), cc = P(s, "c", 0);
            var dp = Arr(s, "dp", (MaxItems + 1) * Width);
            var g = GridView.Make(n + 1, cap + 1);
            for (var c = 0; c <= cap; c++) g.ColLabels[c] = S(c);
            for (var row = 0; row <= n; row++) g.RowLabels[row] = row == 0 ? "なし" : "品物 " + row + "（" + items[row - 1].w + "・" + items[row - 1].v + "）";
            var probe = e != null && (e.LineId == "init" || e.LineId == "cap");
            var fresh = e != null && e.Kind == EventKind.Point && e.Name == "cap"; // 容量を決めた直後は空の表
            var rowStart = e != null && (e.LineId == "item" || e.Name == "i");
            for (var row = 0; row <= n; row++)
            for (var c = 0; c <= cap; c++)
            {
                var done = row < i || (row == i && !rowStart && (c < cc || (c == cc && !probe)));
                if (i > n) done = true;
                if (fresh) done = false;
                if (done) g.Put(row, c, S(dp[row * Width + c]), GridRole.Normal);
            }
            if (e != null && e.Kind == EventKind.Assign && e.Name == "dp")
            {
                int row = e.A / Width, c = e.A % Width;
                g.Put(row, c, S(dp[e.A]), GridRole.Written);
                if (e.LineId == "skip") g.Mark(row - 1, c, GridRole.Compared);
                if (e.LineId == "put") g.Mark(row - 1, c - items[row - 1].w, GridRole.Compared);
            }
            if (e != null && e.LineId == "take")
            {
                g.Mark(e.A, e.B, GridRole.Pointed);
                g.Mark(e.A - 1, e.B, GridRole.Compared);
                if (e.TextKey != "take_heavy") g.Mark(e.A - 1, e.B - items[e.A - 1].w, GridRole.Compared);
            }
            g.Lines.Add("dp[i][c]：品物 1〜i から選び、重さの合計が c 以下のときの価値の合計の最大");
            if (i > n)
            {
                var chosen = Chosen(items, dp, cap);
                g.Lines.Add("答え dp[" + n + "][" + cap + "] = " + dp[n * Width + cap] + "。選ぶ品物（表を下からさかのぼる）：" +
                            (chosen.Count == 0 ? "なし" : string.Join("、", chosen.Select(k => "品物 " + k))));
            }
            return g;
        }

        /// <summary>表を下の行からさかのぼって、選んだ品物（1 から数える）を求める（dp[i][c] が上の行と違えば品物 i を選んだ）。</summary>
        public static List<int> Chosen(IReadOnlyList<(int w, int v)> items, IReadOnlyList<int> dp, int cap)
        {
            var list = new List<int>();
            var c = cap;
            for (var i = items.Count; i >= 1; i--)
            {
                if (dp[i * Width + c] == dp[(i - 1) * Width + c]) continue;
                list.Add(i);
                c -= items[i - 1].w;
            }
            list.Reverse();
            return list;
        }

        /// <summary>0/1 ナップサックの最大の価値（問題の確かめ用。テストで総当たりと突き合わせる）。</summary>
        public static int Knapsack(IReadOnlyList<(int w, int v)> items, int cap)
        {
            var best = new int[cap + 1];
            foreach (var (w, v) in items)
                for (var c = cap; c >= w; c--) best[c] = Math.Max(best[c], best[c - w] + v);
            return best[cap];
        }

        public IReadOnlyList<GridParam> Params(string variantId)
        {
            if (variantId == "coin") return CoinParams();
            OpCodes(variantId);
            return new[] { new GridParam("品物の数", "count", 1, MaxItems) }
                .Concat(Enumerable.Range(0, MaxItems).SelectMany(k => new[]
                {
                    new GridParam("品物 " + (k + 1), "重さ", 1, MaxWeight, k), new GridParam("品物 " + (k + 1), "価値", 1, MaxValue, k),
                }))
                .Append(new GridParam("容量", "c", 0, MaxCap)).ToList();
        }

        public int[] ParamsOf(IReadOnlyList<int> ops, string variantId)
        {
            if (variantId == "coin") return CoinParamsOf(ops);
            var (items, cap) = ItemsOf(ops);
            var v = new List<int> { Math.Max(1, items.Count) };
            for (var k = 0; k < MaxItems; k++)
            {
                var (w, b) = k < items.Count ? items[k] : (1 + k % MaxWeight, 2 + k);
                v.Add(w);
                v.Add(b);
            }
            v.Add(cap);
            return v.ToArray();
        }

        public int[] OpsOf(IReadOnlyList<int> v, string variantId)
        {
            if (variantId == "coin") return CoinOpsOf(v);
            return Enumerable.Range(0, v[0]).Select(k => StructureOps.Encode(3, v[1 + 2 * k], v[2 + 2 * k])).Append(StructureOps.Encode(4, v[1 + 2 * MaxItems])).ToArray();
        }

        public int[] RandomOps(SplitMix64 rng, int count, string variantId)
        {
            if (variantId == "coin") return RandomCoins(rng);
            OpCodes(variantId);
            var n = rng.NextInt(2, MaxItems);
            var ops = new List<int>();
            for (var k = 0; k < n; k++) ops.Add(StructureOps.Encode(3, rng.NextInt(1, MaxWeight), rng.NextInt(1, 20)));
            ops.Add(StructureOps.Encode(4, rng.NextInt(1, MaxCap)));
            return ops.ToArray();
        }
    }

    /// <summary>
    /// バックトラッキング（最適化研究室、第 6 段階②）：N クイーン。1 行ずつクイーンを置き、それまでのどのクイーンとも同じ列・同じ斜めにならない列を探す。
    /// 置けたら次の行へ（再帰）、どの列にも置けなければ戻って（関数から戻って）前の行の次の列を試す。解はすべて数え、見つけた解を sol に書く。
    /// 処理と行の印は表示する C のコードと一対一で、gcc で一致をテストしている。
    /// </summary>
    public sealed class Queens : OptimizationBase, IGridAlgorithm
    {
        public const string Id = "info.opt.queens";
        public const int MaxN = 6, MaxSolutions = 10;
        public static readonly Queens Instance = new Queens();

        string IArrayAlgorithm.Id => Id;
        public override IReadOnlyList<string> VariantIds { get; } = new[] { "all" };
        public IReadOnlyList<(string yes, string no)> Outcomes { get; } = new[] { ("hit_yes", "hit_no") };
        public int Capacity => MaxN;

        public override IReadOnlyList<StructureOp> Operations { get; } = new[] { new StructureOp(1, "queens", "n × n の盤で解をすべて数える", "n") };

        protected override IReadOnlyDictionary<string, int[]> Codes { get; } = new Dictionary<string, int[]> { ["all"] = new[] { 1 } };

        private static string[] Hit => new[] { "row", "col", "r", "q" };

        public IReadOnlyDictionary<string, IReadOnlyCollection<string>> TextKeys { get; } =
            new Dictionary<string, IReadOnlyCollection<string>>
            {
                ["start"] = new string[0], ["op"] = new[] { "k", "op" }, ["ret"] = new[] { "op", "r" },
                ["setn"] = new[] { "n" }, ["count0"] = new string[0],
                ["enter"] = new[] { "row" }, ["leave"] = new[] { "row" },
                ["full_yes"] = new[] { "row" }, ["full_no"] = new[] { "row" },
                ["solve"] = new[] { "k", "cols" }, ["count_up"] = new[] { "k" },
                ["try_yes"] = new[] { "row", "col" }, ["try_no"] = new[] { "row", "col" }, ["ok1"] = new[] { "row", "col" },
                ["chk_yes"] = new[] { "row", "col", "r" }, ["chk_no"] = new[] { "row", "col", "r" },
                ["hit_yes"] = Hit, ["hit_no"] = Hit, ["ok0"] = new string[0],
                ["ok_yes"] = new[] { "row", "col" }, ["ok_no"] = new[] { "row", "col" },
                ["put"] = new[] { "row", "col" }, ["down"] = new[] { "row", "next" },
                ["done"] = new[] { "n", "m" },
            };

        public Trace Run(IReadOnlyList<int> input, string variantId, int target = 0)
        {
            OpCodes(variantId);
            var r = new OpRecorder();
            var initial = new Dictionary<string, int> { ["n"] = 0, ["count"] = 0 };
            foreach (var kv in initial) r.Ptr[kv.Key] = kv.Value;
            for (var k = 0; k < input.Count; k++)
            {
                var (code, a, _) = StructureOps.Decode(input[k]);
                CheckOp(code, variantId);
                if (a < 1 || a > MaxN) throw new InvalidOperationException("盤の大きさ n は 1〜" + MaxN + "。");
                var opText = StructureOps.Format(this, input[k]);
                r.Op(k, opText);
                r.Point("n", a, "setn", V("m", a), "setn", T("n", S(a)));
                r.Point("count", 0, null, null, "count0", T());
                Place(r, 0);
                var m = r.Ptr["count"];
                r.Step("done", V("count", m), "done", T("n", S(a), "m", S(m)));
                r.Return(m, opText);
            }
            return r.Build(new ArrayState(new int[0], pointers: initial));
        }

        private static void Place(OpRecorder r, int row)
        {
            var n = r.Ptr["n"];
            r.Call("place", row, null, V("row", row), "enter", T("row", S(row)));
            var full = row == n;
            r.Step("full", V("row", row), full ? "full_yes" : "full_no", T("row", S(row)));
            if (full)
            {
                var code = 0;
                for (var k = 0; k < n; k++) code = code * 10 + r.Get("q", k);
                var cnt = r.Ptr["count"];
                if (cnt == MaxSolutions) throw new InvalidOperationException("解を書く場所（" + MaxSolutions + " 個）を超えた（エンジンの誤り）。");
                r.Set("sol", cnt, code, "solve", V("code", code), "solve", T("k", S(cnt + 1), "cols", Cols(code, n)));
                r.Point("count", cnt + 1, null, null, "count_up", T("k", S(cnt + 1)));
                r.Leave(0, null, null, "leave", T("row", S(row)));
                return;
            }
            for (var col = 0; ; col++)
            {
                var go = col < n;
                r.Point("col", col, "try", V("row", row, "col", col), go ? "try_yes" : "try_no", T("row", S(row), "col", S(col)));
                if (!go) break;
                r.Point("ok", 1, null, null, "ok1", T("row", S(row), "col", S(col)));
                var ok = true;
                for (var q = 0; ; q++)
                {
                    var more = q < row && ok;
                    r.Point("r", q, "chk", V("row", row, "col", col, "r", q), more ? "chk_yes" : "chk_no", T("row", S(row), "col", S(col), "r", S(q)));
                    if (!more) break;
                    var qr = r.Get("q", q);
                    var hit = qr == col || qr - col == row - q || col - qr == row - q;
                    r.Compare(q, col, hit, "hit", V("row", row, "col", col, "r", q), hit ? "hit_yes" : "hit_no", T("row", S(row), "col", S(col), "r", S(q), "q", S(qr)));
                    if (!hit) continue;
                    ok = false;
                    r.Point("ok", 0, null, null, "ok0", T());
                }
                r.Step("ok", V("row", row, "col", col), ok ? "ok_yes" : "ok_no", T("row", S(row), "col", S(col)));
                if (!ok) continue;
                r.Set("q", row, col, "put", V("row", row, "col", col), "put", T("row", S(row), "col", S(col)));
                r.Step("down", V("row", row, "col", col), "down", T("row", S(row), "next", S(row + 1)));
                Place(r, row + 1);
            }
            r.Leave(0, null, null, "leave", T("row", S(row)));
        }

        /// <summary>解の数（q[0] q[1] … を 10 進の桁にしたもの）を、行ごとの列の並びに。</summary>
        public static string Cols(int code, int n)
        {
            var d = new int[n];
            for (var k = n - 1; k >= 0; k--) { d[k] = code % 10; code /= 10; }
            return "(" + string.Join(", ", d.Select(S)) + ")";
        }

        /// <summary>C のテスト用の main と同じ形（" n count / q[0..5] / sol"）。</summary>
        public string Dump(ArrayState s, string variantId)
        {
            int cnt = P(s, "count");
            return " " + S(P(s, "n")) + " " + S(cnt) + " /" + Join(Arr(s, "q", MaxN)) + " /" + Join(Arr(s, "sol", cnt));
        }

        public string Show(ArrayState s, string variantId)
        {
            int n = P(s, "n"), cnt = P(s, "count");
            return n + " × " + n + " の盤。見つけた解 " + cnt + " 個" + (cnt > 0 ? "：" + string.Join("、", Arr(s, "sol", cnt).Select(c => Cols(c, n))) : "");
        }

        public string ProblemText(IReadOnlyList<int> ops, string variantId)
        {
            var n = StructureOps.Decode(ops.Last()).a;
            return n + " × " + n + " の盤に " + n + " 個のクイーン";
        }

        public GridView View(ArrayState s, AlgoEvent e, string variantId)
        {
            var n = P(s, "n");
            var g = GridView.Make(Math.Max(1, n), Math.Max(1, n));
            g.BigText = true;
            for (var k = 0; k < n; k++) { g.RowLabels[k] = k + " 行"; g.ColLabels[k] = S(k); }
            var q = Arr(s, "q", MaxN);
            // 置いてあるクイーン：今の place(row) より上の行（呼び出しの外では置いていない）
            var row = s.Frames.Count > 0 ? s.Frames.Last().Node : 0;
            var placed = s.Frames.Count > 0 ? row : 0;
            if (e != null && (e.LineId == "put" || e.LineId == "down")) placed = row + 1;
            for (var r = 0; r < n; r++)
            for (var c = 0; c < n; c++)
                g.Put(r, c, "", (r + c) % 2 == 0 ? GridRole.Normal : GridRole.Dim);
            for (var r = 0; r < Math.Min(placed, n); r++) g.Put(r, q[r], "Q", GridRole.Chosen);
            if (e != null && e.Vars.TryGetValue("col", out var col) && e.Vars.TryGetValue("row", out var er) && er < n && col < n && e.LineId != "down")
            {
                if (e.LineId == "put") g.Put(er, col, "Q", GridRole.Written);
                else g.Put(er, col, "?", GridRole.Compared);
                if (e.LineId == "hit") g.Put(e.A, q[e.A], "Q", e.Result == 1 ? GridRole.Written : GridRole.Pointed);
            }
            var cnt = P(s, "count");
            g.Lines.Add("見つけた解 " + cnt + " 個" + (cnt > 0 ? "：" + string.Join("、", Arr(s, "sol", cnt).Select(c => Cols(c, n))) : "") + "（行ごとのクイーンの列）");
            var frames = s.Frames.Select(f => f.Function + "(" + f.Node + ")").ToList();
            if (frames.Count > 0)
            {
                frames[frames.Count - 1] = "▶ " + frames[frames.Count - 1];
                g.Lines.Add("呼び出しの積み重ね（右が今）：" + string.Join(" → ", frames));
            }
            return g;
        }

        public IReadOnlyList<GridParam> Params(string variantId)
        {
            OpCodes(variantId);
            return new[] { new GridParam("盤の大きさ", "n", 1, MaxN) };
        }

        public int[] ParamsOf(IReadOnlyList<int> ops, string variantId) => new[] { ops.Count == 0 ? 4 : StructureOps.Decode(ops.Last()).a };

        public int[] OpsOf(IReadOnlyList<int> v, string variantId) => new[] { StructureOps.Encode(1, v[0]) };

        public int[] RandomOps(SplitMix64 rng, int count, string variantId)
        {
            OpCodes(variantId);
            return new[] { StructureOps.Encode(1, rng.NextInt(1, MaxN)) };
        }

        /// <summary>解の数（よく知られた値 1, 0, 0, 2, 10, 4）。</summary>
        public static readonly int[] KnownCounts = { 0, 1, 0, 0, 2, 10, 4 };
    }
}
