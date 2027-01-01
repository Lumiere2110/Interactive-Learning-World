using System;
using System.Linq;
using ILW.Learning.Core;
using ILW.Lessons.Math.Sets;
using ILW.Models.Math.Sets;
using NUnit.Framework;

namespace ILW.Tests.Pure.Learning
{
    public class BinaryRelationLessonTests
    {
        private const string Size = BinaryRelationLesson.SizeParameter;
        private const string Preset = BinaryRelationLesson.PresetParameter;
        private const string Rel = BinaryRelationLesson.RelationParameter;

        private static BinaryRelationLesson NewLesson()
        {
            var l = new BinaryRelationLesson();
            l.Initialize(new LessonContext());
            l.Load(LessonTestData.Load(BinaryRelationLesson.IdText));
            return l;
        }

        private static BinaryRelationResult Result(BinaryRelationLesson l) => l.CurrentSnapshot.ResultAs<BinaryRelationResult>();
        private static OrderedPair P(int a, int b) => new OrderedPair(a, b);

        // ---- 初期状態 ----

        [Test]
        public void 初期状態は1から4の上の小なりイコール()
        {
            var l = NewLesson();
            var s = l.CurrentSnapshot;
            Assert.AreEqual(4, s.Parameters[Size].AsInteger);
            Assert.AreEqual(RelationPresets.LessOrEqual, s.Parameters[Preset].AsChoice);
            var r = Result(l);
            CollectionAssert.AreEqual(new[] { "1", "2", "3", "4" }, r.Set.Labels);
            Assert.AreEqual(10, r.Relation.Count, "≤ on {1..4} は 4+3+2+1 = 10 対");
            Assert.IsTrue(r.PartialOrder.IsPartialOrder);
            Assert.IsFalse(r.Equivalence.IsEquivalence);
        }

        // ---- 計算結果は Model Engine と同じ（教材が独自に計算し直していない）----

        [Test]
        public void 結果はModelEngineで直接計算した値と一致する()
        {
            var l = NewLesson();
            foreach (var preset in RelationPresets.AllChoices.Where(c => c != RelationPresets.Custom))
                for (var n = BinaryRelationLesson.MinSize; n <= BinaryRelationLesson.MaxSize; n++)
                {
                    Assert.IsTrue(l.TrySetParameter(Preset, ParameterValue.Choice(preset)).Accepted);
                    Assert.IsTrue(l.TrySetParameter(Size, ParameterValue.Integer(n)).Accepted);
                    var r = Result(l);
                    var expected = RelationPresets.Build(preset, RelationPresets.NumberSet(n));
                    Assert.AreEqual(expected, r.Relation, preset + " n=" + n);
                    CollectionAssert.AreEqual(RelationProperties.CheckAll(expected).Select(c => c.Holds), r.Properties.Select(c => c.Holds));
                    Assert.AreEqual(RelationClosures.Transitive(expected), r.TransitiveClosure);
                    Assert.AreEqual(EquivalenceAnalysis.Analyze(expected).Classes, r.Equivalence.Classes);
                    // 行列パラメータと関係が一致する（表示が読む値の整合）
                    var m = l.CurrentSnapshot.Parameters[Rel];
                    Assert.AreEqual(n, m.MatrixSize);
                    for (var a = 0; a < n; a++)
                        for (var b = 0; b < n; b++)
                            Assert.AreEqual(expected.Contains(a, b), m.Cell(a, b));
                }
        }

        [Test]
        public void プリセットは手計算と一致する()
        {
            var l = NewLesson();
            l.TrySetParameter(Size, ParameterValue.Integer(6));

            l.TrySetParameter(Preset, ParameterValue.Choice(RelationPresets.Divides));
            var d = Result(l);
            // 1..6 の整除：1は6個、2は{2,4,6}、3は{3,6}、4,5,6は自分だけ → 6+3+2+1+1+1 = 14
            Assert.AreEqual(14, d.Relation.Count);
            CollectionAssert.AreEqual(new[] { P(0, 1), P(0, 2), P(0, 4), P(1, 3), P(1, 5), P(2, 5) }, d.PartialOrder.CoverRelation.Pairs);

            l.TrySetParameter(Preset, ParameterValue.Choice(RelationPresets.Mod3));
            var m = Result(l);
            Assert.IsTrue(m.Equivalence.IsEquivalence);
            CollectionAssert.AreEqual(new[] { "{1, 4}", "{2, 5}", "{3, 6}" }, m.Equivalence.Classes.Select(c => c.ToString()));

            l.TrySetParameter(Preset, ParameterValue.Choice(RelationPresets.Mod2));
            CollectionAssert.AreEqual(new[] { "{1, 3, 5}", "{2, 4, 6}" }, Result(l).Equivalence.Classes.Select(c => c.ToString()));
        }

        // ---- 行列の編集 ----

