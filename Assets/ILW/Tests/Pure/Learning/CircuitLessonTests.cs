using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Assessment;
using ILW.Learning.Core;
using ILW.Lessons.Eng.Circuit;
using ILW.Models.Eng.Circuits;
using NUnit.Framework;

namespace ILW.Tests.Pure.Learning
{
    /// <summary>教材「直流回路」：例の回路（手計算）・解説・操作と拒否・復元。</summary>
    public class CircuitLessonTests
    {
        internal static CircuitLesson NewLesson()
        {
            var l = new CircuitLesson();
            l.Initialize(new LessonContext());
            l.Load(LessonTestData.Load(CircuitLesson.IdText));
            return l;
        }

        private static CircuitResult R(CircuitLesson l) => l.CurrentSnapshot.ResultAs<CircuitResult>();
        private static string Body(CircuitLesson l, string key) => l.Explain().Single(e => e.Key == key).Body;
        private static Rational I(CircuitLesson l, string name) => R(l).Solution.Current(R(l).Circuit[name]);
        private static void Set(CircuitLesson l, string id, ParameterValue v) => Assert.IsTrue(l.TrySetParameter(id, v).Accepted, id);

        [Test]
        public void 初期状態は直並列_12Vに2Ωと3Ω並列6Ω()
        {
            var l = NewLesson();
            Assert.AreEqual(CircuitPresets.Mixed, R(l).Preset.Id);
            Assert.AreEqual((Rational)3, I(l, "R1"));
            Assert.AreEqual((Rational)2, I(l, "R2"));
            Assert.AreEqual((Rational)1, I(l, "R3"));
            StringAssert.Contains("R1：V = RI → 6 V = 2 Ω × 3 A", Body(l, "element.R1"));
            StringAssert.Contains("R1 が使う電力：P = VI = 6 × 3 = 18 W", Body(l, "element.R1"));
            StringAssert.Contains("節点 B（電位 6 V）：入る 3 A（R1） ＝ 出る 2 A（R2） ＋ 1 A（R3）", Body(l, "node.B"));
            StringAssert.Contains("輪 E1→R1→R2：＋12（E1） −6（R1） −6（R2） ＝ 0", Body(l, "loops"));
            StringAssert.Contains("電源が出す電力 36 W ＝ 抵抗が使う電力の和 36 W（R1 18 ＋ R2 12 ＋ R3 6）", Body(l, "power"));
            var steps = l.CurrentSnapshot.Steps;
            Assert.AreEqual(3, steps.Count);
            Assert.AreEqual("R2（3 Ω）と R3（6 Ω）は並列：1 / (1/3 + 1/6) = 2 Ω（R23）", steps[0].Detail);
            Assert.AreEqual("R1（2 Ω）と R23（2 Ω）は直列：2 + 2 = 4 Ω（R123）", steps[1].Detail);
            StringAssert.Contains("合成抵抗は 4 Ω。電源の電流は I = E / R = 12 / 4 = 3 A", steps[2].Detail);
        }

        [Test]
        public void ほかの例の回路_手計算()
        {
            var l = NewLesson();
            Set(l, CircuitLesson.PresetParameter, ParameterValue.Choice(CircuitPresets.Series));
            Assert.AreEqual((Rational)2, I(l, "R2"));
            Assert.AreEqual((Rational)6, R(l).Solution.Voltage(R(l).Circuit["R3"]), "分圧：1:2:3 で 2・4・6 V");

            Set(l, CircuitLesson.PresetParameter, ParameterValue.Choice(CircuitPresets.Parallel));
            CollectionAssert.AreEqual(new Rational[] { 6, 4, 2 }, new[] { "R1", "R2", "R3" }.Select(n => I(l, n)), "分流：2・3・6 Ω の逆比");
            Assert.AreEqual((Rational)12, I(l, "E1"));
            Set(l, CircuitLesson.SwitchParameter, ParameterValue.Choice(CircuitLesson.Open));
            Assert.AreEqual((Rational)10, I(l, "E1"), "R3 の枝が切れて 6 + 4");
            StringAssert.Contains("スイッチが開いている", Body(l, "element.R3"));

            Set(l, CircuitLesson.PresetParameter, ParameterValue.Choice(CircuitPresets.Bridge));
            Assert.AreEqual(Rational.Zero, I(l, "R5"));
            StringAssert.Contains("R1 × R4 = 4、R2 × R3 = 4 で等しいので釣り合い", Body(l, "bridge"));
            Assert.IsFalse(R(l).Reduction.Reduced);
            Set(l, CircuitLesson.SwitchParameter, ParameterValue.Choice(CircuitLesson.Open));
            Assert.AreEqual((Rational)2, R(l).Reduction.Equivalent, "(1+2) ∥ (2+4) = 2");
            Assert.AreEqual((Rational)6, I(l, "E1"));

            Set(l, CircuitLesson.PresetParameter, ParameterValue.Choice(CircuitPresets.TwoSources));
            Assert.AreEqual(new Rational(15, 4), R(l).Solution.Potentials[3]);
            StringAssert.Contains("節点 M（電位 15/4（≈ 3.75） V）", Body(l, "node.M"));
            StringAssert.Contains("電源が 2 個", l.CurrentSnapshot.Steps.Last().Detail);
        }

