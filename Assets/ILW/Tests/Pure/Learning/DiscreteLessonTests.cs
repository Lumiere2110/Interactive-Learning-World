using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using ILW.Assessment;
using ILW.Experiments;
using ILW.Lessons.Math.Discrete;
using NUnit.Framework;

namespace ILW.Tests.Pure.Learning
{
    /// <summary>
    /// 情報数学の 4 教材の確認問題を、画面に出る文だけを読んで、教材とは別の方法（総当たり）で解き直す。
    /// 正解が合っていることと、ほかの選択肢が正解にならないことを確かめる。
    /// </summary>
    public class DiscreteLessonTests
    {
        private const int Seeds = 200;

        private static IEnumerable<SingleChoice> Questions<T>(string kind, int seeds = Seeds) where T : LabLesson, new()
        {
            var l = LabLessonTests.Load<T>();
            for (var s = 0; s < seeds; s++) yield return (SingleChoice)l.CreateExercise(kind, s);
        }

        private static string Correct(SingleChoice e) => e.Choices.Single(c => c.Id == e.Correct).Label;
        private static IEnumerable<string> Wrong(SingleChoice e) => e.Choices.Where(c => c.Id != e.Correct).Select(c => c.Label);
        private static int[] Numbers(string s) => Regex.Matches(s.Replace("−", "-"), @"-?\d+").Cast<Match>().Select(m => int.Parse(m.Value)).ToArray();
        private static int Number(string s) => Numbers(s).DefaultIfEmpty(0).First();
        private static string Line(SingleChoice e, string start) => e.Prompt.Split('\n').First(x => x.StartsWith(start, StringComparison.Ordinal)).Substring(start.Length);

        /// <summary>論理式の文を読む（¬ → ∧ → ∨ の順に強い。⇒・⇔・⊕ はいちばん弱い）。</summary>
        private sealed class Reader
        {
            private readonly string s;
            private readonly Func<char, bool> value;
            private int i;
            private Reader(string s, Func<char, bool> value) { this.s = s.Replace(" ", ""); this.value = value; }
            public static bool Eval(string s, int bits)
            {
                var r = new Reader(s, c => (bits >> "PQRS".IndexOf(c) & 1) == 1);
                var x = r.Weak();
                Assert.AreEqual(r.s.Length, r.i, "最後まで読めない：" + s);
                return x;
            }
            private bool Eat(char c) { if (i >= s.Length || s[i] != c) return false; i++; return true; }
            private bool Weak()
            {
                var x = Or();
                while (i < s.Length && s[i] != ')')
                {
                    if (Eat('⇒')) { var y = Or(); x = !x || y; }
                    else if (Eat('⇔')) x = x == Or();
                    else if (Eat('⊕')) x = x != Or();
                    else Assert.Fail("読めない記号：" + s + " の " + i);
                }
                return x;
            }
            private bool Or() { var x = And(); while (Eat('∨')) x |= And(); return x; }
            private bool And() { var x = Unary(); while (Eat('∧')) x &= Unary(); return x; }
            private bool Unary()
            {
                if (Eat('¬')) return !Unary();
                if (!Eat('(')) return value(s[i++]);
                var x = Weak();
                Assert.IsTrue(Eat(')'), "かっこが閉じない：" + s);
                return x;
            }
        }

        private static bool Same(string f, string g) => Enumerable.Range(0, 16).All(b => Reader.Eval(f, b) == Reader.Eval(g, b));

        [Test]
        public void 命題論理_真になる行の数と式の種類は_式を読み直した答えと同じ()
        {
            foreach (var e in Questions<PropositionLesson>("count"))
            {
                var f = e.Prompt.Split('\n').Last();
                var vars = "PQRS".Where(c => f.Contains(c)).ToList();
                var n = Enumerable.Range(0, 1 << vars.Count).Count(b => Reader.Eval(f, vars.Select((c, i) => (b >> i & 1) << "PQRS".IndexOf(c)).Sum()));
                Assert.AreEqual(n, Number(Correct(e)), e.Prompt);
                Assert.IsFalse(Wrong(e).Any(w => Number(w) == n));
            }
            foreach (var e in Questions<PropositionLesson>("class"))
            {
                var f = e.Prompt.Split('\n').Last();
                var n = Enumerable.Range(0, 16).Count(b => Reader.Eval(f, b));
                StringAssert.StartsWith(n == 16 ? "恒真式" : n == 0 ? "矛盾式" : "真にも偽にも", Correct(e), f);
            }
        }

