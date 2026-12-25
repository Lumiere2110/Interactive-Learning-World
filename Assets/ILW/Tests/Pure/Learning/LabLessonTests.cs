using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ILW.Assessment;
using ILW.Experiments;
using ILW.Learning.Core;
using ILW.Plots;
using NUnit.Framework;

namespace ILW.Tests.Pure.Learning
{
    /// <summary>「実験の教材」の土台で作った教材すべてに共通の決まり。教材を足すと自動で対象になる。</summary>
    public class LabLessonTests
    {
        internal static T Load<T>() where T : LabLesson, new()
        {
            var l = new T();
            Prepare(l);
            return l;
        }

        internal static void Prepare(LabLesson l)
        {
            l.Initialize(new LessonContext());
            l.Load(LessonTestData.Load(l.Id.Value));
        }

        internal static IEnumerable<Type> Types() => AppDomain.CurrentDomain.GetAssemblies().Where(a => a.GetName().Name.StartsWith("ILW", StringComparison.Ordinal))
            .SelectMany(a => a.GetTypes()).Where(t => typeof(LabLesson).IsAssignableFrom(t) && !t.IsAbstract).OrderBy(t => t.Name);

        internal static IEnumerable<LabLesson> All()
        {
            // 参照しているアセンブリを読み込ませる
            GC.KeepAlive(typeof(ILW.Lessons.Physics.Electrostatics.PotentialLesson));
            GC.KeepAlive(typeof(ILW.Lessons.Physics.Magnetism.WaveLesson));
            GC.KeepAlive(typeof(ILW.Lessons.Math.Discrete.PropositionLesson));
            GC.KeepAlive(typeof(ILW.Lessons.Eng.Electric.NetworkLesson));
            GC.KeepAlive(typeof(ILW.Lessons.Info.Security.RiskLesson));
            GC.KeepAlive(typeof(ILW.Lessons.Math.Calculus.LimitsLesson));
            foreach (var t in Types())
            {
                var l = (LabLesson)Activator.CreateInstance(t);
                Prepare(l);
                yield return l;
            }
        }

        [Test]
        public void よく使う設定はすべて使え_結果_手順_グラフがそろう()
        {
            foreach (var l in All())
                foreach (var p in l.Presets)
                {
                    var r = l.TrySetAll(p.Values);
                    Assert.IsTrue(r.Accepted, l.Id + " " + p.Id + "：" + r.Reason);
                    var s = l.CurrentSnapshot;
                    Assert.IsNotEmpty(l.ResultText(s.Result));
                    Assert.IsNotEmpty(s.Steps);
                    var plots = l.Plots(s.Result);
                    // 物理の教材には必ずグラフがある。数学の教材は、量の変化でないもの（真偽・個数）が多いので無くてもよい
                    if (l.Id.Value.StartsWith("physics.", StringComparison.Ordinal)) Assert.IsNotEmpty(plots, l.Id + " グラフ");
                    foreach (var g in plots)
                    {
                        Assert.IsNotEmpty(g.Segments(g.Series[0]), l.Id + " " + p.Id + " " + g.Title);
                        foreach (var m in g.Markers) Assert.IsTrue(g.Visible(m), l.Id + " " + p.Id + " " + g.Title + " の印 " + m.Label);
                    }
                    foreach (var text in new[] { l.ResultText(s.Result) }.Concat(s.Steps.Select(x => x.Detail))) Clean(text, l.Id + " " + p.Id);
                }
        }

        private static void Clean(string text, string where)
        {
            foreach (var bad in new[] { "NaN", "∞", "Infinity", "{", "}" }) Assert.Less(text.IndexOf(bad, System.StringComparison.Ordinal), 0, where + "：" + text);
        }

        [Test]
        public void どの値も_端を越えると理由つきで断り_値は変わらない()
        {
            foreach (var l in All())
                foreach (var spec in l.Parameters)
                    foreach (var v in new[] { spec.Min - 1, spec.Max + 1, spec.Min - 10, spec.Max + 10 })
                    {
                        var before = l.Values[spec.Id];
                        var r = l.TrySetParameter(spec.Id, ParameterValue.Integer(v));
                        Assert.IsFalse(r.Accepted, l.Id + " " + spec.Id + " " + v);
                        Assert.IsNotEmpty(r.Reason, l.Id + " " + spec.Id);
                        Assert.AreEqual(before, l.Values[spec.Id], l.Id + " " + spec.Id);
                    }
        }

