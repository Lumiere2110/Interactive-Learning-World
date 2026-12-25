using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using ILW.Models.Math.Information;
using ILW.Models.Math.Languages;
using ILW.Models.Math.Numbers;
using NUnit.Framework;

namespace ILW.Tests.Pure.Math
{
    /// <summary>情報量・符号・オートマトン・文法の計算。手計算の値、総当たり、.NET の正規表現と比べる。</summary>
    public class InformationAndLanguageTests
    {
        private static IEnumerable<string> Words(string alphabet, int max)
        {
            var row = new List<string> { "" };
            for (var n = 0; n <= max; n++)
            {
                foreach (var w in row) yield return w;
                row = row.SelectMany(w => alphabet.Select(c => w + c)).ToList();
            }
        }

        // ---- 情報量とハフマン符号 ----

        [Test]
        public void エントロピー_手計算の値()
        {
            Assert.AreEqual(3, Entropy.SelfInformation(new Ratio(1, 8)), 1e-12);
            Assert.AreEqual(0, Entropy.SelfInformation(Ratio.One));
            Assert.AreEqual(1.75, Entropy.Of(new[] { 4, 2, 1, 1 }), 1e-12);
            Assert.AreEqual(2, Entropy.Of(new[] { 5, 5, 5, 5 }), 1e-12);
            Assert.AreEqual(0, Entropy.Of(new[] { 7, 0, 0 }), 1e-12);
            Assert.AreEqual(0.8112781, Entropy.Of(new[] { 3, 1 }), 1e-7, "2 − (3/4) log2 3");
            Assert.Throws<ArgumentOutOfRangeException>(() => Entropy.SelfInformation(Ratio.Zero));
            Assert.Throws<ArgumentException>(() => Entropy.Of(new[] { 0, 0 }));
        }