        [Test]
        public void 命題論理_同値な式は1つだけ_反例も1つだけ_標準形も1つだけ正しい()
        {
            foreach (var e in Questions<PropositionLesson>("equiv"))
            {
                var f = e.Prompt.Split('\n').Last();
                Assert.IsTrue(Same(f, Correct(e)), f + " と " + Correct(e));
                foreach (var w in Wrong(e)) Assert.IsFalse(Same(f, w), f + " と " + w);
            }
            foreach (var e in Questions<PropositionLesson>("counter"))
            {
                string f = Line(e, "F = "), g = Line(e, "G = ");
                bool Differs(string label)
                {
                    var bits = Regex.Matches(label, "([PQRS]) = ([TF])").Cast<Match>().Sum(m => m.Groups[2].Value == "T" ? 1 << "PQRS".IndexOf(m.Groups[1].Value[0]) : 0);
                    return Reader.Eval(f, bits) != Reader.Eval(g, bits);
                }
                Assert.IsTrue(Differs(Correct(e)), e.Prompt);
                foreach (var w in Wrong(e)) Assert.IsFalse(Differs(w), e.Prompt + w);
            }
            foreach (var e in Questions<PropositionLesson>("dnf"))
            {
                var rows = Regex.Matches(e.Prompt, "[TF]{3}").Cast<Match>().Select(m => m.Value).ToList();
                bool Fits(string form) => Enumerable.Range(0, 8).All(b => Reader.Eval(form, b) == rows.Contains(string.Concat(Enumerable.Range(0, 3).Select(i => (b >> i & 1) == 1 ? 'T' : 'F'))));
                Assert.GreaterOrEqual(rows.Count, 2);
                Assert.IsTrue(Fits(Correct(e)), e.Prompt + Correct(e));
                foreach (var w in Wrong(e)) Assert.IsFalse(Fits(w), e.Prompt + w);
            }
        }

        [Test]
        public void 写像_量化と写像の種類と合成は_文を読み直した答えと同じ()
        {
            foreach (var e in Questions<FunctionLesson>("quantifier"))
            {
                var pairs = Regex.Matches(e.Prompt, @"\((\d), (\d)\)").Cast<Match>().Select(m => (m.Groups[1].Value[0] - '0', m.Groups[2].Value[0] - '0')).ToHashSet();
                Assert.IsNotEmpty(pairs, e.Prompt);
                var three = new[] { 1, 2, 3 };
                bool ae = three.All(x => three.Any(y => pairs.Contains((x, y)))), ea = three.Any(y => three.All(x => pairs.Contains((x, y))));
                Assert.AreEqual(ae && ea ? "どちらも真" : ae ? "∀x∃y だけ真" : ea ? "∃y∀x だけ真" : "どちらも偽", Correct(e), e.Prompt);
            }
            foreach (var e in Questions<FunctionLesson>("kind"))
            {
                var sets = Regex.Match(e.Prompt, "A の要素は (.*?)、B の要素は (.*?)。");
                int na = sets.Groups[1].Value.Split('、').Length, nb = sets.Groups[2].Value.Split('、').Length;
                var arrows = Regex.Matches(e.Prompt.Split('\n')[1], @"(\w) → (なし|\w(?:・\w)*)").Cast<Match>().Select(m => (from: m.Groups[1].Value, to: m.Groups[2].Value)).ToList();
                var single = arrows.Count == na && arrows.All(a => a.to.Length == 1) && arrows.Select(a => a.from).Distinct().Count() == na;
                bool inj = arrows.Select(a => a.to).Distinct().Count() == na, sur = arrows.Select(a => a.to).Distinct().Count() == nb;
                StringAssert.StartsWith(!single ? "写像ではない" : inj && sur ? "全単射" : inj ? "単射だが" : sur ? "全射だが" : "単射でも全射でもない", Correct(e), e.Prompt);
            }
            foreach (var e in Questions<FunctionLesson>("compose"))
            {
                Dictionary<string, string> Table(string start) => Regex.Matches(Line(e, start), @"(\w) → (\w)").Cast<Match>().ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value);
                var x = Regex.Match(e.Prompt, @"\(g○f\)\((\w)\)").Groups[1].Value;
                Assert.AreEqual(Table("g：")[Table("f：")[x]], Correct(e), e.Prompt);
            }
        }

        [Test]
        public void 写像_否定の正解は_2要素の世界のすべての述語で元の文と反対になる()
        {
            // 文を「量化の並び」と「述語の否定」に分け、x, y が 2 個ずつの世界で調べる
            bool Eval(string s, int world)
            {
                var neg = s.Contains("¬");
                var q = Regex.Matches(s, "([∀∃])([xy])").Cast<Match>().Select(m => (all: m.Groups[1].Value == "∀", x: m.Groups[2].Value == "x")).ToList();
                bool Go(int k, int x, int y)
                {
                    if (k == q.Count) return ((world >> (x * 2 + y) & 1) == 1) != neg;
                    bool a = q[k].x ? Go(k + 1, 0, y) : Go(k + 1, x, 0), b = q[k].x ? Go(k + 1, 1, y) : Go(k + 1, x, 1);
                    return q[k].all ? a && b : a || b;
                }
                return Go(0, 0, 0);
            }
            foreach (var e in Questions<FunctionLesson>("negate", 60))
            {
                var p = e.Prompt.Split('\n').Last();
                Assert.IsTrue(Enumerable.Range(0, 16).All(w => Eval(p, w) != Eval(Correct(e), w)), p + " / " + Correct(e));
                foreach (var x in Wrong(e)) Assert.IsFalse(Enumerable.Range(0, 16).All(w => Eval(p, w) != Eval(x, w)), p + " / " + x);
            }
        }

