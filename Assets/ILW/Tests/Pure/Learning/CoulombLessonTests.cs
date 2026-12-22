using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Assessment;
using ILW.EMBuilding.Layout;
using ILW.Learning.Core;
using ILW.Lessons.Physics.Electrostatics;
using NUnit.Framework;

namespace ILW.Tests.Pure.Learning
{
    /// <summary>電磁気学研究棟 1 階の実験 1「クーロンの法則」：手計算・操作と拒否・復元・予測と比較・確認問題。</summary>
    public class CoulombLessonTests
    {
        internal static CoulombLesson NewLesson()
        {
            var l = new CoulombLesson();
            l.Initialize(new LessonContext());
            l.Load(LessonTestData.Load(CoulombLesson.IdText));
            return l;
        }

        private static CoulombResult R(CoulombLesson l) => l.CurrentSnapshot.ResultAs<CoulombResult>();
        private static void Set(CoulombLesson l, string id, int v) => Assert.IsTrue(l.TrySetParameter(id, ParameterValue.Integer(v)).Accepted, id + "=" + v);

        [Test]
        public void 初期状態は3nCとマイナス2nCが5cm_手計算で21_6マイクロニュートン引き合う()
        {
            var l = NewLesson();
            var r = R(l);
            Assert.AreEqual(new CoulombSetting(3, -2, 5), r.Setting);
            // 8.9875517862e9 × 3e-9 × 2e-9 / 0.05² = 2.1570124287e-5 N
            Assert.AreEqual(2.1570124287e-5, r.Magnitude, 1e-14);
            Assert.AreEqual(Interaction.Attract, r.Kind);
            Assert.IsTrue(r.ForceOn2TowardQ1);
            Assert.Greater(r.ForceOn1.X, 0, "q1（左）は右の q2 へ引かれる");
            Assert.Less(r.ForceOn2.X, 0);
            var steps = l.CurrentSnapshot.Steps;
            Assert.AreEqual(3, steps.Count);
            Assert.AreEqual("q1 = 3.00×10^-9 C、q2 = -2.00×10^-9 C、r = 5.00×10^-2 m", steps[0].Detail);
            Assert.AreEqual("F = k|q1 q2|/r² = 8.99×10^9 × |(3.00×10^-9) × (-2.00×10^-9)| / (5.00×10^-2)² = 21.6 μN", steps[1].Detail);
            StringAssert.Contains("21.6 μN（違う符号なので、引き合う）", l.Explain().Single(e => e.Key == "result").Body);
        }

        [Test]
        public void 操作で値が変わり_範囲外は理由つきで拒否して状態を変えない()
        {
            var l = NewLesson();
            Set(l, CoulombLesson.Q1, 10);
            Set(l, CoulombLesson.Q2, 10);
            Set(l, CoulombLesson.R, 1);
            Assert.AreEqual(8.9875517862e-3, R(l).Magnitude, 1e-12, "10 nC・10 nC・1 cm");
            Assert.AreEqual(Interaction.Repel, R(l).Kind);
            var before = l.CurrentSnapshot.Version;
            foreach (var (id, v) in new[] { (CoulombLesson.Q1, 11), (CoulombLesson.Q2, -11), (CoulombLesson.R, 0), (CoulombLesson.R, 51) })
            {
                var res = l.TrySetParameter(id, ParameterValue.Integer(v));
                Assert.IsFalse(res.Accepted, id + "=" + v);
                Assert.IsNotEmpty(res.Reason);
            }
            StringAssert.Contains("同じ点に重ねることはできない", l.TrySetParameter(CoulombLesson.R, ParameterValue.Integer(0)).Reason);
            Assert.IsFalse(l.TrySetParameter("x", ParameterValue.Integer(1)).Accepted);
            Assert.IsFalse(l.TrySetParameter(CoulombLesson.R, ParameterValue.Choice("a")).Accepted);
            Assert.AreEqual(before, l.CurrentSnapshot.Version, "拒否したら変えない");
            Assert.AreEqual(new CoulombSetting(10, 10, 1), R(l).Setting);
        }

