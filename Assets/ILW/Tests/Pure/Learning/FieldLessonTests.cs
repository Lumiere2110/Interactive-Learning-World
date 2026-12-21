using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Assessment;
using ILW.Learning.Core;
using ILW.Lessons.Physics.Electrostatics;
using ILW.Models.Physics;
using NUnit.Framework;

namespace ILW.Tests.Pure.Learning
{
    /// <summary>電磁気学研究棟 1 階の実験 2「電場と試験電荷」：手計算・E = F/q・向き・拒否・復元・予測・確認問題。</summary>
    public class FieldLessonTests
    {
        internal static FieldLesson NewLesson()
        {
            var l = new FieldLesson();
            l.Initialize(new LessonContext());
            l.Load(LessonTestData.Load(FieldLesson.IdText));
            return l;
        }

        private static FieldResult R(FieldLesson l) => l.CurrentSnapshot.ResultAs<FieldResult>();
        private static void Set(FieldLesson l, string id, int v) => Assert.IsTrue(l.TrySetParameter(id, ParameterValue.Integer(v)).Accepted, id + "=" + v);

        [Test]
        public void 初期状態は4nCから10cm_手計算で3595ニュートン毎クーロン外向き()
        {
            var l = NewLesson();
            var r = R(l);
            Assert.AreEqual(new FieldSetting(4, 1, 10, 0), r.Setting);
            // 8.9875517862e9 × 4e-9 / 0.1² = 3595.0207145 N/C
            Assert.AreEqual(3595.0207145, r.Field.Length, 1e-6);
            Assert.Greater(r.Field.X, 0, "正の Q の電場は外向き（P は右なので +x）");
            Assert.AreEqual(0, r.Field.Y, 1e-12);
            Assert.IsTrue(r.FieldOutward);
            Assert.AreEqual(3.5950207145e-6, r.Force.Length, 1e-15, "F = qE（1 nC）");
            var steps = l.CurrentSnapshot.Steps;
            Assert.AreEqual(4, steps.Count);
            Assert.AreEqual("E = k|Q|/r² = 8.99×10^9 × |4.00×10^-9| / (1.00×10^-1)² = 3.60 kN/C", steps[1].Detail);
            StringAssert.Contains("3.60 kN/C（E と同じ。q によらない）", steps[3].Detail);
            StringAssert.Contains("Q から遠ざかる向き", l.Explain().Single(e => e.Key == "result").Body);
        }

        [Test]
        public void 試験電荷を変えても電場は同じ_力はqに比例し負なら逆向き()
        {
            var l = NewLesson();
            Set(l, FieldLesson.X, -7);
            Set(l, FieldLesson.Y, 13);
            var e0 = R(l).Field;
            foreach (var q in new[] { -5, -3, -1, 1, 2, 5 })
            {
                Set(l, FieldLesson.Test, q);
                var r = R(l);
                Assert.AreEqual(0, (r.Field - e0).Length, 1e-9 * e0.Length, "E は q によらない（q = " + q + "）");
                // F はクーロンの法則で直接計算した値。F/q が E に一致する
                Assert.AreEqual(0, (r.ForcePerCharge.Value - e0).Length, 1e-9 * e0.Length, "F/q = E（q = " + q + "）");
                Assert.AreEqual(q > 0, r.ForceAlongField, "q が正なら F は E と同じ向き");
            }
            Set(l, FieldLesson.Test, 0);
            Assert.IsNull(R(l).ForcePerCharge, "q = 0 なら F/q は求められない");
            Assert.AreEqual(0, (R(l).Field - e0).Length, 1e-9 * e0.Length, "q = 0 でも E は決まっている");
            StringAssert.Contains("求められない", l.CurrentSnapshot.Steps[3].Detail);
        }

        [Test]
        public void 負の源の電場は内向き_距離2倍で4分の1()
        {
            var l = NewLesson();
            Set(l, FieldLesson.Source, -4);
            Assert.IsFalse(R(l).FieldOutward);
            Assert.Less(R(l).Field.X, 0);
            var e10 = R(l).Field.Length;
            Set(l, FieldLesson.X, 20);
            Assert.AreEqual(0.25, R(l).Field.Length / e10, 1e-12);
            Set(l, FieldLesson.Source, 0);
            Assert.AreEqual(0, R(l).Field.Length);
            StringAssert.Contains("電場は無い", l.Explain().Single(e => e.Key == "result").Body);
        }

