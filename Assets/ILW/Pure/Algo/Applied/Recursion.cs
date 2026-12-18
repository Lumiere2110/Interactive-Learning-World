using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Algo.Core;
using static ILW.Algo.Core.AlgoArgs;

namespace ILW.Algo.Applied
{
    /// <summary>
    /// 再帰（基礎アルゴリズム研究室、第 6 段階）：階乗 fact(n) と フィボナッチ数 fib(n) を、自分自身を呼ぶ関数で求める。
    /// 書き方 fact は操作 1「fact n」（n = 0〜10）、書き方 fib は操作 2「fib n」（n = 0〜7）。どちらも呼んだ回数を大域変数 calls に数える。
    /// 階乗は呼び出しが 1 列（n + 1 回）、フィボナッチ数は 1 回の呼び出しから 2 回呼ぶので木の形に枝分かれし、同じ fib(k) を何度も求める。
    /// 処理と行の印は表示する C のコードと一対一で、gcc で一致をテストしている。
    /// </summary>
    public sealed class Recursion : StructureBase, IRecursionAlgorithm
    {
        public const string Id = "info.basics.recursion";
        public const int MaxFact = 10, MaxFib = 7;
        private static readonly string[] N = { "n" };
        public static readonly Recursion Instance = new Recursion();

        string IArrayAlgorithm.Id => Id;
        public IReadOnlyList<string> VariantIds { get; } = new[] { "fact", "fib" };
        public IReadOnlyList<string> PointerNames { get; } = new string[0];
        public IReadOnlyList<(string yes, string no)> Outcomes { get; } = new[] { ("fact_base_yes", "fact_base_no"), ("fib_base_yes", "fib_base_no") };
        public int Capacity => MaxFact;

        public IReadOnlyList<StructureOp> Operations { get; } = new[]
        {
            new StructureOp(1, "fact", "階乗を求める", "n"),
            new StructureOp(2, "fib", "フィボナッチ数を求める", "n"),
        };

        public IReadOnlyDictionary<string, IReadOnlyCollection<string>> TextKeys { get; } =
            new Dictionary<string, IReadOnlyCollection<string>>
            {
                ["start"] = new string[0], ["op"] = new[] { "k", "op" }, ["ret"] = new[] { "op", "r" },
                ["enter"] = new[] { "f", "n", "d" }, ["count"] = new[] { "c" }, ["leave"] = new[] { "f", "n", "r" },
                ["fact_base_yes"] = N, ["fact_base_no"] = N, ["one"] = N, ["call"] = new[] { "n", "m" }, ["mul"] = new[] { "n", "r", "v" },
                ["fib_base_yes"] = N, ["fib_base_no"] = N, ["small"] = N, ["left"] = new[] { "n", "m" }, ["right"] = new[] { "n", "a", "m" },
                ["add"] = new[] { "n", "a", "b", "v" },
            };

        public int RunCode(string variantId) => variantId == "fact" ? 1 : variantId == "fib" ? 2 : throw new ArgumentException("書き方 " + variantId + " は無い（fact・fib）。");
        public int MaxArg(string variantId) => RunCode(variantId) == 1 ? MaxFact : MaxFib;
        public string Function(string variantId) => RunCode(variantId) == 1 ? "fact" : "fib";

        public bool UsesLinks(string variantId) => false;
        public string ArrayName(string variantId) => null;
        public IReadOnlyList<(string label, string pointer)> Chains(string variantId) => new (string, string)[0];

        public Trace Run(IReadOnlyList<int> input, string variantId, int target = 0)
        {
            var code = RunCode(variantId);
            var r = new OpRecorder();
            r.Ptr["calls"] = 0;
            for (var k = 0; k < input.Count; k++)
            {
                var (c, n, _) = StructureOps.Decode(input[k]);
                if (c != code) throw new ArgumentException("操作の種類 " + c + " は、書き方 " + variantId + " では使えない。");
                if (n > MaxArg(variantId)) throw new InvalidOperationException(Function(variantId) + " の n は 0〜" + MaxArg(variantId) + "（" + n + " は大きすぎる）。");
                var opText = StructureOps.Format(this, input[k]);
                r.Op(k, opText);
                r.Return(code == 1 ? Fact(r, n) : Fib(r, n), opText);
            }
            return r.Build(new ArrayState(new int[0], pointers: new Dictionary<string, int> { ["calls"] = 0 }));
        }