        [Test]
        public void 行列を変えるとcustomになり結果が更新される()
        {
            var l = NewLesson();
            var before = l.CurrentSnapshot;
            var cells = before.Parameters[Rel].ToMatrix();
            cells[0, 0] = false; // (1,1) を外す → 反射律が崩れる
            Assert.IsTrue(l.TrySetParameter(Rel, ParameterValue.Matrix(cells)).Accepted);

            var after = l.CurrentSnapshot;
            Assert.AreEqual(RelationPresets.Custom, after.Parameters[Preset].AsChoice);
            Assert.Greater(after.Version, before.Version);
            var refl = Result(l).Properties.Single(p => p.Property == RelationProperty.Reflexive);
            Assert.IsFalse(refl.Holds);
            CollectionAssert.AreEqual(new[] { P(0, 0) }, refl.Counterexample.Missing);
            Assert.IsTrue(before.Parameters[Rel].Cell(0, 0), "前のスナップショットは変わらない（不変）");
        }

        [Test]
        public void 渡した配列を後から書き換えても教材に影響しない()
        {
            var l = NewLesson();
            var cells = new bool[4, 4];
            var value = ParameterValue.Matrix(cells);
            cells[1, 2] = true;
            l.TrySetParameter(Rel, value);
            Assert.AreEqual(0, Result(l).Relation.Count);
            l.CurrentSnapshot.Parameters[Rel].ToMatrix()[0, 0] = true;
            Assert.AreEqual(0, Result(l).Relation.Count);
        }

        [Test]
        public void customのまま要素数を変えると範囲内の対だけ残る()
        {
            var l = NewLesson();
            var cells = new bool[4, 4];
            cells[0, 1] = true; cells[3, 0] = true; cells[2, 2] = true;
            l.TrySetParameter(Rel, ParameterValue.Matrix(cells));

            l.TrySetParameter(Size, ParameterValue.Integer(3));
            CollectionAssert.AreEqual(new[] { P(0, 1), P(2, 2) }, Result(l).Relation.Pairs, "(4,1) は範囲外になり消える");
            l.TrySetParameter(Size, ParameterValue.Integer(5));
            CollectionAssert.AreEqual(new[] { P(0, 1), P(2, 2) }, Result(l).Relation.Pairs, "広げても消えた対は戻らない");
            Assert.AreEqual(RelationPresets.Custom, l.CurrentSnapshot.Parameters[Preset].AsChoice);
        }

        [Test]
        public void customを選んでも関係は変わらない()
        {
            var l = NewLesson();
            var before = Result(l).Relation;
            Assert.IsTrue(l.TrySetParameter(Preset, ParameterValue.Choice(RelationPresets.Custom)).Accepted);
            Assert.AreEqual(before, Result(l).Relation);
        }

        // ---- 不正な入力（拒否し、状態もスナップショットも変えない）----

        [Test]
        public void 不正な入力は理由付きで拒否し状態を変えない()
        {
            var l = NewLesson();
            var before = l.CurrentSnapshot;
            var bad = new (string id, ParameterValue v, string reason)[]
            {
                (Size, ParameterValue.Integer(0), "範囲"),
                (Size, ParameterValue.Integer(9), "範囲"),
                (Size, ParameterValue.Integer(-3), "範囲"),
                (Size, ParameterValue.Choice("4"), "整数"),
                (Preset, ParameterValue.Choice("nope"), "無い"),
                (Preset, ParameterValue.Integer(1), "選択肢"),
                (Rel, ParameterValue.Matrix(new bool[3, 3]), "合わない"),
                (Rel, ParameterValue.Integer(1), "関係行列"),
                ("unknown", ParameterValue.Integer(1), "無い"),
                (Size, null, "空"),
            };
            foreach (var (id, v, reason) in bad)
            {
                var r = l.TrySetParameter(id, v);
                Assert.IsFalse(r.Accepted, id + " " + v);
                StringAssert.Contains(reason, r.Reason);
                Assert.AreSame(before, l.CurrentSnapshot, "拒否したらスナップショットは同じもの");
            }

            // 拒否で内部状態も壊れていないこと：次の正しい操作が元の要素数 4 のまま動く
            Assert.IsTrue(l.TrySetParameter(Preset, ParameterValue.Choice(RelationPresets.Full)).Accepted);
            Assert.AreEqual(4, l.CurrentSnapshot.Parameters[Size].AsInteger);
            Assert.AreEqual(16, Result(l).Relation.Count);
            Assert.IsTrue(l.TrySetParameter(Rel, ParameterValue.Matrix(new bool[4, 4])).Accepted, "4×4 の行列が受け付けられる");
        }

        [Test]
        public void 境界の要素数1と8()
        {
            var l = NewLesson();
            Assert.IsTrue(l.TrySetParameter(Size, ParameterValue.Integer(1)).Accepted);
            Assert.AreEqual(1, Result(l).Relation.Count);
            Assert.AreEqual(1, l.CurrentSnapshot.Steps.Count, "Warshall のステップは要素数と同じ");
            Assert.IsTrue(l.TrySetParameter(Size, ParameterValue.Integer(8)).Accepted);
            Assert.AreEqual(36, Result(l).Relation.Count, "≤ on {1..8} は 8·9/2 = 36");
        }

