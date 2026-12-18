using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Algo.Applied;
using ILW.Algo.Core;
using NUnit.Framework;

namespace ILW.Tests.Pure.Algo
{
    /// <summary>第 6 段階の教材を確かめるための、エンジンとは別に書いた計算（定義どおり・.NET の文字列の比較）。</summary>
    public static class AppliedModels
    {
        public static long Factorial(int n)
        {
            long f = 1;
            for (var i = 2; i <= n; i++) f *= i;
            return f;
        }

        public static int Fib(int n)
        {
            var f = new int[System.Math.Max(2, n + 1)];
            f[1] = 1;
            for (var i = 2; i <= n; i++) f[i] = f[i - 1] + f[i - 2];
            return f[n];
        }

        /// <summary>再帰の fib を呼ぶ回数を、呼び出しをそのまま数えて求める（式は使わない）。</summary>
        public static int FibCallsByCounting(int n)
        {
            var calls = 0;
            int F(int k) { calls++; return k <= 1 ? k : F(k - 1) + F(k - 2); }
            F(n);
            return calls;
        }

        public static List<int> Occurrences(string t, string p)
        {
            var list = new List<int>();
            for (var i = 0; i + p.Length <= t.Length; i++)
                if (t.Substring(i, p.Length) == p) list.Add(i);
            return list;
        }

        public static List<int> NonOverlapping(string t, string p)
        {
            var list = new List<int>();
            var from = 0;
            while (true)
            {
                var at = t.IndexOf(p, from, StringComparison.Ordinal);
                if (at < 0) return list;
                list.Add(at);
                from = at + p.Length;
            }
        }

        /// <summary>失敗関数を、接頭辞と接尾辞を全部比べて求める。</summary>
        public static int[] Fail(string p) =>
            Enumerable.Range(0, p.Length).Select(j => Enumerable.Range(0, j + 1).Where(len => len <= j && p.Substring(0, len) == p.Substring(j + 1 - len, len)).Max()).ToArray();
    }

    public class StageSixTests
    {
        private static readonly Recursion R = Recursion.Instance;
        private static readonly StringSearch K = StringSearch.Instance;

        private static Trace RunRec(string variant, int n) => R.Run(new[] { StructureOps.Encode(R.RunCode(variant), n) }, variant);

        [Test]
        public void 階乗とフィボナッチ数の返す値と呼ぶ回数は_定義どおり()
        {
            for (var n = 0; n <= Recursion.MaxFact; n++)
            {
                var t = RunRec("fact", n);
                Assert.AreEqual(AppliedModels.Factorial(n), t.Events.Last(e => e.Kind == EventKind.Return).Result, "fact " + n);
                Assert.AreEqual(n + 1, t.Final.Pointers["calls"], "fact " + n);
                Assert.AreEqual(n + 1, t.Totals.Comparisons, "条件 n == 0 は呼び出しごとに 1 回");
            }
            for (var n = 0; n <= Recursion.MaxFib; n++)
            {
                var t = RunRec("fib", n);
                Assert.AreEqual(AppliedModels.Fib(n), t.Events.Last(e => e.Kind == EventKind.Return).Result, "fib " + n);
                Assert.AreEqual(AppliedModels.FibCallsByCounting(n), t.Final.Pointers["calls"], "fib " + n);
                Assert.AreEqual(AppliedModels.FibCallsByCounting(n), Recursion.FibCalls(n), "式 2 × fib(n+1) − 1");
            }
        }