        [Test]
        public void 範囲外とQと同じ点は理由つきで拒否して状態を変えない()
        {
            var l = NewLesson();
            var v = l.CurrentSnapshot.Version;
            foreach (var (id, x) in new[] { (FieldLesson.Source, 11), (FieldLesson.Test, 6), (FieldLesson.Test, -6), (FieldLesson.X, 31), (FieldLesson.Y, -21) })
            {
                var res = l.TrySetParameter(id, ParameterValue.Integer(x));
                Assert.IsFalse(res.Accepted, id + "=" + x);
                Assert.IsNotEmpty(res.Reason);
            }
            Set(l, FieldLesson.Y, 0);
            var same = l.TrySetParameter(FieldLesson.X, ParameterValue.Integer(0));
            Assert.IsFalse(same.Accepted);
            StringAssert.Contains("同じ点", same.Reason);
            Assert.AreEqual(10, l.Values[FieldLesson.X]);
            Assert.IsFalse(l.TrySetParameter("z", ParameterValue.Integer(1)).Accepted);
            Assert.AreEqual(v + 1, l.CurrentSnapshot.Version, "拒否は状態を変えない（受け付けた y = 0 の 1 回だけ進む）");
        }

        [Test]
        public void 保存した状態に戻せる_壊れた状態は拒否()
        {
            var l = NewLesson();
            Set(l, FieldLesson.Source, -9);
            Set(l, FieldLesson.Y, 15);
            var saved = l.CurrentSnapshot.Parameters;
            var l2 = NewLesson();
            Assert.IsTrue(l2.Restore(saved).Accepted);
            Assert.AreEqual(R(l).Setting, R(l2).Setting);
            var broken = saved.ToDictionary(kv => kv.Key, kv => kv.Value);
            broken[FieldLesson.X] = ParameterValue.Integer(0);
            broken[FieldLesson.Y] = ParameterValue.Integer(0);
            Assert.IsFalse(l2.Restore(broken).Accepted, "P が Q と同じ点");
            broken.Remove(FieldLesson.X);
            Assert.IsFalse(l2.Restore(broken).Accepted, "値が足りない");
            Assert.AreEqual(R(l).Setting, R(l2).Setting, "拒否は状態を変えない");
        }

        [Test]
        public void 予測の正解は計算した比から_変え方ごとに期待どおり()
        {
            // 期待値は変え方の意味から独立に書く（E は q によらない・Q に比例・距離の 2 乗に反比例・Q の符号で向き）
            var expected = new Dictionary<FieldChange, (string ratio, bool same)>
            {
                { FieldChange.TestDouble, ("1", true) }, { FieldChange.TestFlip, ("1", true) },
                { FieldChange.SourceDouble, ("2", true) }, { FieldChange.SourceFlip, ("1", false) },
                { FieldChange.DistanceDouble, ("1/4", true) }, { FieldChange.DistanceHalf, ("4", true) },
            };
            var seen = new HashSet<FieldChange>();
            foreach (var s in new[] { new FieldSetting(4, 1, 10, 0), new FieldSetting(-3, -2, -6, 8), new FieldSetting(5, 2, 4, -6), new FieldSetting(1, 1, 2, 2) })
                foreach (var change in FieldPrediction.Feasible(s))
                {
                    seen.Add(change);
                    Assert.IsTrue(FieldPrediction.TryApply(s, change, out var after));
                    var task = new FieldPredictionTask(s, change, after);
                    Assert.AreEqual(expected[change].ratio, task.CorrectRatio, s + " " + change);
                    Assert.AreEqual(expected[change].same, task.CorrectSame, s + " " + change);
                    Assert.IsTrue(task.Compare(task.CorrectRatio, task.CorrectSame).RatioCorrect);
                    Assert.IsFalse(task.Compare("2", !task.CorrectSame).DirectionCorrect);
                }
            CollectionAssert.AreEquivalent(expected.Keys, seen, "どの変え方も 1 度は確かめた");
            Assert.IsEmpty(FieldPrediction.Feasible(new FieldSetting(0, 1, 10, 0)), "Q = 0 では出さない");
            Assert.IsNull(FieldPrediction.Create(new FieldSetting(0, 1, 10, 0), 1));
            Assert.IsFalse(FieldPrediction.Feasible(new FieldSetting(4, 0, 10, 0)).Contains(FieldChange.TestDouble), "q = 0 を 2 倍にはしない");
            Assert.IsFalse(FieldPrediction.Feasible(new FieldSetting(4, 1, 20, 0)).Contains(FieldChange.DistanceDouble), "盤の外へは出さない");
            Assert.IsFalse(FieldPrediction.Feasible(new FieldSetting(8, 1, 20, 0)).Contains(FieldChange.SourceDouble), "Q の範囲外へは出さない");
        }