        // ---- リセット ----

        [Test]
        public void リセットで初期状態に戻る()
        {
            var l = NewLesson();
            var initial = l.CurrentSnapshot;
            l.TrySetParameter(Size, ParameterValue.Integer(7));
            l.TrySetParameter(Preset, ParameterValue.Choice(RelationPresets.Mod3));
            l.TrySetParameter(Rel, ParameterValue.Matrix(new bool[7, 7]));
            l.ResetToInitial();
            var reset = l.CurrentSnapshot;
            foreach (var key in initial.Parameters.Keys)
                Assert.AreEqual(initial.Parameters[key], reset.Parameters[key], key);
            Assert.AreEqual(Result(l).Relation, initial.ResultAs<BinaryRelationResult>().Relation);
            Assert.Greater(reset.Version, initial.Version, "リセットも変更として番号が進む");
        }

        // ---- 独立性 ----

        [Test]
        public void 教材インスタンスどうしは影響しない()
        {
            var a = NewLesson();
            var b = NewLesson();
            a.TrySetParameter(Size, ParameterValue.Integer(2));
            a.TrySetParameter(Preset, ParameterValue.Choice(RelationPresets.Full));
            Assert.AreEqual(4, b.CurrentSnapshot.Parameters[Size].AsInteger);
            Assert.AreEqual(10, Result(b).Relation.Count);
        }

        // ---- 計算過程 ----

        [Test]
        public void 計算過程はWarshallのステップを文章にしたもの()
        {
            var l = NewLesson();
            var cells = new bool[4, 4];
            cells[0, 1] = true; cells[1, 2] = true; cells[2, 3] = true; // 1→2→3→4
            l.TrySetParameter(Rel, ParameterValue.Matrix(cells));
            var steps = l.CurrentSnapshot.Steps;
            Assert.AreEqual(4, steps.Count);
            StringAssert.Contains("新しく加わる対は無い", steps[0].Detail);
            Assert.AreEqual("追加：(1,3)（(1,2) と (2,3) があるため）", steps[1].Detail);
            StringAssert.Contains("2 を中継点", steps[1].Title);
            StringAssert.Contains("(1,4)", steps[2].Detail);
            StringAssert.Contains("(2,4)", steps[2].Detail);
        }

        [Test]
        public void 制限の理由はDiagnosticsで示しS7で未実装の項目は無くなった()
        {
            var d = NewLesson().CurrentSnapshot.Diagnostics;
            Assert.IsFalse(d.Any(x => x.Level == DiagnosticLevel.NotImplemented), "解説の連動と練習問題は S7 で実装した");
            Assert.IsTrue(d.Any(x => x.Message.Contains("計算上の制限ではない")));
        }

        // ---- ライフサイクル ----

        [Test]
        public void 呼び出し順を守らないと例外()
        {
            var l = new BinaryRelationLesson();
            Assert.Throws<InvalidOperationException>(() => { var _ = l.CurrentSnapshot; }, "Load 前");
            Assert.Throws<InvalidOperationException>(() => l.Load(LessonTestData.Load(BinaryRelationLesson.IdText)), "Initialize 前の Load");
            l.Initialize(new LessonContext());
            Assert.Throws<InvalidOperationException>(() => l.Initialize(new LessonContext()), "二重の Initialize");
            Assert.Throws<InvalidOperationException>(() => l.TrySetParameter(Size, ParameterValue.Integer(2)), "Load 前の操作");
            l.Load(LessonTestData.Load(BinaryRelationLesson.IdText));
            l.Shutdown();
            Assert.Throws<InvalidOperationException>(() => l.ResetToInitial(), "終了後");
            Assert.Throws<InvalidOperationException>(() => l.Shutdown(), "二重の Shutdown");
        }

        [Test]
        public void 教材データの不足はLoadで全部報告する()
        {
            var good = LessonTestData.Load(BinaryRelationLesson.IdText);
            // 選択肢 mod3 と relation の表示名を落としたデータ
            var p = good.Parameters.Values
                .Where(t => t.ParameterId != Rel)
                .Select(t => new ParameterText(t.ParameterId, t.Label, t.Help,
                    t.ChoiceLabels.Where(c => c.Key != RelationPresets.Mod3).ToDictionary(c => c.Key, c => c.Value)));
            var broken = new LessonDefinition(good.Id, good.Unit, good.Title, good.Summary, good.Goals, good.Terms,
                good.Formulas, good.Sections, p, good.Texts.ToDictionary(kv => kv.Key, kv => kv.Value), guidedLearning: good.GuidedLearning);
            var l = new BinaryRelationLesson();
            l.Initialize(new LessonContext());
            var e = Assert.Throws<LessonDataException>(() => l.Load(broken));
            Assert.AreEqual(2, e.Problems.Count, string.Join("\n", e.Problems));
        }
    }
}
