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
            "ILW.Learning.Core", "ILW.Assessment", "ILW.Models.Math",
        };

        private static readonly string[] RuntimeSystems =
        {
            "ILW.Game", "ILW.Player", "ILW.Camera", "ILW.World",
            "ILW.Visualization", "ILW.LearningUI", "ILW.Save",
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
            var bad = all.Where(a => a.References.Contains("ILW.Game")).Select(a => a.Name).ToList();
            CollectionAssert.IsEmpty(bad, "ILW.Game は最上位。下位からの参照は循環・密結合の原因になる");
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
