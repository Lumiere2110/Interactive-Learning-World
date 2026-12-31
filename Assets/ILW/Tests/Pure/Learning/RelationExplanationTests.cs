using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Learning.Core;
using ILW.Lessons.Math.Sets;
using ILW.Models.Math.Sets;
using NUnit.Framework;

namespace ILW.Tests.Pure.Learning
{
    /// <summary>解説の連動（S7）。文の中身は Model Engine の判定・反例と一致すること。</summary>
    public class RelationExplanationTests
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
        private static string Body(BinaryRelationLesson l, string key) => l.Explain().Single(e => e.Key == key).Body;

        private static void SetRelation(BinaryRelationLesson l, int n, params (int, int)[] pairs)
        {
            Assert.IsTrue(l.TrySetParameter(Size, ParameterValue.Integer(n)).Accepted);
            var m = new bool[n, n];
            foreach (var (a, b) in pairs) m[a - 1, b - 1] = true;
            Assert.IsTrue(l.TrySetParameter(Rel, ParameterValue.Matrix(m)).Accepted);
        }

        private static IEnumerable<(string preset, int n)> AllCases()
        {
            foreach (var preset in RelationPresets.AllChoices.Where(p => p != RelationPresets.Custom))
                for (var n = BinaryRelationLesson.MinSize; n <= BinaryRelationLesson.MaxSize; n++)
                    yield return (preset, n);
        }

        [Test]
        public void 全プリセット_全要素数で性質の解説は判定と反例に一致する()
        {
            var l = NewLesson();
            var count = 0;
            foreach (var (preset, n) in AllCases())
            {
                l.TrySetParameter(Size, ParameterValue.Integer(n));
                l.TrySetParameter(Preset, ParameterValue.Choice(preset));
                var r = Result(l);
                var u = r.Set;
                foreach (var check in r.Properties)
                {
                    var body = Body(l, "property." + check.Property);
                    var where = preset + " n=" + n + " " + check.Property + "：" + body;
                    Assert.AreEqual(!check.Holds, body.Contains("成り立たない"), where);
                    StringAssert.DoesNotContain("{", body, "テンプレートの名前が残っていない：" + where);
                    if (check.Holds) continue;
                    foreach (var p in check.Counterexample.Present.Concat(check.Counterexample.Missing))
                        StringAssert.Contains(p.ToString(u), body, where);
                    count++;
                }
            }
            Assert.Greater(count, 100, "反例のある場合を十分に調べた");
        }

        [Test]
        public void 手で確かめた例_対称律と推移律()
        {
            var l = NewLesson(); // ≤ on {1,2,3,4}
            var sym = Body(l, "property.Symmetric");
            StringAssert.Contains("(1,2) は R に入っているのに、逆向きの (2,1) が入っていない", sym);

            SetRelation(l, 3, (1, 2), (2, 3));
            StringAssert.Contains("(1,2) と (2,3) があるのに、(1,3) が R に入っていない", Body(l, "property.Transitive"));
            StringAssert.Contains("(1,1) が R に入っていない", Body(l, "property.Reflexive"));
            StringAssert.Contains("だから非反射律は成り立つ", Body(l, "property.Irreflexive"));
        }

        [Test]
        public void 手で確かめた例_反対称律と非対称律の2通りの反例()
        {
            var l = NewLesson();
            SetRelation(l, 2, (1, 2), (2, 1));
            StringAssert.Contains("(1,2) と (2,1) が両方 R に入っていて、1 ≠ 2", Body(l, "property.Antisymmetric"));
            StringAssert.Contains("(1,2) と (2,1) が両方 R に入っている", Body(l, "property.Asymmetric"));

            SetRelation(l, 2, (2, 2));
            StringAssert.Contains("(2,2) が R に入っている。非対称律は a = b のときも", Body(l, "property.Asymmetric"));
            StringAssert.Contains("だから反対称律は成り立つ", Body(l, "property.Antisymmetric"));
        }

