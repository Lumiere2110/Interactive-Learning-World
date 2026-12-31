using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Assessment;
using ILW.Experiments;
using ILW.Formulas;
using NUnit.Framework;

namespace ILW.Tests.Pure.Quality
{
    using Math = System.Math;

    /// <summary>問題を読まずに当てられないか・答えが漏れていないか・表示が壊れていないかを、全教材の全種類で調べる。</summary>
    public class ExerciseFairnessTests
    {
        private const int Seeds = 200;

        /// <summary>
        /// 作用反作用（2 つの力は等しい）を問うため、いつも同じ正解になると分かっている種類。
        /// ここを増やさないこと。直したら、この一覧から消す（消し忘れもテストで分かる）。
        /// </summary>
        private static readonly string[] KnownConstantAnswer = { "physics.electrostatics.coulomb/reaction" };

        /// <summary>同点のときにどれを選んでもよい問題。</summary>
        private static readonly string[] SeveralCorrect = { "info.graph.shortest-path/next" };

        private static string CorrectId(IExercise e) => e.Choices.First(c => e.Grade(Answer.Single(c.Id)).Correct).Id;

        private sealed class Sweep
        {
            public string Name;
            public readonly HashSet<string> Labels = new HashSet<string>();
            public readonly Dictionary<int, int> Positions = new Dictionary<int, int>();
            public int MostCorrect, LeastCorrect = int.MaxValue;
        }

        /// <summary>1 つ選ぶ問題を全種類・全番号で 1 回だけ作り、下の 3 つのテストで使い回す。</summary>
        private static readonly Lazy<IReadOnlyList<Sweep>> Sweeps = new Lazy<IReadOnlyList<Sweep>>(() =>
        {
            var all = new List<Sweep>();
            foreach (var (lesson, kind, make) in LessonSet.Exercises())
            {
                var sweep = new Sweep { Name = lesson.Id.Value + "/" + kind };
                for (var seed = 0; seed < Seeds; seed++)
                {
                    var e = make(seed);
                    if (e.Format != AnswerFormat.SingleChoice) break;
                    var correct = Enumerable.Range(0, e.Choices.Count).Where(i => e.Grade(Answer.Single(e.Choices[i].Id)).Correct).ToList();
                    sweep.MostCorrect = Math.Max(sweep.MostCorrect, correct.Count);
                    sweep.LeastCorrect = Math.Min(sweep.LeastCorrect, correct.Count);
                    if (correct.Count == 0) continue;
                    sweep.Labels.Add(e.Choices[correct[0]].Label);
                    sweep.Positions[correct[0]] = sweep.Positions.TryGetValue(correct[0], out var n) ? n + 1 : 1;
                }
                if (sweep.LeastCorrect != int.MaxValue) all.Add(sweep);
            }
            return all;
        });

        [Test]
        public void 一つ選ぶ問題の正解は1つ_同点を認める種類は分かっているものだけ()
        {
            Assert.Greater(Sweeps.Value.Count, 150, "調べた種類が少なすぎる");
            CollectionAssert.IsEmpty(Sweeps.Value.Where(s => s.LeastCorrect == 0).Select(s => s.Name));
            CollectionAssert.AreEquivalent(SeveralCorrect, Sweeps.Value.Where(s => s.MostCorrect > 1).Select(s => s.Name));
        }

        [Test]
        public void 番号を変えても正解がいつも同じ種類は_分かっているものだけ() =>
            CollectionAssert.AreEquivalent(KnownConstantAnswer, Sweeps.Value.Where(s => s.Labels.Count == 1).Select(s => s.Name));

        [Test]
        public void 同じ場所を選び続けても_種類ごとの正答率が8割を超えない() =>
            CollectionAssert.IsEmpty(Sweeps.Value.Where(s => !KnownConstantAnswer.Contains(s.Name) && s.Positions.Values.Max() > Seeds * 0.8)
                .Select(s => s.Name + "：" + s.Positions.Values.Max() + "/" + Seeds));

        [Test]
        public void 同じ番号なら問題もヒントも正解も同じ_選択肢の文字は重ならない()
        {
            foreach (var (lesson, kind, make) in LessonSet.Exercises())
                for (var seed = 0; seed < 40; seed++)
                {
                    IExercise a = make(seed), b = make(seed);
                    var where = lesson.Id + "/" + kind + " " + seed;
                    Assert.AreEqual(a.Prompt, b.Prompt, where);
                    CollectionAssert.AreEqual(a.Choices.Select(c => c.Id + c.Label), b.Choices.Select(c => c.Id + c.Label), where);
                    if (a is IHintedExercise ha) CollectionAssert.AreEqual(ha.Hints, ((IHintedExercise)b).Hints, where);
                    if (a.Format == AnswerFormat.SingleChoice) Assert.AreEqual(CorrectId(a), CorrectId(b), where);
                    Assert.AreEqual(a.Choices.Count, a.Choices.Select(c => c.Label.Trim()).Distinct().Count(), where);
                }
        }

        [Test]
        public void 問題とヒントと選択肢に_差し込み残しや数でない値が出ない()
        {
            var bad = new[] { "{", "}", "NaN", "Infinity", "\\frac", "\\sqrt", "undefined", "null" };
            // 集合の表記 { } を使う教材は、かっこだけ除く。
            var braces = new[] { "math.sets.binary-relation", "math.language.automata", "math.logic.quantifiers-functions" };
            foreach (var (lesson, kind, make) in LessonSet.Exercises())
                for (var seed = 0; seed < 100; seed++)
                {
                    var e = make(seed);
                    var all = new[] { e.Prompt }.Concat(e.Choices.Select(c => c.Label)).Concat(e is IHintedExercise h ? h.Hints : new string[0]);
                    foreach (var text in all)
                        foreach (var b in bad.Where(b => b.Length > 1 || !braces.Contains(lesson.Id.Value)))
                            StringAssert.DoesNotContain(b, text, lesson.Id + "/" + kind + " " + seed);
                }
        }

        [Test]
        public void 未選択や知らない選択肢は_例外を出さず正解にもしない()
        {
            foreach (var (lesson, kind, make) in LessonSet.Exercises())
            {
                var e = make(7);
                if (e.Format != AnswerFormat.SingleChoice) continue;
                Assert.IsFalse(e.Grade(Answer.Choices(new string[0])).Correct, lesson.Id + "/" + kind);
                Assert.IsFalse(e.Grade(Answer.Single("__unknown__")).Correct, lesson.Id + "/" + kind);
            }
        }

        [TestCase(@"2^{\frac{n}{2}}", "2^(n/2)")]
        [TestCase(@"\sqrt{\frac{L}{C}}", "√(L/C)")]
        [TestCase(@"\frac{\frac{a}{b}}{c}", "(a/b)/c")]
        [Explicit("既知の不具合 QA-04：MathFraction.NeedsParens が無く、1 行にした式の意味が変わる（docs/CLAUDE_QUALITY_AUDIT.md）")]
        public void 既知の不具合_1行にした式でも分数のまとまりが分かる(string layout, string plain) =>
            Assert.AreEqual(plain, MathParser.Parse(layout).ToPlain());
    }
}