        [Test]
        public void 予測の文と比較の文を作れる()
        {
            var l = NewLesson();
            var s = new FieldSetting(4, 1, 10, 0);
            FieldPrediction.TryApply(s, FieldChange.TestDouble, out var after);
            var task = new FieldPredictionTask(s, FieldChange.TestDouble, after);
            StringAssert.Contains("試験電荷 q を +1 nC から +2 nC にする", l.Texts.Prompt(task));
            var lines = l.Texts.Comparison(task.Compare("2", true));
            Assert.AreEqual("E の倍率：予測 2 倍 → 計算 1 倍（3.60 kN/C → 3.60 kN/C）", lines[0]);
            Assert.AreEqual("E の向き：予測「変わらない」 → 計算「変わらない」", lines[1]);
            StringAssert.Contains("3.60 μN → 7.19 μN", lines[2]);
            StringAssert.Contains("q によらない", lines[3]);
        }

        // ---------------- 確認問題 ----------------

        [Test]
        public void 確認問題は4種類_同じ種なら同じ問題()
        {
            var l = NewLesson();
            CollectionAssert.AreEqual(new[] { "ratio", "independence", "direction", "value" }, l.ExerciseKinds.Select(k => k.Id).ToArray());
            foreach (var k in FieldExercises.Kinds)
                Assert.AreEqual(l.CreateExercise(k, 7).Prompt, l.CreateExercise(k, 7).Prompt, k);
            Assert.Throws<ArgumentException>(() => l.CreateExercise("x", 1));
        }

        /// <summary>正解は、出題した設定を計算し直して独立に決めた答えと一致する。</summary>
        [Test]
        public void どの種でも正解は計算と一致し_正解だけが正解()
        {
            var l = NewLesson();
            for (var seed = 1; seed <= 150; seed++)
                foreach (var kind in FieldExercises.Kinds)
                {
                    var e = l.CreateExercise(kind, seed);
                    var d = (FieldExerciseData)e.Data;
                    Assert.IsTrue(d.Setting.IsValid);
                    string correct;
                    switch (kind)
                    {
                        case "direction":
                            // q と Q が同符号なら外向き（しりぞけ合う）
                            correct = (d.Setting.Source > 0) == (d.Setting.Test > 0) ? "out" : "in";
                            break;
                        case "value":
                            correct = "correct";
                            Assert.AreEqual(FieldTexts.Field(PhysicalConstants.Coulomb * System.Math.Abs(d.Setting.Source) * 1e-9 / System.Math.Pow(d.Setting.DistanceCm / 100, 2)),
                                e.Choices.Single(c => c.Id == "correct").Label);
                            break;
                        case "independence":
                            correct = e.Choices.Single(c => c.Label.StartsWith("E は 1 倍、F は ") && !c.Label.EndsWith("F は 1 倍")).Id;
                            break;
                        default:
                            // 変える前と後を計算し直した比
                            correct = CoulombPrediction.MatchRatio(d.Task.After.Compute().Field.Length / d.Result.Field.Length);
                            Assert.AreEqual(9, e.Choices.Count);
                            break;
                    }
                    foreach (var c in e.Choices)
                        Assert.AreEqual(c.Id == correct, e.Grade(Answer.Single(c.Id)).Correct, kind + " seed " + seed + " " + c.Id);
                    Assert.IsFalse(e.Grade(Answer.Choices(new string[0])).Correct);
                }
        }

        [Test]
        public void 大きさの問題_よくある間違いを選ぶと理由を言う()
        {
            var e = NewLesson().CreateExercise("value", 3);
            var d = (FieldExerciseData)e.Data;
            var g = e.Grade(Answer.Single("force"));
            Assert.IsFalse(g.Correct);
            StringAssert.Contains("E = F/q", g.Details[0]);
            StringAssert.Contains("E = k|Q|/r²", g.Details.Last());
            Assert.AreEqual(FieldTexts.Field(d.Result.Field.Length * 1e-4), e.Choices.Single(c => c.Id == "cm").Label, "cm のままだと 1/10^4");
        }
    }
}