        [Test]
        public void 電源を押し返すと受け取る向きと説明する()
        {
            var l = NewLesson();
            Set(l, CircuitLesson.PresetParameter, ParameterValue.Choice(CircuitPresets.TwoSources));
            Set(l, "e1", ParameterValue.Integer(24));
            Set(l, "e2", ParameterValue.Integer(1));
            Assert.IsTrue(I(l, "E2") < Rational.Zero, "E2 に電流が逆向きに流れ込む");
            StringAssert.Contains("逆向き", Body(l, "element.E2"));
        }

        [Test]
        public void 全ての例_いろいろな値で_文に名前が残らず数は計算と一致する()
        {
            var rng = new Random(5);
            var l = NewLesson();
            for (var i = 0; i < 200; i++)
            {
                Set(l, CircuitLesson.PresetParameter, ParameterValue.Choice(CircuitPresets.AllChoices[i % CircuitPresets.AllChoices.Count]));
                foreach (var p in CircuitLesson.VoltageParameters) Set(l, p, ParameterValue.Integer(rng.Next(1, 25)));
                foreach (var p in CircuitLesson.ResistanceParameters) Set(l, p, ParameterValue.Integer(rng.Next(1, 100)));
                if (R(l).Preset.Switched != null && rng.Next(2) == 0) Set(l, CircuitLesson.SwitchParameter, ParameterValue.Choice(CircuitLesson.Open));
                var r = R(l);
                Assert.IsTrue(r.Solution.Solved);
                foreach (var e in l.Explain()) StringAssert.DoesNotContain("{", e.Body, e.Key);
                foreach (var s in l.CurrentSnapshot.Steps) StringAssert.DoesNotContain("{", s.Detail);
                foreach (var e in r.Circuit.Resistors)
                {
                    var current = r.Solution.Current(e).Abs();
                    if (current.IsZero) continue;
                    StringAssert.Contains(e.Value + " Ω × ", Body(l, "element." + e.Name));
                }
                // 導線の電流：端子から入る電流の累積和なので、最後の端子の分を足すと 0
                foreach (var kv in r.Wires)
                {
                    var terms = r.TerminalsOf(kv.Key);
                    if (terms.Count < 2) continue;
                    var lastName = terms[terms.Count - 1];
                    var last = r.Contains(lastName) ? WireCurrents.IntoNode(r.Solution, r.Circuit[lastName], kv.Key) : Rational.Zero;
                    Assert.AreEqual(Rational.Zero, kv.Value[kv.Value.Count - 1] + last);
                }
            }
        }

        [Test]
        public void おかしな値は理由付きで拒否し状態を変えない()
        {
            var cases = new List<(string, string, ParameterValue, string)>
            {
                ("0 Ω", "r1", ParameterValue.Integer(0), "0 Ω 以下"),
                ("100 Ω", "r2", ParameterValue.Integer(100), "範囲外"),
                ("25 V", "e1", ParameterValue.Integer(25), "範囲外"),
                ("知らない例", CircuitLesson.PresetParameter, ParameterValue.Choice("x"), "選択肢"),
                ("スイッチの無い回路", CircuitLesson.SwitchParameter, ParameterValue.Choice(CircuitLesson.Open), "スイッチが無い"),
                ("知らないパラメータ", "r9", ParameterValue.Integer(1), "無い"),
            };
            foreach (var (name, id, v, reason) in cases)
            {
                var l = NewLesson(); // 直並列（スイッチなし）
                var before = l.CurrentSnapshot;
                var r = l.TrySetParameter(id, v);
                Assert.IsFalse(r.Accepted, name);
                StringAssert.Contains(reason, r.Reason, name);
                Assert.AreSame(before, l.CurrentSnapshot, name);
            }
        }

