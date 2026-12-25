using System;
using System.Linq;
using ILW.Assessment;
using ILW.Learning.Core;
using ILW.Lessons.Physics.Electrostatics;
using ILW.Models.Physics;
using ILW.Models.Physics.Display;
using ILW.Models.Physics.Electrostatics;
using NUnit.Framework;

namespace ILW.Tests.Pure.Learning
{
    /// <summary>電磁気学研究棟 1 階の実験 3「電場の重ね合わせと電気力線」。</summary>
    public class SuperpositionLessonTests
    {
        internal static SuperpositionLesson NewLesson()
        {
            var l = new SuperpositionLesson();
            l.Initialize(new LessonContext());
            l.Load(LessonTestData.Load(SuperpositionLesson.IdText));
            return l;
        }

        private static SuperpositionResult R(SuperpositionLesson l) => l.CurrentSnapshot.ResultAs<SuperpositionResult>();

        /// <summary>テストの中で独立に計算する合成電場（k Q (P − r) / |P − r|³ の和、SI）。</summary>
        private static Vec3 HandField(SuperpositionSetting s)
        {
            var k = 1 / (4 * System.Math.PI * 8.8541878188e-12);
            var p = new Vec3(s.PX / 100.0, s.PY / 100.0, 0);
            var sum = Vec3.Zero;
            foreach (var c in s.Charges.Where(c => c.Q != 0))
            {
                var d = p - new Vec3(c.X / 100.0, c.Y / 100.0, 0);
                sum += d * (k * c.Q * 1e-9 / System.Math.Pow(d.Length, 3));
            }
            return sum;
        }

        [Test]
        public void 初期状態は双極子_中点の奥10cmで手計算2542ニュートン毎クーロン右向き()
        {
            var l = NewLesson();
            var r = R(l);
            Assert.AreEqual(Presets.Dipole, r.Setting);
            Assert.AreEqual(2, r.Contributions.Count);
            // 各電荷から √2×10 cm：k × 4e-9 / 0.02 = 1797.5103572 N/C、45° ずつ傾いて y が打ち消し合う → √2 × 1797.51 = 2542.0635257
            foreach (var c in r.Contributions) Assert.AreEqual(1797.5103572, c.Field.Length, 1e-6);
            Assert.AreEqual(2542.0635257, r.NetField.Length, 1e-6);
            Assert.AreEqual(0, r.NetField.Y, 1e-9);
            Assert.AreEqual(Compass.East, r.NetDirection);
            StringAssert.Contains("2.54 kN/C（向き：→ 右）", l.Explain().Single(e => e.Key == "result").Body);
            Assert.AreEqual(3, l.CurrentSnapshot.Steps.Count);
        }

        [Test]
        public void 合成電場は各項のベクトルの和と手計算の両方に一致する()
        {
            var settings = Presets.All.Select(p => p.setting).Concat(new[]
            {
                new SuperpositionSetting(new BoardCharge(7, -23, 11), new BoardCharge(-3, 4, -15), new BoardCharge(10, 25, 2), -17, 19),
                new SuperpositionSetting(new BoardCharge(-1, 0, 0), new BoardCharge(0, 0, 0), new BoardCharge(-9, 5, 5), 30, -20),
            });
            foreach (var s in settings)
            {
                var r = s.Compute();
                var sum = r.Contributions.Aggregate(Vec3.Zero, (a, c) => a + c.Field);
                var hand = HandField(s);
                Assert.AreEqual(0, (r.NetField - sum).Length, 1e-9 * r.SumOfMagnitudes, s.ToString());
                Assert.AreEqual(0, (r.NetField - hand).Length, 1e-9 * r.SumOfMagnitudes, s.ToString());
            }
        }