        [Test]
        public void 電荷が0なら力は0で_その理由を書く()
        {
            var l = NewLesson();
            Set(l, CoulombLesson.Q2, 0);
            Assert.AreEqual(0.0, R(l).Magnitude);
            Assert.AreEqual(Interaction.None, R(l).Kind);
            Assert.AreEqual(0.0, R(l).ForceOn1.Length);
            StringAssert.Contains("q2 が 0 なので、力ははたらかない", l.Explain().Single(e => e.Key == "result").Body);
        }

        [Test]
        public void 理想化と現実のずれを書き_近いときは注意を足す()
        {
            var l = NewLesson();
            var ideal = l.Explain().Single(e => e.Key == "ideal").Body;
            StringAssert.Contains("約 0.06% 小さい", ideal, "1 − 1/1.0006 = 0.0600%");
            Assert.IsFalse(l.Explain().Any(e => e.Key == "near"));
            Set(l, CoulombLesson.R, 2);
            StringAssert.Contains("r = 2 cm は近い", l.Explain().Single(e => e.Key == "near").Body);
        }

        [Test]
        public void 保存した状態に戻せる_壊れた状態は拒否()
        {
            var l = NewLesson();
            var saved = new Dictionary<string, ParameterValue>
            {
                { "q1", ParameterValue.Integer(-4) }, { "q2", ParameterValue.Integer(7) }, { "r", ParameterValue.Integer(12) },
            };
            Assert.IsTrue(l.Restore(saved).Accepted);
            Assert.AreEqual(new CoulombSetting(-4, 7, 12), R(l).Setting);
            Assert.IsFalse(l.Restore(new Dictionary<string, ParameterValue> { { "q1", ParameterValue.Integer(1) } }).Accepted);
            saved["r"] = ParameterValue.Integer(99);
            Assert.IsFalse(l.Restore(saved).Accepted);
            Assert.AreEqual(new CoulombSetting(-4, 7, 12), R(l).Setting, "拒否したら変えない");
        }

        [Test]
        public void 研究棟の教材の印は建物の配置と同じ()
        {
            Assert.AreEqual(CoulombLesson.EMBuildingPrefix, EMBuildingLayout.LessonPrefix);
            Assert.IsTrue(EMBuildingLayout.IsBuildingLesson(CoulombLesson.IdText));
            Assert.IsFalse(EMBuildingLayout.IsBuildingLesson("eng.circuit.dc"));
        }

        [Test]
        public void 実験装置のメニューは実験1_2_3の順で_教材のIDと一致する()
        {
            CollectionAssert.AreEqual(new[] { CoulombLesson.IdText, FieldLesson.IdText, SuperpositionLesson.IdText }, EMBuildingLayout.LessonOrder);
            Assert.AreEqual(0, EMBuildingLayout.OrderOf(CoulombLesson.IdText));
            Assert.AreEqual(2, EMBuildingLayout.OrderOf(SuperpositionLesson.IdText));
            Assert.AreEqual(3, EMBuildingLayout.OrderOf("physics.electrostatics.other"), "一覧に無いものは後ろ");
            foreach (var id in EMBuildingLayout.LessonOrder) Assert.IsTrue(EMBuildingLayout.IsBuildingLesson(id));
        }

        [Test]
        public void 単位換算の解説はcmのままだと1万分の1に小さく出ると説明し確認問題と一致する()
        {
            var def = LessonTestData.Load(CoulombLesson.IdText);
            var section = def.Sections.Single(s => s.Heading == "単位をそろえる");
            StringAssert.DoesNotContain("大きく", section.Body);
            StringAssert.Contains("小さく", section.Body);
            StringAssert.Contains("1/10^4", section.Body);
            // 確認問題の「r を cm のまま入れた」選択肢とも同じ向き（1/10^4 倍）
            var e = NewLesson().CreateExercise(CoulombExercises.Value, 5);
            var d = (CoulombExerciseData)e.Data;
            Assert.AreEqual(CoulombTexts.Force(d.Result.Magnitude * 1e-4), e.Choices.Single(c => c.Id == "cm").Label);
        }
    }