        [Test]
        public void 呼び出しの木は_どの時点でも記録どおりで_終わると全部の呼び出しが正しい値を返している()
        {
            foreach (var v in R.VariantIds)
                for (var n = 0; n <= R.MaxArg(v); n++)
                {
                    var t = RunRec(v, n);
                    for (var k = 0; k <= t.Length; k++)
                    {
                        var nodes = CallTree.Build(t, k);
                        var open = nodes.Count(x => x.Result == null);
                        Assert.AreEqual(t.StateAt(k).Frames.Count, open, v + " " + n + " 処理 " + k + "：戻っていない呼び出し＝呼び出しの積み重ね");
                        var active = CallTree.Active(nodes);
                        if (open > 0) Assert.AreEqual(t.StateAt(k).Frames.Last().Node, nodes[active].Arg, "今の呼び出しは積み重ねの一番上");
                    }
                    var all = CallTree.Build(t, t.Length);
                    Assert.AreEqual(t.Final.Pointers["calls"], all.Count);
                    foreach (var node in all)
                    {
                        Assert.AreEqual(v == "fact" ? AppliedModels.Factorial(node.Arg) : AppliedModels.Fib(node.Arg), node.Result, v + "(" + node.Arg + ")");
                        var kids = node.Children.Select(c => all[c].Arg).ToList();
                        if (v == "fact") CollectionAssert.AreEqual(node.Arg == 0 ? new int[0] : new[] { node.Arg - 1 }, kids);
                        else CollectionAssert.AreEqual(node.Arg <= 1 ? new int[0] : new[] { node.Arg - 1, node.Arg - 2 }, kids, "左が n-1、右が n-2");
                        if (node.Parent >= 0) Assert.AreEqual(all[node.Parent].Depth + 1, node.Depth);
                    }
                    Assert.AreEqual(v == "fact" ? n + 1 : System.Math.Max(1, n), all.Max(x => x.Depth) + 1, "呼び出しの深さ");
                }
        }

        [Test]
        public void 再帰の範囲外と書き方の違う操作は例外()
        {
            Assert.Throws<InvalidOperationException>(() => RunRec("fact", Recursion.MaxFact + 1));
            Assert.Throws<InvalidOperationException>(() => RunRec("fib", Recursion.MaxFib + 1));
            Assert.Throws<ArgumentException>(() => R.Run(new[] { StructureOps.Encode(1, 3) }, "fib"));
            Assert.Throws<ArgumentException>(() => R.Run(new[] { StructureOps.Encode(1, 3) }, "loop"));
        }

        private static IEnumerable<StringSpec> Specs(int count, ulong seed)
        {
            yield return new StringSpec { Text = "abababa", Pattern = "aba" };
            yield return new StringSpec { Text = "aaaaaaaaaaaaaaaa", Pattern = "aaaaaa" };
            yield return new StringSpec { Text = "aabaabaaabaabaaa", Pattern = "aabaaa" };
            yield return new StringSpec { Text = "", Pattern = "abc" };
            var rng = new SplitMix64(seed);
            for (var c = 0; c < count; c++) yield return StringSpec.FromOps(K, K.RandomOps(rng, 0, "kmp"));
            for (var c = 0; c < count; c++)
            {
                var s = new StringSpec();
                var tn = rng.NextInt(0, StringSpec.MaxText);
                for (var i = 0; i < tn; i++) s.Text += "ab"[rng.NextInt(0, 1)];
                var pn = rng.NextInt(1, StringSpec.MaxPattern);
                for (var i = 0; i < pn; i++) s.Pattern += "ab"[rng.NextInt(0, 1)];
                yield return s;
            }
        }

        [Test]
        public void 見つかる位置は_素朴な方法もKMP法も_文字列の比較で数えた位置と同じ()
        {
            foreach (var spec in Specs(400, 11))
                foreach (var v in K.VariantIds)
                {
                    var t = K.Run(spec.ToOps(K, v), v);
                    var expected = AppliedModels.Occurrences(spec.Text, spec.Pattern);
                    CollectionAssert.AreEqual(expected, StringSearch.FoundPositions(t.Final), v + " T=" + spec.Text + " P=" + spec.Pattern);
                    Assert.AreEqual(expected.Count, t.Events.Last(e => e.Kind == EventKind.Return).Result);
                    Assert.AreEqual(spec.Text, StringSearch.Text(t.Final));
                    Assert.AreEqual(spec.Pattern, StringSearch.Pattern(t.Final));
                }
        }