        [Test]
        public void 同符号で等しい電荷の真ん中は打ち消し合って0()
        {
            var s = new SuperpositionSetting(new BoardCharge(4, -10, 0), new BoardCharge(4, 10, 0), new BoardCharge(0, 0, 0), 0, 0);
            var r = s.Compute();
            Assert.AreEqual(Compass.Zero, r.NetDirection);
            Assert.Greater(r.SumOfMagnitudes, 7000, "各項は 0 ではない（k×4e-9/0.01 = 3595 N/C ずつ）");
            var l = NewLesson();
            Assert.IsTrue(l.TrySet(s).Accepted);
            StringAssert.Contains("打ち消し合い", l.Explain().Single(e => e.Key == "result").Body);
        }

        [Test]
        public void 方位は15度以内ならその方位_外れたら決めない()
        {
            Assert.AreEqual(Compass.East, CompassDirection.Of(new Vec3(1, 0, 0), 1));
            Assert.AreEqual(Compass.NorthEast, CompassDirection.Of(new Vec3(1, 1.05, 0), 1));
            Assert.AreEqual(Compass.West, CompassDirection.Of(new Vec3(-1, 0.2, 0), 1), "11°ずれ");
            Assert.IsNull(CompassDirection.Of(new Vec3(1, 0.41, 0), 1), "22°：どちらにもはっきりしない");
            Assert.AreEqual(Compass.SouthEast, CompassDirection.Of(new Vec3(1, -1, 0), 1));
            Assert.AreEqual(Compass.South, CompassDirection.Of(new Vec3(0, -3, 0), 1));
            Assert.AreEqual(Compass.Zero, CompassDirection.Of(new Vec3(1e-12, 0, 0), 2000));
        }

        [Test]
        public void 重なる電荷_電荷の上のP_電荷なし_範囲外は理由つきで拒否()
        {
            var l = NewLesson();
            var v = l.CurrentSnapshot.Version;
            void Reject(string id, int x, string reason)
            {
                var res = l.TrySetParameter(id, ParameterValue.Integer(x));
                Assert.IsFalse(res.Accepted, id + "=" + x);
                StringAssert.Contains(reason, res.Reason);
            }
            Reject("xb", -10, "同じ点");
            Assert.IsTrue(l.TrySetParameter("py", ParameterValue.Integer(0)).Accepted);
            Reject("px", -10, "電荷 A と同じ点");
            Reject("qa", 11, "範囲外");
            Reject("ya", 16, "範囲外");
            Reject("px", 31, "盤の中");
            Assert.IsTrue(l.TrySetParameter("qa", ParameterValue.Integer(0)).Accepted);
            Reject("qb", 0, "1 つ以上");
            Assert.AreEqual(v + 2, l.CurrentSnapshot.Version, "拒否は状態を変えない");
        }