    public class CoulombPredictionTests
    {
        [Test]
        public void 倍率は手書きせず計算した比から選ぶ_どの変え方も正しい倍率になる()
        {
            var s = new CoulombSetting(2, -3, 10);
            var expected = new Dictionary<PredictionChange, string>
            {
                [PredictionChange.DistanceDouble] = "1/4", [PredictionChange.DistanceTriple] = "1/9", [PredictionChange.DistanceHalf] = "4",
                [PredictionChange.Charge1Double] = "2", [PredictionChange.Charge1Triple] = "3", [PredictionChange.BothDouble] = "4",
                [PredictionChange.Charge1Flip] = "1",
            };
            CollectionAssert.AreEquivalent(expected.Keys, CoulombPrediction.Feasible(s));
            for (var seed = 0; seed < 60; seed++)
            {
                var t = CoulombPrediction.Create(s, seed);
                Assert.AreEqual(expected[t.Change], t.CorrectRatio, t.Change.ToString());
                Assert.AreEqual(CoulombPrediction.RatioValue(t.CorrectRatio), t.MeasuredRatio, 1e-12);
            }
        }

        [Test]
        public void 範囲を超える変え方と_力が0の設定からは出さない()
        {
            var big = CoulombPrediction.Feasible(new CoulombSetting(6, 4, 30));
            CollectionAssert.DoesNotContain(big, PredictionChange.DistanceDouble, "60 cm は盤を超える");
            CollectionAssert.DoesNotContain(big, PredictionChange.Charge1Double, "12 nC は範囲外");
            CollectionAssert.Contains(big, PredictionChange.DistanceHalf);
            CollectionAssert.DoesNotContain(CoulombPrediction.Feasible(new CoulombSetting(6, 4, 7)), PredictionChange.DistanceHalf, "3.5 cm は整数でない");
            Assert.IsEmpty(CoulombPrediction.Feasible(new CoulombSetting(0, 4, 7)));
            Assert.IsNull(CoulombPrediction.Create(new CoulombSetting(5, 0, 7), 1));
        }

        [Test]
        public void 比較_倍率_向き_数値の一致を判定する()
        {
            var t = CoulombPrediction.Create(new CoulombSetting(3, 2, 25), 0);
            while (t.Change != PredictionChange.Charge1Flip) t = CoulombPrediction.Create(new CoulombSetting(3, 2, 25), new Random(t.GetHashCode()).Next());
            var actual = t.AfterResult.Magnitude; // 8.99e9 × 6e-18 / 0.0625 = 8.628e-7 N
            Assert.AreEqual(8.6280497148e-7, actual, 1e-16);
            Assert.AreEqual(Interaction.Attract, t.CorrectKind, "符号を変えたので引き合う");
            var good = t.Compare("1", Interaction.Attract, CoulombPrediction.NumericValue(86, -7));
            Assert.IsTrue(good.RatioCorrect && good.KindCorrect && good.NumericCorrect == true);
            var bad = t.Compare("1/4", Interaction.Repel, CoulombPrediction.NumericValue(91, -7));
            Assert.IsFalse(bad.RatioCorrect || bad.KindCorrect);
            Assert.AreEqual(false, bad.NumericCorrect, "9.1 は +5.5% で外れ");
            Assert.IsNull(t.Compare("1", Interaction.Attract, null).NumericCorrect);
        }