        [Test]
        public void ハフマン符号_手計算の例()
        {
            var h = new HuffmanCode(new[] { 4, 2, 1, 1 });
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 3 }, h.Codes.Select(c => c.Length));
            Assert.AreEqual(new Ratio(7, 4), h.AverageLength);
            CollectionAssert.AreEqual(new[] { 2, 4, 8 }, h.Merges.Select(m => m.Weight));
            CollectionAssert.AreEqual(new[] { "0" }, new HuffmanCode(new[] { 9 }).Codes);
            Assert.IsNull(new HuffmanCode(new[] { 3, 0, 1 }).Codes[1]);
        }

        [Test]
        public void ハフマン符号は_作れる語頭符号のどれよりも短く_必ず元に戻せる()
        {
            var random = new Random(3);
            for (var i = 0; i < 60; i++)
            {
                var w = Enumerable.Range(0, 2 + i % 4).Select(_ => random.Next(1, 20)).ToArray();
                var h = new HuffmanCode(w);
                Assert.AreEqual(Shortest(w), h.AverageLength, string.Join(",", w));
                Assert.IsTrue(HuffmanCode.IsPrefixFree(h.Codes));
                Assert.AreEqual(Ratio.One, HuffmanCode.KraftSum(h.Codes.Select(c => c.Length)));
                var entropy = Entropy.Of(w);
                Assert.GreaterOrEqual(h.AverageLength.ToDouble(), entropy - 1e-12);
                Assert.Less(h.AverageLength.ToDouble(), entropy + 1);
                var message = Enumerable.Range(0, 30).Select(_ => random.Next(w.Length)).ToList();
                Assert.IsTrue(h.TryDecode(h.Encode(message), out var back));
                CollectionAssert.AreEqual(message, back);
            }
        }

        // 長さの組を全部試す（クラフトの不等式を満たす長さなら語頭符号が作れる）
        private static Ratio Shortest(int[] w)
        {
            Ratio? best = null;
            var n = w.Length;
            var all = (int)System.Math.Pow(n, n);
            for (var x = 0; x < all; x++)
            {
                var len = new int[n];
                for (int i = 0, y = x; i < n; i++, y /= n) len[i] = 1 + y % n;
                if (HuffmanCode.KraftSum(len) > Ratio.One) continue;
                var mean = new Ratio(w.Zip(len, (a, b) => a * b).Sum(), w.Sum());
                if (best == null || mean < best.Value) best = mean;
            }
            return best.Value;
        }

        [Test]
        public void 復号_途中で終わる列や0と1以外は受け付けない()
        {
            var h = new HuffmanCode(new[] { 4, 2, 1, 1 });
            Assert.IsFalse(h.TryDecode(h.Codes[2].Substring(0, 2), out _));
            Assert.IsFalse(h.TryDecode("0x", out _));
            Assert.IsTrue(h.TryDecode("", out var none));
            Assert.AreEqual(0, none.Count);
            var one = new HuffmanCode(new[] { 5 });
            Assert.IsTrue(one.TryDecode("000", out var three));
            Assert.AreEqual(3, three.Count);
            Assert.IsFalse(one.TryDecode("01", out _));
            Assert.IsFalse(HuffmanCode.IsPrefixFree(new[] { "0", "01" }));
        }

        // ---- 誤り訂正 ----

        [Test]
        public void ハミング符号_手計算の例と_16語の最小距離()
        {
            Assert.AreEqual("0110011", Hamming74.Encode("1011"));
            CollectionAssert.AreEqual(new[] { 1, 3, 5, 7 }, Hamming74.Covered(1));
            var words = Words("01", 4).Where(w => w.Length == 4).Select(Hamming74.Encode).ToList();
            Assert.AreEqual(3, ErrorCodes.MinimumDistance(words));
        }

        [Test]
        public void ハミング符号_1個の誤りは全部直り_2個の誤りは必ず間違って直る()
        {
            foreach (var data in Words("01", 4).Where(w => w.Length == 4))
            {
                var word = Hamming74.Encode(data);
                Assert.AreEqual(0, Hamming74.Syndrome(word));
                Assert.AreEqual(data, Hamming74.Data(word));
                for (var i = 1; i <= 7; i++)
                {
                    var one = ErrorCodes.Flip(word, i);
                    Assert.AreEqual(i, Hamming74.Syndrome(one));
                    Assert.AreEqual(word, Hamming74.Correct(one));
                    for (var j = 1; j < i; j++)
                    {
                        var two = Hamming74.Correct(ErrorCodes.Flip(one, j));
                        Assert.AreNotEqual(word, two);
                        Assert.AreEqual(0, Hamming74.Syndrome(two), "別の符号語になる");
                    }
                }
            }
        }

        [Test]
        public void 距離とパリティ()
        {
            Assert.AreEqual(2, ErrorCodes.Distance("10110", "11100"));
            Assert.AreEqual('1', ErrorCodes.EvenParity("1011"));
            Assert.IsTrue(ErrorCodes.ParityHolds("10111"));
            Assert.IsFalse(ErrorCodes.ParityHolds(ErrorCodes.Flip("10111", 2)));
            Assert.IsTrue(ErrorCodes.ParityHolds(ErrorCodes.Flip(ErrorCodes.Flip("10111", 2), 4)), "2 個の誤りは見つからない");
            Assert.Throws<ArgumentException>(() => ErrorCodes.Distance("10", "101"));
            Assert.Throws<ArgumentException>(() => ErrorCodes.EvenParity("12"));
            Assert.Throws<ArgumentException>(() => Hamming74.Encode("101"));
        }

        // ---- オートマトン ----

        // 後ろから n 文字目が 1 の列
        private static Nfa NthFromLast(int n) => new Nfa(n + 1, "01", 0, new[] { n },
            new[] { (0, '0', 0), (0, '1', 0), (0, '1', 1) }.Concat(Enumerable.Range(1, n - 1).SelectMany(q => new[] { (q, '0', q + 1), (q, '1', q + 1) })));

        [Test]
        public void NFAとDFAは_全部の短い文字列で同じ答え_状態の数は2のn乗()
        {
            for (var n = 1; n <= 4; n++)
            {
                var nfa = NthFromLast(n);
                Assert.IsFalse(nfa.IsDeterministic);
                var dfa = nfa.ToDfa();
                var small = dfa.Minimize();
                Assert.AreEqual(1 << n, small.StateCount);
                foreach (var w in Words("01", 7))
                {
                    var expected = w.Length >= n && w[w.Length - n] == '1';
                    Assert.AreEqual(expected, nfa.Accepts(w), w);
                    Assert.AreEqual(expected, dfa.Accepts(w), w);
                    Assert.AreEqual(expected, small.Accepts(w), w);
                }
            }
        }

        [Test]
        public void 一文字ずつの途中経過_NFAの集まりとDFAの状態が対応する()
        {
            var nfa = NthFromLast(2);
            var dfa = nfa.ToDfa();
            CollectionAssert.AreEqual(new[] { 0b001, 0b011, 0b101, 0b011 }, nfa.Trace("101"));
            CollectionAssert.AreEqual(nfa.Trace("0110100"), dfa.Trace("0110100").Select(q => dfa.Sources[q]));
            Assert.Throws<ArgumentException>(() => nfa.Trace("2"));
        }

        [Test]
        public void イプシロン遷移と_行き先の無い遷移()
        {
            // a* b*
            var nfa = new Nfa(2, "ab", 0, new[] { 1 }, new[] { (0, 'a', 0), (0, Nfa.Epsilon, 1), (1, 'b', 1) });
            CollectionAssert.AreEqual(new[] { 0b11, 0b11, 0b10, 0 }, nfa.Trace("aba"));
            var dfa = nfa.ToDfa();
            Assert.AreEqual(3, dfa.StateCount, "空の集まり（どこにも居ない）も状態になる");
            foreach (var w in Words("ab", 6)) Assert.AreEqual(!w.Contains("ba"), dfa.Accepts(w), w);
        }

        [Test]
        public void 正規表現は_NETの正規表現と同じ文字列を受理する()
        {
            foreach (var e in new[] { "a", "ab|b", "a*", "(a|b)*abb", "a+b?", "(ab)*|(ba)*", "((a|b)(a|b))*", "a**", "(a|ε)b", "(a*b*)*", "a(b|a)+b", "(a|b)?a*" })
            {
                var net = new Regex("^(?:" + e.Replace("ε", "").Replace("**", "*") + ")$");
                var nfa = RegularExpression.ToNfa(e, "ab");
                var small = nfa.ToDfa().Minimize();
                foreach (var w in Words("ab", 7))
                {
                    Assert.AreEqual(net.IsMatch(w), nfa.Accepts(w), e + " : " + w);
                    Assert.AreEqual(net.IsMatch(w), small.Accepts(w), e + " : " + w);
                }
            }
            foreach (var bad in new[] { "", "(", "a)", "*a", "a|", "c", "()" }) Assert.Throws<FormatException>(() => RegularExpression.ToNfa(bad, "ab"), bad);
        }

        [Test]
        public void 最小化は_文字列で区別できる状態の数と同じ()
        {
            var random = new Random(11);
            for (var i = 0; i < 200; i++)
            {
                var n = 2 + i % 5;
                var dfa = new Dfa("ab", 0, Enumerable.Range(0, n).Select(_ => random.Next(2) == 0).ToArray(), Enumerable.Range(0, n).Select(_ => new[] { random.Next(n), random.Next(n) }).ToList());
                var words = Words("ab", n).ToList();
                // 行ける状態ごとに、短い文字列を全部読ませた受理の並び。違う並びの数が、最小の状態の数
                var signs = words.Select(w => dfa.Trace(w).Last()).Distinct()
                    .Select(q => string.Concat(words.Select(w => dfa.IsAccepting(w.Aggregate(q, dfa.Next)) ? '1' : '0'))).Distinct().Count();
                var small = dfa.Minimize();
                Assert.AreEqual(signs, small.StateCount);
                Assert.IsTrue(dfa.SameLanguage(small, out var none));
                Assert.IsNull(none);
            }
        }

        [Test]
        public void 違う言語なら_いちばん短い違いを返す()
        {
            var a = RegularExpression.ToNfa("a*", "ab").ToDfa();
            var b = RegularExpression.ToNfa("a?", "ab").ToDfa();
            Assert.IsFalse(a.SameLanguage(b, out var witness));
            Assert.AreEqual("aa", witness);
        }

        // ---- 文脈自由文法 ----

        private static Grammar G(params string[] rules) => new Grammar(rules[0][0], rules.SelectMany(r => r.Substring(2).Split('|').Select(x => (r[0], x))));

        [Test]
        public void 文法_aのn乗bのn乗とかっこ()
        {
            var ab = G("S=aSb|");
            foreach (var w in Words("ab", 8)) Assert.AreEqual(w.Length % 2 == 0 && w == new string('a', w.Length / 2) + new string('b', w.Length / 2), ab.Generates(w), w);
            var paren = G("S=(S)S|");
            foreach (var w in Words("()", 8))
            {
                var depth = 0; var ok = true;
                foreach (var c in w) { depth += c == '(' ? 1 : -1; ok &= depth >= 0; }
                Assert.AreEqual(ok && depth == 0 ? 1 : 0, (int)paren.CountTrees(w), "かっこの列の導出木は 1 つだけ：" + w);
            }
        }

        [Test]
        public void あいまいな文法は導出木の数がカタラン数になり_直した文法は1つだけ()
        {
            var ambiguous = G("E=E+E|a");
            var fixedOne = G("E=E+T|T", "T=a");
            int[] catalan = { 1, 1, 2, 5, 14, 42 };
            for (var plus = 0; plus < 6; plus++)
            {
                var w = string.Join("+", Enumerable.Repeat("a", plus + 1));
                Assert.AreEqual(catalan[plus], (int)ambiguous.CountTrees(w));
                Assert.AreEqual(1, (int)fixedOne.CountTrees(w));
                var trees = ambiguous.Trees(w, 100);
                Assert.AreEqual(catalan[plus], trees.Count);
                Assert.IsTrue(trees.All(t => t.Yield == w));
                Assert.AreEqual(trees.Count, trees.Select(t => string.Join(">", Grammar.LeftmostDerivation(t))).Distinct().Count(), "最左導出は木ごとに違う");
            }
        }

        [Test]
        public void 文法が作る文字列は_規則を順に当てはめて出てくる文字列と同じ()
        {
            foreach (var g in new[] { G("S=aSb|"), G("S=AB", "A=aA|", "B=bB|b"), G("S=aSa|bSb|a|b|"), G("E=E+T|T", "T=(E)|a"), G("S=ABA", "A=a|", "B=b|BB") })
            {
                const int max = 5;
                // 終端記号が max 個を超えない列だけを、いちばん左から置きかえて広げる
                var seen = new HashSet<string> { g.Start.ToString() };
                var queue = new Queue<string>(seen);
                var made = new HashSet<string>();
                while (queue.Count > 0)
                {
                    var s = queue.Dequeue();
                    var i = s.ToList().FindIndex(Grammar.IsNonterminal);
                    if (i < 0) { made.Add(s); continue; }
                    foreach (var r in g.Rules.Where(r => r.left == s[i]))
                    {
                        var t = s.Substring(0, i) + r.right + s.Substring(i + 1);
                        if (t.Count(c => !Grammar.IsNonterminal(c)) <= max && t.Length <= 2 * max + 3 && seen.Add(t)) queue.Enqueue(t);
                    }
                }
                var alphabet = string.Concat(g.Rules.SelectMany(r => r.right).Where(c => !Grammar.IsNonterminal(c)).Distinct());
                CollectionAssert.AreEquivalent(made, Words(alphabet, max).Where(g.Generates), string.Join(" ", g.Rules));
            }
        }

        [Test]
        public void 最左導出の途中の列()
        {
            var tree = G("S=aSb|").Trees("aabb", 2).Single();
            CollectionAssert.AreEqual(new[] { "S", "aSb", "aaSbb", "aabb" }, Grammar.LeftmostDerivation(tree));
            Assert.AreEqual(0, G("S=aSb|").Trees("aab", 5).Count);
        }

        [Test]
        public void 導出木が無限になる文法や_規則の無い記号は受け付けない()
        {
            foreach (var bad in new Func<Grammar>[] { () => G("S=S|a"), () => G("S=SS|a|"), () => G("S=A|a", "A=S"), () => G("S=AS|a", "A=|b"), () => G("S=aX"), () => G("S=a|a") })
                Assert.Throws<ArgumentException>(() => bad());
            Assert.DoesNotThrow(() => G("S=SS|a"));
            Assert.AreEqual(5, (int)G("S=SS|a").CountTrees("aaaa"));
        }

        [Test]
        public void 長い文字列でも_すぐ終わる()
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            Assert.Greater(G("E=E+E|a").CountTrees(string.Join("+", Enumerable.Repeat("a", 30))), new System.Numerics.BigInteger(1000000));
            Assert.AreEqual(10, G("E=E+E|a").Trees(string.Join("+", Enumerable.Repeat("a", 20)), 10).Count);
            Assert.Less(clock.Elapsed.TotalSeconds, 5.0);
        }
    }
}
