using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ILW.Algo.Core;
using static ILW.Algo.Core.AlgoArgs;

namespace ILW.Algo.Basics
{
    /// <summary>基礎アルゴリズム研究室の小さなプログラムの共通部分（探す値・範囲は使わない）。</summary>
    public abstract class BasicsProgram
    {
        public bool UsesTarget => false;
        public bool NeedsSortedInput => false;
        public bool UsesRange => false;
        public IReadOnlyList<string> VariantIds { get; } = new[] { "basic" };

        protected static string S(int v) => v.ToString(CultureInfo.InvariantCulture);

        protected static int[] Copy(IReadOnlyList<int> input, string variantId)
        {
            if (variantId != "basic") throw new ArgumentException("変種 " + variantId + " は無い（basic）。");
            if (input == null) throw new ArgumentNullException(nameof(input));
            return input.ToArray();
        }
    }

    /// <summary>
    /// 条件分岐：点数 a[i] を、80 点以上は 3、60 点以上は 2、それ以外は 1 の評価に書き換える（if・else if・else）。
    /// 2 つ目の条件（60 点以上）は、1 つ目が成り立たなかったときだけ調べる。
    /// 処理と行の印は表示する C のコードと一対一で、gcc で一致をテストしている。
    /// </summary>
    public sealed class BranchProgram : BasicsProgram, IArrayAlgorithm
    {
        public const string Id = "info.basics.branch";
        // 静的な初期化は書いた順に行われるので、Instance より前に置く
        private static readonly string[] CondArgs = { "i", "v", "c", "op" };
        public static readonly BranchProgram Instance = new BranchProgram();
        public const int High = 80, Middle = 60;

        string IArrayAlgorithm.Id => Id;
        public IReadOnlyList<string> PointerNames { get; } = new string[0];
        public IReadOnlyList<(string yes, string no)> Outcomes { get; } = new[] { ("cond_a_yes", "cond_a_no"), ("cond_b_yes", "cond_b_no") };
        public bool ReturnsValue => false;


        public IReadOnlyDictionary<string, IReadOnlyCollection<string>> TextKeys { get; } =
            new Dictionary<string, IReadOnlyCollection<string>>
            {
                ["start"] = new string[0],
                ["pass"] = new[] { "k", "i" },
                ["cond_a_yes"] = CondArgs, ["cond_a_no"] = CondArgs,
                ["cond_b_yes"] = CondArgs, ["cond_b_no"] = CondArgs,
                ["set"] = new[] { "i", "v", "g" },
                ["done"] = new string[0],
            };

        public Trace Run(IReadOnlyList<int> input, string variantId, int target = 0)
        {
            var a = Copy(input, variantId);
            var events = new List<AlgoEvent>();
            for (var i = 0; i < a.Length; i++)
            {
                events.Add(new AlgoEvent(EventKind.Pass, i, lineId: "pass", vars: V("i", i), textKey: "pass", textArgs: T("k", S(i + 1), "i", S(i))));
                int grade;
                var high = a[i] >= High;
                events.Add(new AlgoEvent(EventKind.Compare, i, -1, Math.Sign(a[i].CompareTo(High)), "cmpa", V("i", i),
                    high ? "cond_a_yes" : "cond_a_no", T("i", S(i), "v", S(a[i]), "c", S(High), "op", ">=")));
                if (high) grade = 3;
                else
                {
                    var middle = a[i] >= Middle;
                    events.Add(new AlgoEvent(EventKind.Compare, i, -1, Math.Sign(a[i].CompareTo(Middle)), "cmpb", V("i", i),
                        middle ? "cond_b_yes" : "cond_b_no", T("i", S(i), "v", S(a[i]), "c", S(Middle), "op", ">=")));
                    grade = middle ? 2 : 1;
                }
                var line = grade == 3 ? "seta" : grade == 2 ? "setb" : "setc";
                events.Add(new AlgoEvent(EventKind.Write, i, -1, grade, line, V("i", i), "set", T("i", S(i), "v", S(a[i]), "g", S(grade))));
                a[i] = grade;
            }
            events.Add(new AlgoEvent(EventKind.Done, textKey: "done"));
            return new Trace(new ArrayState(input), events);
        }