        [Test]
        public void 手で確かめた例_同値類と半順序と閉包()
        {
            var l = NewLesson();
            l.TrySetParameter(Size, ParameterValue.Integer(7));
            l.TrySetParameter(Preset, ParameterValue.Choice(RelationPresets.Mod3));
            var eq = Body(l, "equivalence");
            StringAssert.Contains("同値類は 3 個", eq);
            StringAssert.Contains("[1] = {1, 4, 7}", eq);
            StringAssert.Contains("[3] = {3, 6}", eq);
            StringAssert.Contains("反対称律 が成り立たない".Replace(" ", ""), Body(l, "partial-order").Replace(" ", ""));

            l.TrySetParameter(Size, ParameterValue.Integer(6));
            l.TrySetParameter(Preset, ParameterValue.Choice(RelationPresets.Divides));
            var po = Body(l, "partial-order");
            StringAssert.Contains("極小元 {1}、極大元 {4, 5, 6}、最小元 1、最大元 無し", po);
            StringAssert.Contains("同値関係ではない", Body(l, "equivalence"));

            l.TrySetParameter(Size, ParameterValue.Integer(3));
            l.TrySetParameter(Preset, ParameterValue.Choice(RelationPresets.Less));
            StringAssert.Contains("R に {(1,1), (2,2), (3,3)} を加えたもの（3 個加わる）", Body(l, "closure.Reflexive"));
            StringAssert.Contains("R はもとから推移律を満たしているので", Body(l, "closure.Transitive"));
            StringAssert.Contains("R = {(1,2), (1,3), (2,3)}。対の数は 3 個（A×A の 9 個のうち）", Body(l, "relation"));
        }

        [Test]
        public void 解説の一覧には性質6つ_同値_半順序_閉包4つがある()
        {
            var keys = NewLesson().Explain().Select(e => e.Key).ToList();
            CollectionAssert.AllItemsAreUnique(keys);
            foreach (RelationProperty p in Enum.GetValues(typeof(RelationProperty))) CollectionAssert.Contains(keys, "property." + p);
            CollectionAssert.IsSubsetOf(new[] { "relation", "equivalence", "partial-order",
                "closure.Reflexive", "closure.Symmetric", "closure.Transitive", "closure.Equivalence" }, keys);
        }

        [Test]
        public void セッションから解説を引ける()
        {
            var d = LessonTestData.Load(BinaryRelationLesson.IdText);
            var s = new LessonSession(new BinaryRelationLesson(), d, new LessonContext());
            Assert.IsTrue(s.Supports<IExplainable>());
            Assert.IsTrue(s.Explanations.Any(e => e.Key == "property.Symmetric"));
        }