        [Test]
        public void 保存したパラメータから同じ状態に戻る()
        {
            var src = NewLesson();
            Set(src, CircuitLesson.PresetParameter, ParameterValue.Choice(CircuitPresets.Bridge));
            Set(src, "r5", ParameterValue.Integer(7));
            Set(src, CircuitLesson.SwitchParameter, ParameterValue.Choice(CircuitLesson.Open));
            var t = NewLesson();
            Assert.IsTrue(t.Restore(src.CurrentSnapshot.Parameters).Accepted);
            foreach (var kv in src.CurrentSnapshot.Parameters) Assert.AreEqual(kv.Value, t.CurrentSnapshot.Parameters[kv.Key], kv.Key);
            var bad = src.CurrentSnapshot.Parameters.ToDictionary(kv => kv.Key, kv => kv.Value);
            bad["r1"] = ParameterValue.Integer(0);
            var l = NewLesson();
            var before = l.CurrentSnapshot;
            Assert.IsFalse(l.Restore(bad).Accepted);
            Assert.AreSame(before, l.CurrentSnapshot);
        }
    }

    /// <summary>
    /// 「直流回路」の練習問題。正解は、教材が使う節点解析・直並列のまとめとは別に、
    /// 回路の形ごとの公式（直列の和・並列の逆数の和・分圧）でこのテストの中で計算して確かめる。
    /// </summary>
    public class CircuitExerciseTests
    {
        private const int Seeds = 300;

        private static CircuitExerciseData Data(IExercise e) => (CircuitExerciseData)e.Data;

        /// <summary>回路の形ごとの公式で、合成抵抗・各抵抗の電流と電圧を求める。</summary>
        private static (Rational req, Dictionary<string, Rational> current, Dictionary<string, Rational> voltage) ByFormula(CircuitExerciseData d)
        {
            var v = d.Result.Values;
            Rational E = v["e1"], r1 = v["r1"], r2 = v["r2"], r3 = v["r3"];
            var cur = new Dictionary<string, Rational>();
            var vol = new Dictionary<string, Rational>();
            Rational req;
            switch (d.Result.Preset.Id)
            {
                case CircuitPresets.Series:
                    req = r1 + r2 + r3;
                    foreach (var (n, r) in new[] { ("R1", r1), ("R2", r2), ("R3", r3) }) { cur[n] = E / req; vol[n] = r * E / req; }
                    break;
                case CircuitPresets.Parallel:
                    req = (r1.Inverse() + r2.Inverse() + r3.Inverse()).Inverse();
                    foreach (var (n, r) in new[] { ("R1", r1), ("R2", r2), ("R3", r3) }) { cur[n] = E / r; vol[n] = E; }
                    break;
                default:
                    var r23 = r2 * r3 / (r2 + r3);
                    req = r1 + r23;
                    var i1 = E / req;
                    var vp = E - i1 * r1;
                    cur["R1"] = i1; vol["R1"] = i1 * r1;
                    cur["R2"] = vp / r2; vol["R2"] = vp;
                    cur["R3"] = vp / r3; vol["R3"] = vp;
                    break;
            }
            cur["E1"] = E / req;
            return (req, cur, vol);
        }

        private static IExercise Make(string kind, int seed) => CircuitLessonTests.NewLesson().CreateExercise(kind, seed);

        private static string Key(CircuitExerciseData d) =>
            d.Result.Preset.Id + string.Join(",", d.Result.Values.OrderBy(kv => kv.Key).Select(kv => kv.Key + kv.Value)) + d.Asked + d.AskVoltage + d.Node;