        private static void Enter(OpRecorder r, string f, int n)
        {
            r.Call(f, n, null, null, "enter", T("f", f, "n", S(n), "d", S(r.Depth + 1)));
            var calls = r.Ptr["calls"] + 1;
            r.Point("calls", calls, "enter", V("n", n), "count", T("c", S(calls)));
        }

        private static int Fact(OpRecorder r, int n)
        {
            Enter(r, "fact", n);
            var args = T("n", S(n));
            var baseCase = n == 0;
            r.Compare(n, 0, baseCase, "base", V("n", n), baseCase ? "fact_base_yes" : "fact_base_no", args);
            int value;
            if (baseCase)
            {
                r.Step("one", null, "one", args);
                value = 1;
            }
            else
            {
                r.Step("call", V("n", n), "call", T("n", S(n), "m", S(n - 1)));
                var sub = Fact(r, n - 1);
                value = n * sub;
                r.Step("mul", V("n", n, "r", sub), "mul", T("n", S(n), "r", S(sub), "v", S(value)));
            }
            r.Leave(value, null, null, "leave", T("f", "fact", "n", S(n), "r", S(value)));
            return value;
        }

        private static int Fib(OpRecorder r, int n)
        {
            Enter(r, "fib", n);
            var args = T("n", S(n));
            var baseCase = n <= 1;
            r.Compare(n, 1, baseCase, "base", V("n", n), baseCase ? "fib_base_yes" : "fib_base_no", args);
            int value;
            if (baseCase)
            {
                r.Step("small", V("n", n), "small", args);
                value = n;
            }
            else
            {
                r.Step("left", V("n", n), "left", T("n", S(n), "m", S(n - 1)));
                var a = Fib(r, n - 1);
                r.Step("right", V("n", n, "a", a), "right", T("n", S(n), "a", S(a), "m", S(n - 2)));
                var b = Fib(r, n - 2);
                value = a + b;
                r.Step("add", V("n", n, "a", a, "b", b), "add", T("n", S(n), "a", S(a), "b", S(b), "v", S(value)));
            }
            r.Leave(value, null, null, "leave", T("f", "fib", "n", S(n), "r", S(value)));
            return value;
        }

        /// <summary>C のテスト用の main と同じ形（" calls"）。</summary>
        public string Dump(ArrayState state, string variantId) => " " + S(state.Pointers["calls"]);

        public string Show(ArrayState state, string variantId) => "calls = " + S(state.Pointers["calls"]);

        /// <summary>1〜3 個の操作（n はその書き方の範囲で乱数）。count は使わない。</summary>
        public int[] RandomOps(SplitMix64 rng, int count, string variantId)
        {
            var m = rng.NextInt(1, 3);
            return Enumerable.Range(0, m).Select(_ => StructureOps.Encode(RunCode(variantId), rng.NextInt(0, MaxArg(variantId)))).ToArray();
        }

        public (int comparisons, int swaps, int[] sorted) Count(IReadOnlyList<int> input, string variantId, int target = 0)
        {
            var t = Run(input, variantId);
            return (t.Totals.Comparisons, t.Totals.Swaps, new int[0]);
        }

        /// <summary>階乗（数学の定義どおり。テスト・問題の確かめ用）。</summary>
        public static int Factorial(int n) => n == 0 ? 1 : n * Factorial(n - 1);

        /// <summary>フィボナッチ数（繰り返しで求める。テスト・問題の確かめ用）。</summary>
        public static int Fibonacci(int n)
        {
            int a = 0, b = 1;
            for (var i = 0; i < n; i++) { var c = a + b; a = b; b = c; }
            return a;
        }

        /// <summary>fib(n) を再帰で求めるときに呼ぶ回数（式 2 × fib(n + 1) − 1）。</summary>
        public static int FibCalls(int n) => 2 * Fibonacci(n + 1) - 1;
    }
}