        [Test]
        public void よく使う設定から予測の問題が出せて_すべての種類の予測がどこかで出る()
        {
            foreach (var l in All())
            {
                var why = new HashSet<string>();
                foreach (var p in l.Presets)
                {
                    var list = l.Predictions(p.Values);
                    Assert.IsNotEmpty(list, l.Id + " " + p.Id);
                    foreach (var q in list)
                    {
                        why.Add(q.Why);
                        Assert.IsTrue(l.TrySetAll(q.After).Accepted, l.Id + " " + q.Change);
                        Assert.IsNotEmpty(q.Change);
                        Clean(q.Fact, l.Id + " " + q.Change);
                        Assert.AreEqual(1, q.Choices.Count(c => q.IsCorrect(c.Id)));
                    }
                    Assert.AreEqual(l.CreatePrediction(p.Values, 5).Prompt, l.CreatePrediction(p.Values, 5).Prompt, "同じ番号なら同じ問題");
                }
                var texts = LessonTestData.Load(l.Id.Value).Texts.Where(t => t.Key.StartsWith("why.", StringComparison.Ordinal)).Select(t => t.Value).Distinct().ToList();
                CollectionAssert.IsSubsetOf(texts.Where(t => !why.Contains(t)), Unreached, l.Id + " 出ない予測");
            }
        }

        /// <summary>よく使う設定からは出ない（値を変えると出る）予測の理由の文。教材ごとのテストで確かめる。</summary>
        private static readonly string[] Unreached = new string[0];

        [Test]
        public void 確認問題_300通りで正解は1つ_文字が重ならず_同じ番号は同じ問題_ヒントは3つ()
        {
            foreach (var l in All())
                foreach (var kind in l.ExerciseKinds)
                    for (var seed = 0; seed < 300; seed++)
                    {
                        var e = l.CreateExercise(kind.Id, seed);
                        var where = l.Id + " " + kind.Id + " " + seed;
                        Assert.AreEqual(kind.Id, e.KindId, where);
                        Assert.GreaterOrEqual(e.Choices.Count, 3, where);
                        CollectionAssert.AllItemsAreUnique(e.Choices.Select(c => c.Label), where);
                        CollectionAssert.AllItemsAreUnique(e.Choices.Select(c => c.Id), where);
                        Assert.AreEqual(1, e.Choices.Count(c => e.Grade(Answer.Single(c.Id)).Correct), where);
                        Clean(e.Prompt, where);
                        foreach (var c in e.Choices) Clean(c.Label, where);
                        var again = l.CreateExercise(kind.Id, seed);
                        Assert.AreEqual(e.Prompt, again.Prompt, where);
                        CollectionAssert.AreEqual(e.Choices.Select(c => c.Id + c.Label), again.Choices.Select(c => c.Id + c.Label), where);
                        var hints = ((IHintedExercise)e).Hints;
                        Assert.AreEqual(LabLesson.HintCount, hints.Count);
                        // ヒントに答えそのものを書かない
                        var answer = e.Choices.First(c => e.Grade(Answer.Single(c.Id)).Correct).Label;
                        if (answer.Any(char.IsDigit) && answer.Length > 4) foreach (var h in hints) StringAssert.DoesNotContain(answer, h, where);
                    }
        }

        [Test]
        public void 選ばれた間違いには理由が出る()
        {
            foreach (var l in All())
            {
                var seen = 0;
                foreach (var kind in l.ExerciseKinds)
                    for (var seed = 0; seed < 40; seed++)
                    {
                        var e = l.CreateExercise(kind.Id, seed);
                        seen += e.Choices.Count(c => e.Grade(Answer.Single(c.Id)).Mistake != null);
                    }
                Assert.Greater(seen, 50, l.Id.Value);
            }
        }

        [Test]
        public void 乱数で値を選んでも_拒否には理由があり_受けた値は計算できる()
        {
            var rng = new Random(7);
            foreach (var l in All())
                for (var i = 0; i < 300; i++)
                {
                    var before = l.CurrentSnapshot.Version;
                    var r = l.TrySetAll(l.Fields.ToDictionary(f => f.Id, f => rng.Next(f.Min, f.Max + 1)));
                    if (!r.Accepted) { Assert.IsNotEmpty(r.Reason); Assert.AreEqual(before, l.CurrentSnapshot.Version, "拒否では変えない"); continue; }
                    var where = l.Id + " " + string.Join(",", l.CurrentValues);
                    Clean(l.ResultText(l.CurrentSnapshot.Result), where);
                    foreach (var s in l.CurrentSnapshot.Steps) Clean(s.Detail, where);
                    foreach (var g in l.Plots(l.CurrentSnapshot.Result)) foreach (var m in g.Markers) Assert.IsFalse(double.IsNaN(m.X + m.Y), where);
                    foreach (var q in l.Predictions(l.CurrentValues)) Clean(q.Fact, where);
                }
        }
    }
}