        public (int comparisons, int swaps, int[] sorted) Count(IReadOnlyList<int> input, string variantId, int target = 0)
        {
            var a = Copy(input, variantId);
            var comparisons = 0;
            for (var i = 0; i < a.Length; i++)
            {
                comparisons++;
                if (a[i] >= High) { a[i] = 3; continue; }
                comparisons++;
                a[i] = a[i] >= Middle ? 2 : 1;
            }
            return (comparisons, 0, a);
        }

        public IReadOnlyList<(int value, string textKey, IReadOnlyDictionary<string, string> args)> WrongReturns(Trace trace, int target) =>
            new (int, string, IReadOnlyDictionary<string, string>)[0];
    }

    /// <summary>
    /// 繰り返し：a[0]〜a[n−1] の合計を求めて返す（for 文）。条件 i &lt; n は、成り立たなくなった最後の 1 回も調べる。
    /// 条件は添字どうしの比較なので、データの比較の回数には数えない（設計書 §4.3）。
    /// 処理と行の印は表示する C のコードと一対一で、gcc で一致をテストしている。
    /// </summary>
    public sealed class LoopProgram : BasicsProgram, IArrayAlgorithm
    {
        public const string Id = "info.basics.loop";
        public static readonly LoopProgram Instance = new LoopProgram();

        string IArrayAlgorithm.Id => Id;
        public IReadOnlyList<string> PointerNames { get; } = new[] { "i" };
        public IReadOnlyList<(string yes, string no)> Outcomes { get; } = new[] { ("loop_yes", "loop_no") };
        public bool ReturnsValue => true;

        public IReadOnlyDictionary<string, IReadOnlyCollection<string>> TextKeys { get; } =
            new Dictionary<string, IReadOnlyCollection<string>>
            {
                ["start"] = new string[0],
                ["init"] = new string[0],
                ["loop_yes"] = new[] { "i", "n", "s" },
                ["loop_no"] = new[] { "i", "n", "s" },
                ["add"] = new[] { "i", "v", "old", "s" },
                ["ret"] = new[] { "s" },
                ["q_wrong_skiplast"] = new[] { "v", "k", "k1" },
                ["q_wrong_lastonly"] = new[] { "v", "k" },
                ["q_wrong_count"] = new[] { "v" },
            };

        public Trace Run(IReadOnlyList<int> input, string variantId, int target = 0)
        {
            var a = Copy(input, variantId);
            var n = a.Length;
            var events = new List<AlgoEvent> { new AlgoEvent(EventKind.Step, lineId: "init", textKey: "init") };
            var sum = 0;
            for (var i = 0; ; i++)
            {
                var go = i < n;
                events.Add(new AlgoEvent(EventKind.Point, i, lineId: "loop", vars: V("i", i, "sum", sum), name: "i",
                    textKey: go ? "loop_yes" : "loop_no", textArgs: T("i", S(i), "n", S(n), "s", S(sum))));
                if (!go) break;
                events.Add(new AlgoEvent(EventKind.Step, i, lineId: "add", vars: V("i", i, "sum", sum),
                    textKey: "add", textArgs: T("i", S(i), "v", S(a[i]), "old", S(sum), "s", S(sum + a[i]))));
                sum += a[i];
            }
            events.Add(new AlgoEvent(EventKind.End, result: sum, textKey: "ret", textArgs: T("s", S(sum))));
            return new Trace(new ArrayState(input), events);
        }

        public (int comparisons, int swaps, int[] sorted) Count(IReadOnlyList<int> input, string variantId, int target = 0) =>
            (0, 0, Copy(input, variantId));

        public IReadOnlyList<(int value, string textKey, IReadOnlyDictionary<string, string> args)> WrongReturns(Trace trace, int target)
        {
            var a = trace.Initial.Values;
            var n = a.Count;
            var list = new List<(int, string, IReadOnlyDictionary<string, string>)>();
            if (n >= 2)
                list.Add((a.Take(n - 1).Sum(), "q_wrong_skiplast", T("v", S(a.Take(n - 1).Sum()), "k", S(n - 1), "k1", S(n - 2))));
            if (n >= 1) list.Add((a[n - 1], "q_wrong_lastonly", T("v", S(a[n - 1]), "k", S(n - 1))));
            list.Add((n, "q_wrong_count", T("v", S(n))));
            return list;
        }
    }
}