        [Test]
        public void 剰余算の答えは_1つずつ数えた答えと同じ()
        {
            foreach (var e in Questions<ModularLesson>("negative"))
            {
                var n = Numbers(e.Prompt);
                Assert.AreEqual(Enumerable.Range(0, n[1]).Single(r => (n[0] - r) % n[1] == 0), Number(Correct(e)), e.Prompt);
            }
            foreach (var e in Questions<ModularLesson>("inverse"))
            {
                var n = Numbers(e.Prompt); // a, 1, m, …
                Assert.AreEqual(Enumerable.Range(1, n[2] - 1).Single(x => n[0] * x % n[2] == 1), Number(Correct(e)), e.Prompt);
            }
            foreach (var e in Questions<ModularLesson>("linear"))
            {
                var n = Numbers(e.Prompt); // a, b, m, …
                Assert.AreEqual(Enumerable.Range(0, n[2]).Count(x => (n[0] * x - n[1]) % n[2] == 0), Number(Correct(e)), e.Prompt);
            }
            foreach (var e in Questions<ModularLesson>("power"))
            {
                var n = Numbers(e.Prompt); // a, e, m
                Assert.AreEqual((int)System.Numerics.BigInteger.ModPow(n[0], n[1], n[2]), Number(Correct(e)), e.Prompt);
            }
        }

        [Test]
        public void 表を変える予測の文は_内部の数でなく_行や行き先の名前で書く()
        {
            foreach (var l in new LabLesson[] { LabLessonTests.Load<PropositionLesson>(), LabLessonTests.Load<FunctionLesson>() })
                foreach (var p in l.Presets)
                    foreach (var q in l.Predictions(p.Values))
                    {
                        if (l is PropositionLesson && p.Id == "table") StringAssert.IsMatch("^[TF]{3} の行：[TF] → [TF]$", q.Change);
                        if (l is FunctionLesson) StringAssert.IsMatch("^([1-6a-f] の行き先：[1-6a-fU-Z・なし]+ → [1-6a-fU-Z・なし]+、?)+$", q.Change);
                    }
        }

        [Test]
        public void 数え上げの答えは_全部を書き出して数えた答えと同じ()
        {
            foreach (var e in Questions<CountingLesson>("count", 120))
            {
                var p = e.Prompt;
                var numbers = Numbers(p);
                // 「r 問の問題に n 個の選択肢」「玉 r 個を n 個の箱に」だけ、r が先に出てくる
                var swapped = p.Contains("問の問題") || p.Contains("玉");
                int n = numbers[swapped ? 1 : 0], r = p.Contains("1 位から") ? numbers[2] : numbers[swapped ? 0 : 1];
                bool ordered = p.Contains("順位") || p.Contains("横 1 列") || p.Contains("文字の列") || p.Contains("問の問題"), repeat = p.Contains("何度使っても") || p.Contains("問の問題") || p.Contains("何個買っても") || p.Contains("空の箱");
                var found = new HashSet<string>();
                void Go(List<int> chosen)
                {
                    if (chosen.Count == r) { found.Add(string.Join(",", ordered ? chosen : chosen.OrderBy(x => x).ToList())); return; }
                    for (var i = 0; i < n; i++) if (repeat || !chosen.Contains(i)) Go(chosen.Append(i).ToList());
                }
                Go(new List<int>());
                Assert.AreEqual(found.Count, Number(Correct(e)), p);
            }
            foreach (var e in Questions<CountingLesson>("which"))
            {
                var p = e.Prompt;
                bool ordered = p.Contains("順位") || p.Contains("横 1 列") || p.Contains("文字の列") || p.Contains("問の問題"), repeat = p.Contains("何度使っても") || p.Contains("問の問題") || p.Contains("何個買っても") || p.Contains("空の箱");
                StringAssert.StartsWith(ordered ? repeat ? "重複順列" : "順列" : repeat ? "重複組合せ" : "組合せ", Correct(e), p);
            }
            foreach (var e in Questions<CountingLesson>("inclusion"))
            {
                var n = Numbers(e.Prompt); // 1, max, a, b, c
                Assert.AreEqual(Enumerable.Range(1, System.Math.Abs(n[1])).Count(x => x % n[2] == 0 || x % n[3] == 0 || x % n[4] == 0), Number(Correct(e)), e.Prompt);
            }
            foreach (var e in Questions<CountingLesson>("pigeonhole"))
            {
                var n = Numbers(e.Prompt); // 組の数, 目標
                // いちばん均等に分けたときの最大の組が目標に届く、最小の人数
                Assert.AreEqual(Enumerable.Range(1, 200).First(people => (people + n[0] - 1) / n[0] >= n[1]), Number(Correct(e)), e.Prompt);
            }
        }
    }
}