        [Test]
        public void 文章が欠けた教材データは読み込みで全部報告する()
        {
            var good = LessonTestData.Load(BinaryRelationLesson.IdText);
            var texts = good.Texts.ToDictionary(kv => kv.Key, kv => kv.Value);
            texts.Remove("property.Symmetric.fails");                         // 欠け
            texts["property.Transitive.fails"] = "{first} と {secnd}";          // 打ち間違い
            texts["unused.key"] = "どこでも使わない";                             // 余分
            var broken = new LessonDefinition(good.Id, good.Unit, good.Title, good.Summary, good.Goals, good.Terms,
                good.Formulas, good.Sections, good.Parameters.Values, texts, guidedLearning: good.GuidedLearning);
            var l = new BinaryRelationLesson();
            l.Initialize(new LessonContext());
            var e = Assert.Throws<LessonDataException>(() => l.Load(broken));
            Assert.AreEqual(3, e.Problems.Count, string.Join("\n", e.Problems));
        }
    }

    /// <summary>保存からの復元（S7）。</summary>
    public class BinaryRelationRestoreTests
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

        [Test]
        public void スナップショットのパラメータから同じ状態に戻る_全プリセットと手で編集した関係()
        {
            var source = NewLesson();
            foreach (var preset in RelationPresets.AllChoices.Where(p => p != RelationPresets.Custom))
                for (var n = 1; n <= 8; n++)
                {
                    source.TrySetParameter(Size, ParameterValue.Integer(n));
                    source.TrySetParameter(Preset, ParameterValue.Choice(preset));
                    AssertRoundTrip(source);
                }
            var m = new bool[5, 5];
            m[0, 3] = m[4, 4] = m[2, 1] = true;
            source.TrySetParameter(Size, ParameterValue.Integer(5));
            source.TrySetParameter(Rel, ParameterValue.Matrix(m));
            AssertRoundTrip(source);
        }

        private static void AssertRoundTrip(BinaryRelationLesson source)
        {
            var saved = source.CurrentSnapshot.Parameters;
            var target = NewLesson();
            var result = target.Restore(saved);
            Assert.IsTrue(result.Accepted, result.Reason);
            foreach (var kv in saved) Assert.AreEqual(kv.Value, target.CurrentSnapshot.Parameters[kv.Key], kv.Key);
            Assert.AreEqual(source.CurrentSnapshot.ResultAs<BinaryRelationResult>().Relation,
                target.CurrentSnapshot.ResultAs<BinaryRelationResult>().Relation);
        }

        private static Dictionary<string, ParameterValue> Valid() => new Dictionary<string, ParameterValue>
        {
            { Size, ParameterValue.Integer(2) },
            { Preset, ParameterValue.Choice(RelationPresets.Custom) },
            { Rel, ParameterValue.Matrix(new[,] { { false, true }, { false, false } }) },
        };

        [Test]
        public void おかしな保存データは理由付きで拒否し状態を変えない()
        {
            var cases = new List<(string, Action<Dictionary<string, ParameterValue>>)>
            {
                ("要素数が無い", d => d.Remove(Size)),
                ("要素数が範囲外", d => d[Size] = ParameterValue.Integer(9)),
                ("要素数が整数でない", d => d[Size] = ParameterValue.Choice("4")),
                ("例が無い", d => d.Remove(Preset)),
                ("知らない例", d => d[Preset] = ParameterValue.Choice("unknown")),
                ("行列が無い", d => d.Remove(Rel)),
                ("行列の大きさ違い", d => d[Rel] = ParameterValue.Matrix(new bool[3, 3])),
                ("知らないパラメータ", d => d["extra"] = ParameterValue.Integer(1)),
            };
            foreach (var (name, spoil) in cases)
            {
                var l = NewLesson();
                var before = l.CurrentSnapshot;
                var d = Valid();
                spoil(d);
                var r = l.Restore(d);
                Assert.IsFalse(r.Accepted, name);
                Assert.IsNotEmpty(r.Reason, name);
                Assert.AreSame(before, l.CurrentSnapshot, name + "：状態を変えない");
            }
            Assert.IsTrue(NewLesson().Restore(Valid()).Accepted, "元の正しいデータは戻せる");
        }

        [Test]
        public void 例の関係と行列が食い違えば行列を正として手で編集した関係として戻す()
        {
            var d = Valid();
            d[Preset] = ParameterValue.Choice(RelationPresets.Full); // 行列は全関係ではない
            var l = NewLesson();
            Assert.IsTrue(l.Restore(d).Accepted);
            Assert.AreEqual(RelationPresets.Custom, l.CurrentSnapshot.Parameters[Preset].AsChoice);
            Assert.AreEqual(1, l.CurrentSnapshot.ResultAs<BinaryRelationResult>().Relation.Count);
        }

        [Test]
        public void セッションの復元は変更を知らせ_状態を変える機能はFeatureで取り出せない()
        {
            var s = new LessonSession(new BinaryRelationLesson(), LessonTestData.Load(BinaryRelationLesson.IdText), new LessonContext());
            var notified = 0;
            s.SnapshotChanged += _ => notified++;
            Assert.IsTrue(s.Restore(Valid()).Accepted);
            Assert.AreEqual(1, notified);
            Assert.IsFalse(s.Restore(new Dictionary<string, ParameterValue>()).Accepted);
            Assert.AreEqual(1, notified, "拒否したら知らせない");
            Assert.Throws<InvalidOperationException>(() => s.Feature<IParameterizable>());
            Assert.Throws<InvalidOperationException>(() => s.Feature<IRestorable>());
            Assert.IsNotNull(s.Feature<IExplainable>());
        }
    }
}