        [Test]
        public void 種類は3つ_同じ種なら同じ問題_問題はばらつく()
        {
            var l = CircuitLessonTests.NewLesson();
            CollectionAssert.AreEqual(CircuitExercises.Kinds, l.ExerciseKinds.Select(k => k.Id));
            foreach (var kind in CircuitExercises.Kinds)
            {
                var seen = new HashSet<string>();
                for (var seed = 0; seed < 200; seed++)
                {
                    var a = l.CreateExercise(kind, seed);
                    Assert.AreEqual(Key(Data(a)), Key(Data(l.CreateExercise(kind, seed))));
                    Assert.AreEqual(AnswerFormat.Integer, a.Format);
                    StringAssert.DoesNotContain("{", a.Prompt);
                    seen.Add(Key(Data(a)));
                }
                Assert.Greater(seen.Count, 160, kind + "：問題がほとんど重複しない");
            }
        }

        [Test]
        public void 合成抵抗_正解は公式と一致する整数で_1つ違えば不正解()
        {
            var shapes = new HashSet<string>();
            for (var seed = 0; seed < Seeds; seed++)
            {
                var e = Make(CircuitExercises.Equivalent, seed);
                var d = Data(e);
                shapes.Add(d.Result.Preset.Id);
                var req = ByFormula(d).req;
                Assert.IsTrue(req.IsInteger && req > Rational.Zero && req <= CircuitExercises.MaxAnswer, "seed=" + seed + " " + req);
                Assert.IsTrue(e.Grade(Answer.Integer(req.ToInt())).Correct, "seed=" + seed);
                Assert.IsFalse(e.Grade(Answer.Integer(req.ToInt() + 1)).Correct);
                Assert.IsFalse(e.Grade(Answer.Integer(null)).Correct);
            }
            Assert.AreEqual(3, shapes.Count, "直列・並列・直並列のどれも出る");
        }

        [Test]
        public void 合成抵抗_並列まで足した間違いには理由を言う()
        {
            for (var seed = 0; seed < Seeds; seed++)
            {
                var e = Make(CircuitExercises.Equivalent, seed);
                var d = Data(e);
                if (d.Result.Preset.Id == CircuitPresets.Series) continue;
                var sum = d.Result.Circuit.Resistors.Aggregate(Rational.Zero, (a, x) => a + x.Value);
                if (sum > CircuitExercises.MaxAnswer || sum == ByFormula(d).req) continue;
                var g = e.Grade(Answer.Integer(sum.ToInt()));
                Assert.IsFalse(g.Correct);
                StringAssert.Contains("並列の抵抗まで足している", g.Details[0]);
                return;
            }
            Assert.Fail("並列を含む問題が見つからなかった");
        }

        [Test]
        public void 電流電圧_正解は公式と一致する整数()
        {
            var voltage = 0;
            for (var seed = 0; seed < Seeds; seed++)
            {
                var e = Make(CircuitExercises.ElementValue, seed);
                var d = Data(e);
                var (_, cur, vol) = ByFormula(d);
                var truth = d.AskVoltage ? vol[d.Asked] : cur[d.Asked];
                if (d.AskVoltage) voltage++;
                Assert.IsTrue(truth.IsInteger && truth > Rational.Zero, "seed=" + seed);
                StringAssert.Contains(d.AskVoltage ? "電圧" : "電流", e.Prompt);
                Assert.IsTrue(e.Grade(Answer.Integer(truth.ToInt())).Correct, "seed=" + seed);
                var wrong = e.Grade(Answer.Integer(truth.ToInt() + 1));
                Assert.IsFalse(wrong.Correct);
                Assert.IsNotEmpty(wrong.Details);
            }
            Assert.That(voltage, Is.InRange(Seeds / 4, Seeds * 3 / 4), "電流と電圧の両方を聞く");
        }

        [Test]
        public void 電流則の空欄_正解は公式と一致し_節点の出入りが釣り合う()
        {
            for (var seed = 0; seed < Seeds; seed++)
            {
                var e = Make(CircuitExercises.Kcl, seed);
                var d = Data(e);
                Assert.GreaterOrEqual(d.Node, 0);
                var (_, cur, _) = ByFormula(d);
                var truth = cur[d.Asked];
                Assert.IsTrue(truth.IsInteger, "seed=" + seed);
                Assert.IsTrue(e.Grade(Answer.Integer(truth.ToInt())).Correct, "seed=" + seed + " " + d.Asked);
                var g = e.Grade(Answer.Integer(truth.ToInt() + 2));
                Assert.IsFalse(g.Correct);
                StringAssert.Contains("入る", g.Details[0], "電流則の式を見せる");
            }
        }
    }
}