        [Test]
        public void 電荷どうしの距離が2cm未満は理由つきで拒否しちょうど2cmと点Pの1cmは許す()
        {
            var none = new BoardCharge(0, 0, 0);
            var l = NewLesson();
            var before = R(l).Setting;
            var v = l.CurrentSnapshot.Version;

            // 1 cm（横）・√2 cm（斜め）は 2 cm 未満なので拒否
            foreach (var near in new[]
                     {
                         new SuperpositionSetting(new BoardCharge(4, 0, 0), new BoardCharge(-4, 1, 0), none, 10, 0),
                         new SuperpositionSetting(new BoardCharge(4, 0, 0), new BoardCharge(-4, 0, -1), none, 10, 0),
                         new SuperpositionSetting(new BoardCharge(4, 0, 0), new BoardCharge(-4, 1, 1), none, 10, 0),
                     })
            {
                Assert.IsFalse(near.IsValid, near.ToString());
                StringAssert.Contains("2 cm", near.Problem);
                var setRes = l.TrySet(near);
                Assert.IsFalse(setRes.Accepted, near.ToString());
                StringAssert.Contains("2 cm", setRes.Reason);
                var restoreRes = l.Restore(SuperpositionLesson.ValuesOf(near).ToDictionary(kv => kv.Key, kv => ParameterValue.Integer(kv.Value)));
                Assert.IsFalse(restoreRes.Accepted, "保存状態の復元でも拒否：" + near);
                StringAssert.Contains("2 cm", restoreRes.Reason);
            }
            Assert.AreEqual(v, l.CurrentSnapshot.Version, "拒否は状態を変えない");
            Assert.AreEqual(before, R(l).Setting);

            // ちょうど 2 cm は許可（保存状態の復元も通る）
            var exact2 = new SuperpositionSetting(new BoardCharge(4, 0, 0), new BoardCharge(-4, 2, 0), none, 10, 0);
            Assert.IsTrue(exact2.IsValid);
            Assert.IsTrue(l.TrySet(exact2).Accepted);
            Assert.IsTrue(NewLesson().Restore(l.CurrentSnapshot.Parameters).Accepted);
            Assert.IsTrue(new SuperpositionSetting(new BoardCharge(4, 0, 0), new BoardCharge(-4, 0, 2), none, 10, 0).IsValid);

            // 置いていない電荷（Q = 0）は近くに座標があっても問題ない
            Assert.IsTrue(new SuperpositionSetting(new BoardCharge(4, 0, 0), new BoardCharge(0, 1, 0), none, 10, 0).IsValid);

            // 点 P は 1 cm 離れていれば許可（同じ点だけ拒否）
            var nearP = new SuperpositionSetting(new BoardCharge(4, 0, 0), none, none, 1, 0);
            Assert.IsTrue(nearP.IsValid);
            Assert.IsTrue(l.TrySet(nearP).Accepted);
            var sameP = new SuperpositionSetting(new BoardCharge(4, 0, 0), none, none, 0, 0);
            Assert.IsFalse(sameP.IsValid);
            StringAssert.Contains("同じ点", sameP.Problem);

            // プリセット・予測・確認問題はすべて有効
            foreach (var (_, preset) in Presets.All) Assert.IsTrue(preset.IsValid, preset.ToString());
        }

        [Test]
        public void 保存した状態に戻せる_壊れた状態は拒否()
        {
            var l = NewLesson();
            Assert.IsTrue(l.TrySet(Presets.Three).Accepted);
            var saved = l.CurrentSnapshot.Parameters;
            var l2 = NewLesson();
            Assert.IsTrue(l2.Restore(saved).Accepted);
            Assert.AreEqual(Presets.Three, R(l2).Setting);
            var broken = saved.ToDictionary(kv => kv.Key, kv => kv.Value);
            broken["xb"] = broken["xa"];
            broken["yb"] = broken["ya"];
            Assert.IsFalse(l2.Restore(broken).Accepted);
            Assert.AreEqual(Presets.Three, R(l2).Setting);
        }

        [Test]
        public void 双極子の電気力線は正から出て負に入るか盤の外へ出る()
        {
            var r = Presets.Dipole.Compute();
            var lines = r.Lines;
            Assert.AreEqual(8, lines.Count(x => x.StartCharge == 0), "+4 nC から 0.5 nC あたり 1 本");
            Assert.IsTrue(lines.All(x => x.End == FieldLineEnd.OnCharge || x.End == FieldLineEnd.LeftBounds), "途中で止まらない");
            Assert.IsTrue(lines.Where(x => x.End == FieldLineEnd.OnCharge).All(x => x.EndCharge == 1), "入るのは負の電荷 B");
            Assert.Greater(lines.Count(x => x.End == FieldLineEnd.OnCharge), 0);
            // 線の上のどの点でも、進む向きが電場の向き（正の電荷から出た線）
            foreach (var line in lines.Where(x => x.StartCharge == 0))
                for (var i = 5; i + 1 < line.Points.Count; i += 10)
                {
                    var step = line.Points[i + 1] - line.Points[i];
                    Electrostatics.TryField(r.PlacedCharges, line.Points[i], out var e);
                    Assert.Greater(Vec3.Dot(step, e), 0);
                }
        }