        [Test]
        public void 有効数字2桁に丸めた正しい値は必ず5パーセント以内()
        {
            var rng = new Random(7);
            for (var i = 0; i < 2000; i++)
            {
                var actual = System.Math.Pow(10, rng.NextDouble() * 8 - 10);
                var e = (int)System.Math.Floor(System.Math.Log10(actual));
                var m = (int)System.Math.Round(actual / System.Math.Pow(10, e) * 10, MidpointRounding.AwayFromZero);
                if (m == 100) { m = 10; e++; }
                Assert.IsTrue(CoulombPrediction.WithinTolerance(CoulombPrediction.NumericValue(m, e), actual), actual.ToString("R"));
            }
            Assert.Throws<ArgumentOutOfRangeException>(() => CoulombPrediction.NumericValue(9, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => CoulombPrediction.NumericValue(100, 0));
        }

        [Test]
        public void 予測の文と比較の文を作れる()
        {
            var l = CoulombLessonTests.NewLesson();
            var t = CoulombPrediction.Create(new CoulombSetting(2, -3, 10), 3);
            var prompt = l.Texts.Prompt(t);
            StringAssert.Contains("いま q1 = +2 nC、q2 = -3 nC、r = 10 cm。", prompt);
            var lines = l.Texts.Comparison(t.Compare(t.CorrectRatio, t.CorrectKind, null));
            Assert.AreEqual(4, lines.Count);
            StringAssert.Contains("計算 " + t.CorrectRatio + " 倍", lines[0]);
        }
    }

    public class CoulombExerciseTests
    {
        private static CoulombLesson L => CoulombLessonTests.NewLesson();

        [Test]
        public void 四種類あり_同じ種なら同じ問題()
        {
            var l = L;
            CollectionAssert.AreEqual(new[] { "ratio", "direction", "value", "reaction" }, l.ExerciseKinds.Select(k => k.Id).ToArray());
            foreach (var k in CoulombExercises.Kinds)
                Assert.AreEqual(l.CreateExercise(k, 42).Prompt, l.CreateExercise(k, 42).Prompt, k);
            Assert.Throws<ArgumentException>(() => l.CreateExercise("x", 1));
        }

        /// <summary>正解の選択肢は、出題した設定を Model Engine で計算し直した値と一致する（独立に確かめる）。</summary>
        [Test]
        public void どの種でも正解は計算と一致し_正解を選べば正解_ほかは不正解()
        {
            var l = L;
            for (var seed = 1; seed <= 150; seed++)
                foreach (var kind in CoulombExercises.Kinds)
                {
                    var e = l.CreateExercise(kind, seed);
                    var d = (CoulombExerciseData)e.Data;
                    Assert.IsTrue(d.Setting.IsValid);
                    string correct;
                    switch (kind)
                    {
                        case "ratio": correct = CoulombPrediction.MatchRatio(d.Change.After.Compute().Magnitude / d.Setting.Compute().Magnitude); break;
                        case "direction": correct = (d.Setting.Q1 > 0) == (d.Setting.Q2 > 0) ? "away" : "toward"; break;
                        case "value": correct = "correct"; Assert.AreEqual(CoulombTexts.Force(d.Result.Magnitude), e.Choices.Single(c => c.Id == "correct").Label); break;
                        default: correct = "same"; break;
                    }
                    Assert.AreEqual(4 + (kind == "ratio" ? 5 : kind == "direction" ? -2 : kind == "reaction" ? -1 : 0), e.Choices.Count, kind);
                    foreach (var c in e.Choices)
                        Assert.AreEqual(c.Id == correct, e.Grade(Answer.Single(c.Id)).Correct, kind + " seed " + seed + " " + c.Id);
                    Assert.IsFalse(e.Grade(Answer.Choices(new string[0])).Correct, "選ばずに答え合わせ");
                }
        }

        [Test]
        public void 大きさの問題_よくある間違いを選ぶと理由を言う()
        {
            var e = L.CreateExercise("value", 5);
            var g = e.Grade(Answer.Single("cm"));
            Assert.IsFalse(g.Correct);
            StringAssert.Contains("cm のまま", g.Details[0]);
            StringAssert.Contains("F = k|q1 q2|/r²", g.Details.Last());
            var d = (CoulombExerciseData)e.Data;
            var label = e.Choices.Single(c => c.Id == "cm").Label;
            Assert.AreEqual(CoulombTexts.Force(d.Result.Magnitude * 1e-4), label, "cm のままだと 1/10^4（r² が 10^4 倍）");
        }
    }
}