        [Test]
        public void KMP法の失敗関数は定義どおりで_比べる回数は2n_2mまでで_Tの位置は戻らない()
        {
            foreach (var spec in Specs(400, 12))
            {
                var t = K.Run(spec.ToOps(K, "kmp"), "kmp");
                CollectionAssert.AreEqual(AppliedModels.Fail(spec.Pattern), t.Final.List("fail").Take(spec.Pattern.Length), "P=" + spec.Pattern);
                CollectionAssert.AreEqual(AppliedModels.Fail(spec.Pattern), StringSearch.FailByDefinition(spec.Pattern));
                Assert.LessOrEqual(t.Totals.Comparisons, 2 * spec.Text.Length + 2 * spec.Pattern.Length, "T=" + spec.Text + " P=" + spec.Pattern);
                var iSeq = t.Events.Where(e => e.Kind == EventKind.Point && e.Name == "i").Select(e => e.A).Skip(1).ToList();
                CollectionAssert.AreEqual(Enumerable.Range(0, spec.Text.Length + 1), iSeq, "i は 0, 1, 2, … と 1 つずつ進むだけ");
                // 素朴な方法の比べる回数は、位置ごとに「そろった数 + 1（違った 1 回。全部そろえば 0）」
                var naive = K.Run(spec.ToOps(K, "naive"), "naive");
                var expect = 0;
                for (var s = 0; s + spec.Pattern.Length <= spec.Text.Length; s++)
                {
                    var j = 0;
                    while (j < spec.Pattern.Length && spec.Text[s + j] == spec.Pattern[j]) j++;
                    expect += j + (j < spec.Pattern.Length ? 1 : 0);
                }
                Assert.AreEqual(expect, naive.Totals.Comparisons, "T=" + spec.Text + " P=" + spec.Pattern);
            }
        }

        [Test]
        public void 装置に出す位置は_どの時点でもTとPの中にある()
        {
            foreach (var spec in Specs(60, 13))
                foreach (var v in K.VariantIds)
                {
                    var t = K.Run(spec.ToOps(K, v), v);
                    for (var k = 0; k <= t.Length; k++)
                    {
                        var view = K.View(t.StateAt(k), v);
                        var where = v + " T=" + spec.Text + " P=" + spec.Pattern + " 処理 " + k;
                        if (view.Shift >= 0)
                        {
                            // P を当てている位置：今の j の文字は T の中（KMP 法は P の後ろが T からはみ出して見えることがある）
                            Assert.IsTrue(view.J >= 0 && view.J <= view.Pattern.Length, where);
                            Assert.LessOrEqual(view.Shift + view.J, view.Text.Length, where);
                            if (v == "naive") Assert.LessOrEqual(view.Shift + view.Pattern.Length, view.Text.Length, where);
                        }
                        if (view.Fail != null) Assert.LessOrEqual(view.Fail.Count, view.Pattern.Length, where);
                        if (view.FailJ >= 0) Assert.IsTrue(view.FailK >= 0 && view.FailK <= view.FailJ, where); // k++ の直後は k = j のこともある
                        Assert.IsTrue(view.Found.All(p => p >= 0 && p + view.Pattern.Length <= view.Text.Length), where);
                    }
                    // 比べている文字は、その時点のずれの位置の文字
                    for (var k = 0; k < t.Length; k++)
                    {
                        var e = t.Events[k];
                        if (e.Kind != EventKind.Compare || (e.LineId != "cmp" && e.LineId != "back")) continue;
                        var view = K.View(t.StateAt(k), v);
                        Assert.AreEqual(e.A, view.Shift + view.J, v + " 処理 " + k + "：T の位置 = ずれ + j");
                        Assert.AreEqual(e.B, view.J, v + " 処理 " + k);
                    }
                }
        }

        [Test]
        public void 文字列の約束を守らない操作は例外()
        {
            Assert.Throws<InvalidOperationException>(() => K.Run(new[] { StructureOps.Encode(1, 96) }, "naive"), "文字は a〜c");
            Assert.Throws<InvalidOperationException>(() => K.Run(new[] { StructureOps.Encode(1, 97), StructureOps.Encode(3) }, "kmp"), "空の P では探さない");
            var tooLong = Enumerable.Repeat(StructureOps.Encode(2, 97), StringSpec.MaxPattern + 1).ToArray();
            Assert.Throws<InvalidOperationException>(() => K.Run(tooLong, "kmp"));
            var spec = new StringSpec { Text = "abcab", Pattern = "ab" };
            Assert.AreEqual("abcab", StringSpec.FromOps(K, spec.ToOps(K, "naive")).Text);
        }
    }
}