        [Test]
        public void 予測の候補はどれも向きがはっきりし_正解は手計算の向き()
        {
            foreach (var (_, s) in Presets.All)
            {
                var c = SuperpositionPrediction.Candidates(s);
                Assert.Greater(c.Count, 10, s.ToString());
                foreach (var after in c)
                {
                    var hand = HandField(after);
                    var task = new SuperpositionPredictionTask(s, after);
                    Assert.AreEqual(CompassDirection.Of(hand, after.Compute().SumOfMagnitudes), task.CorrectDirection, after.ToString());
                    Assert.AreEqual(0, after.PX % 5);
                }
            }
            Assert.IsTrue(SuperpositionPrediction.Candidates(Presets.SameSign).Any(t => t.PX == 0 && t.PY == 0), "同符号の真ん中（0）も候補に入る");
        }

        [Test]
        public void 予測の文と比較の文を作れる()
        {
            var l = NewLesson();
            var task = new SuperpositionPredictionTask(Presets.Dipole, Presets.Dipole.WithPoint(0, -10));
            StringAssert.Contains("P を (0, -10) cm に置くと", l.Texts.Prompt(task));
            var lines = l.Texts.Comparison(task, Compass.West);
            Assert.AreEqual("向き：予測「← 左」 → 計算「→ 右」", lines[0]);
            StringAssert.Contains("A：1.80 kN/C ↘ 右手前", lines[1]);
            Assert.IsFalse(task.IsCorrect(Compass.West));
            Assert.IsTrue(task.IsCorrect(Compass.East));
        }

        [Test]
        public void 確認問題_正解は手計算と一致し_正解だけが正解()
        {
            var l = NewLesson();
            CollectionAssert.AreEqual(new[] { "direction", "value" }, l.ExerciseKinds.Select(k => k.Id).ToArray());
            for (var seed = 1; seed <= 120; seed++)
                foreach (var kind in SuperpositionExercises.Kinds)
                {
                    var e = l.CreateExercise(kind, seed);
                    Assert.AreEqual(e.Prompt, l.CreateExercise(kind, seed).Prompt, "同じ種なら同じ問題");
                    var d = (SuperpositionExerciseData)e.Data;
                    var hand = HandField(d.Setting);
                    string correct;
                    if (kind == "direction")
                    {
                        correct = CompassDirection.Id(CompassDirection.Of(hand, d.Result.SumOfMagnitudes).Value);
                        Assert.AreEqual(9, e.Choices.Count);
                    }
                    else
                    {
                        correct = "correct";
                        Assert.AreEqual(FieldTexts.Field(hand.Length), e.Choices.Single(c => c.Id == "correct").Label);
                        Assert.AreEqual(0, d.Setting.PX);
                        Assert.AreEqual(-d.Setting.Charges[0].X, d.Setting.Charges[1].X, "P は 2 つの電荷の真ん中");
                        Assert.GreaterOrEqual(e.Choices.Count, 2);
                    }
                    foreach (var c in e.Choices)
                        Assert.AreEqual(c.Id == correct, e.Grade(Answer.Single(c.Id)).Correct, kind + " seed " + seed + " " + c.Id);
                }
            Assert.Throws<ArgumentException>(() => l.CreateExercise("x", 1));
        }

        [Test]
        public void 大きさの問題_向きを考えずに足すと理由を言う()
        {
            var l = NewLesson();
            for (var seed = 1; seed <= 200; seed++)
            {
                var e = l.CreateExercise("value", seed);
                if (e.Choices.All(c => c.Id != "add")) continue; // 足すのが正解（逆符号）のときは「足す」が正解と同じなので出ない
                var g = e.Grade(Answer.Single("add"));
                Assert.IsFalse(g.Correct);
                StringAssert.Contains("向きを考えていない", g.Details[0]);
                var d = (SuperpositionExerciseData)e.Data;
                Assert.Greater(d.Setting.Charges[0].Q * d.Setting.Charges[1].Q, 0, "足すのが間違いになるのは同符号のとき");
                return;
            }
            Assert.Fail("同符号の問題が出なかった");
        }
    }
}
