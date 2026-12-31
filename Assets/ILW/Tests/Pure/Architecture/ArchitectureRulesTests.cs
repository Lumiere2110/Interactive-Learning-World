using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace ILW.Tests.Pure.Architecture
{
    /// <summary>
    /// 設計書 §1.1 の「システム分離」と「依存方向」をテストで固定する。
    /// asmdef を書き換えて規則を破ると、ここが失敗する。
    /// </summary>
    public class ArchitectureRulesTests
    {
        private static readonly string[] PureSystems =
        {
            "ILW.Learning.Core", "ILW.Assessment", "ILW.Models.Math", "ILW.Save", "ILW.Campus", "ILW.Lab.Layout", "ILW.Lab.Content", "ILW.Algo.Core", "ILW.Algo.Sorting", "ILW.Algo.Basics", "ILW.Algo.Searching", "ILW.Algo.Structures", "ILW.Algo.Trees", "ILW.Algo.Graphs", "ILW.Algo.Applied", "ILW.Lab.Quiz", "ILW.WorldMap",
            "ILW.Models.Physics", "ILW.EMBuilding.Layout", "ILW.Experiments", "ILW.Plots", "ILW.Study", "ILW.Formulas",
        };

        private static readonly string[] RuntimeSystems =
        {
            "ILW.Game", "ILW.Player", "ILW.Camera", "ILW.World",
            "ILW.Visualization", "ILW.LearningUI", "ILW.Tablet", "ILW.ExperimentUI", "ILW.PhysicsBoard", "ILW.DiagramBoard",
        };

        private static IReadOnlyList<AsmdefCatalog.Asmdef> all;

        [OneTimeSetUp]
        public void LoadAsmdefs() => all = AsmdefCatalog.LoadAll();

        [Test]
        public void 設計書のシステムがすべて独立したアセンブリとして存在する()
        {
            var names = all.Select(a => a.Name).ToList();
            CollectionAssert.IsSubsetOf(PureSystems.Concat(RuntimeSystems).ToList(), names);
        }

        [Test]
        public void アセンブリ名が重複していない()
        {
            var dup = all.GroupBy(a => a.Name).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
            CollectionAssert.IsEmpty(dup);
        }

        [Test]
        public void 純CSharp層はUnityEngineを参照できない設定になっている()
        {
            var bad = all.Where(a => a.IsPure && !a.NoEngineReferences).Select(a => a.Name).ToList();
            CollectionAssert.IsEmpty(bad, "Pure/ 配下の asmdef は noEngineReferences: true にすること");
        }

        [Test]
        public void 純CSharp層は純CSharp層だけを参照する()
        {
            var pureNames = new HashSet<string>(all.Where(a => a.IsPure).Select(a => a.Name));
            var bad = all.Where(a => a.IsPure)
                .SelectMany(a => a.References.Where(r => !pureNames.Contains(r)).Select(r => a.Name + " -> " + r))
                .ToList();
            CollectionAssert.IsEmpty(bad, "計算・教材の層から表示やゲーム側へ依存してはならない");
        }

        [Test]
        public void ILWのアセンブリはGUIDではなく名前で参照する()
        {
            var bad = all.SelectMany(a => a.References.Where(r => r.StartsWith("GUID:")).Select(r => a.Name + " -> " + r))
                .ToList();
            CollectionAssert.IsEmpty(bad, "名前参照にしないとこのテストで依存方向を検査できない");
        }

        [Test]
        public void GameCoreは他のどのシステムからも参照されない()
        {
            var bad = all.Where(a => !a.IsTest && !a.IsEditorTool && a.References.Contains("ILW.Game")).Select(a => a.Name).ToList();
            CollectionAssert.IsEmpty(bad, "ILW.Game は最上位。下位からの参照は循環・密結合の原因になる（テストとエディタの道具は除く）");
        }

        [Test]
        public void 本番アセンブリはテストアセンブリを参照しない()
        {
            var testNames = new HashSet<string>(all.Where(a => a.IsTest).Select(a => a.Name));
            var bad = all.Where(a => !a.IsTest)
                .SelectMany(a => a.References.Where(testNames.Contains).Select(r => a.Name + " -> " + r))
                .ToList();
            CollectionAssert.IsEmpty(bad);
        }

        [Test]
        public void 入力装置を知るのはGameCoreだけ()
        {
            var bad = all.Where(a => a.Name != "ILW.Game" && !a.IsTest && a.References.Contains("Unity.InputSystem")).Select(a => a.Name).ToList();
            CollectionAssert.IsEmpty(bad, "Player・Camera などは入力装置に依存せず、Game Core から値を受け取る");
        }

        [Test]
        public void エディタの道具はエディタ専用()
        {
            foreach (var a in all.Where(x => x.IsEditorTool))
                StringAssert.Contains("\"includePlatforms\": [\"Editor\"]", System.IO.File.ReadAllText(System.IO.Path.Combine(AsmdefCatalog.FindProjectRoot(), a.Path)), a.Name);
        }

        [Test]
        public void GameCoreは個々の教材も教材画面も参照しない()
        {
            var game = all.Single(a => a.Name == "ILW.Game");
            var bad = game.References.Where(r => r.StartsWith("ILW.Lessons.", StringComparison.Ordinal) || r.StartsWith("ILW.LessonViews.", StringComparison.Ordinal)).ToList();
            CollectionAssert.IsEmpty(bad, "教材と教材画面は名前で探して使う（教材を足しても Game Core を変えない）");
        }

        [Test]
        public void 教材画面はUnity側にあり教材画面どうしは参照しない()
        {
            var views = all.Where(a => a.Name.StartsWith("ILW.LessonViews.", StringComparison.Ordinal)).ToList();
            foreach (var v in views)
            {
                Assert.IsTrue(v.IsRuntime, v.Name + " は Assets/ILW/Runtime/LessonViews に置く");
                CollectionAssert.IsEmpty(v.References.Where(r => r.StartsWith("ILW.LessonViews.", StringComparison.Ordinal)), v.Name);
                CollectionAssert.DoesNotContain(v.References, "ILW.Game", v.Name);
            }
        }

        [Test]
        public void 教材の共通基盤は計算や教材に依存しない()
        {
            var core = all.Single(a => a.Name == "ILW.Learning.Core");
            CollectionAssert.IsEmpty(core.References, "Learning Core は教材・計算の中身を知らない");
            var models = all.Where(a => a.Name.StartsWith("ILW.Models.", System.StringComparison.Ordinal));
            var bad = models.SelectMany(m => m.References.Where(r => r.StartsWith("ILW.", System.StringComparison.Ordinal))
                .Select(r => m.Name + " -> " + r)).ToList();
            CollectionAssert.IsEmpty(bad, "Model Engine は他の ILW アセンブリに依存しない（教材から使われるだけ）");
        }

        [Test]
        public void 教材の共通部品は特定の教材を知らない()
        {
            foreach (var name in new[] { "ILW.Experiments", "ILW.ExperimentUI", "ILW.PhysicsBoard" })
            {
                var a = all.Single(x => x.Name == name);
                CollectionAssert.IsEmpty(a.References.Where(r => r.StartsWith("ILW.Lessons.", StringComparison.Ordinal) || r.StartsWith("ILW.LessonViews.", StringComparison.Ordinal)), name);
            }
            foreach (var name in new[] { "ILW.Experiments", "ILW.ExperimentUI" })
                CollectionAssert.IsEmpty(all.Single(x => x.Name == name).References.Where(r => r.StartsWith("ILW.Models.", StringComparison.Ordinal)), name + " は科目によらない");
        }

        [Test]
        public void ガイド共通UIと保存は個別教材や計算エンジンに依存しない()
        {
            var ui = all.Single(a => a.Name == "ILW.LearningUI");
            var save = all.Single(a => a.Name == "ILW.Save");
            CollectionAssert.IsEmpty(ui.References.Where(r =>
                r.StartsWith("ILW.Lessons.", StringComparison.Ordinal) ||
                r.StartsWith("ILW.LessonViews.", StringComparison.Ordinal) ||
                r.StartsWith("ILW.Models.", StringComparison.Ordinal) ||
                r.StartsWith("ILW.Algo.", StringComparison.Ordinal) ||
                r == "ILW.Game"));
            CollectionAssert.AreEqual(new[] { "ILW.Learning.Core" }, save.References);
            Assert.IsTrue(save.NoEngineReferences);
        }

        [Test]
        public void 教材どうしは互いに参照しない()
        {
            var lessons = all.Where(a => a.Name.StartsWith("ILW.Lessons.", System.StringComparison.Ordinal)).ToList();
            CollectionAssert.IsNotEmpty(lessons);
            var bad = lessons.SelectMany(l => l.References.Where(r => r.StartsWith("ILW.Lessons.", System.StringComparison.Ordinal))
                .Select(r => l.Name + " -> " + r)).ToList();
            CollectionAssert.IsEmpty(bad, "教材を追加しても他の教材に影響しないように");
            Assert.IsTrue(lessons.All(l => l.IsPure), "教材本体は純C#層に置く（表示は別アセンブリ）");
        }

        [Test]
        public void 教材アセンブリは全てデータ対応テストの対象になっている()
        {
            var lessons = all.Where(a => a.Name.StartsWith("ILW.Lessons.", System.StringComparison.Ordinal)).Select(a => a.Name).OrderBy(n => n).ToList();
            CollectionAssert.AreEqual(lessons, ILW.Tests.Pure.Learning.LessonDataFilesTests.LessonAssemblies.OrderBy(n => n).ToList(),
                "教材アセンブリを追加したら LessonDataFilesTests にも登録する");
        }

        [Test]
        public void ILWアセンブリ間の依存に循環が無い()
        {
            var byName = all.ToDictionary(a => a.Name);
            var state = new Dictionary<string, int>(); // 0=未訪問 1=訪問中 2=完了
            var path = new List<string>();

            bool Visit(string n)
            {
                if (!byName.ContainsKey(n)) return false;      // Unity 標準アセンブリ等は対象外
                state.TryGetValue(n, out var s);
                if (s == 1) { path.Add(n); return true; }
                if (s == 2) return false;
                state[n] = 1;
                path.Add(n);
                foreach (var r in byName[n].References)
                    if (Visit(r)) return true;
                path.RemoveAt(path.Count - 1);
                state[n] = 2;
                return false;
            }

            foreach (var a in all)
            {
                path.Clear();
                if (Visit(a.Name))
                    Assert.Fail("循環参照: " + string.Join(" -> ", path));
            }
        }
    }
}
