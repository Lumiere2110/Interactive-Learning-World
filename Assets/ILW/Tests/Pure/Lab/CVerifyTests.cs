using System.Collections.Generic;
using System.IO;
using System.Linq;
using ILW.Algo.Core;
using ILW.Lab.Content;
using ILW.Lab.Quiz;
using ILW.Tests.Pure.Architecture;
using NUnit.Framework;

namespace ILW.Tests.Pure.Lab
{
    /// <summary>
    /// 表示する C のコードと、アニメーションを作るエンジンの動きが一致することを、gcc で実際に動かして確かめる（設計書 §4.6）。
    /// エンジンの一覧（AlgorithmCatalog）のすべてのアルゴリズム・すべての変種について行う。
    /// </summary>
    public class CVerifyTests
    {
        public static string Dir(string algorithmId) =>
            Path.Combine(AsmdefCatalog.FindProjectRoot(), "Assets", "ILW", "Resources", "Lab", "Algorithms", algorithmId);

        public static CCode LoadCode(string algorithmId, string file) => CCode.Parse(File.ReadAllText(Path.Combine(Dir(algorithmId), file)));

        public static AlgorithmContent Content(IArrayAlgorithm a) =>
            AlgorithmContent.Parse(File.ReadAllText(Path.Combine(Dir(a.Id), "content.json")), a.Id + "/content.json",
                AlgorithmCatalog.RequiredTexts(a), f => LoadCode(a.Id, f));

        /// <summary>すべてのアルゴリズムと変種の組（テストの引数）。</summary>
        public static IEnumerable<TestCaseData> AlgorithmVariants() =>
            AlgorithmCatalog.All.SelectMany(a => a.VariantIds.Select(v => new TestCaseData(a.Id, v).SetName("{m}(" + a.Id + "," + v + ")")));

        public static List<int[]> Cases()
        {
            var list = new List<int[]> { new int[0], new[] { 4 }, new[] { 5, 1, 4, 2, 8 }, new[] { 2, 2, 1, 1 }, new[] { -3, 7, -3, 0 } };
            var rng = new SplitMix64(2026);
            for (var t = 0; t < 300; t++)
            {
                var n = rng.NextInt(0, 12);
                var r = rng.NextInt(1, 9);
                list.Add(Enumerable.Range(0, n).Select(_ => rng.NextInt(-r, r)).ToArray());
            }
            foreach (InputKind k in System.Enum.GetValues(typeof(InputKind))) list.Add(ArrayInputs.Make(k, 16, 5));
            return list;
        }

        /// <summary>アルゴリズムに合わせたケース：整列済みが前提なら小さい順にする。</summary>
        public static List<int[]> CasesFor(IArrayAlgorithm a) =>
            Cases().Select(c => a.NeedsSortedInput ? c.OrderBy(v => v).ToArray() : c).ToList();

        /// <summary>ケースごとの探す値：配列にある値と無い値を交互に（決まった選び方）。</summary>
        public static List<int> TargetsFor(IReadOnlyList<int[]> cases) =>
            cases.Select((c, i) => i % 2 == 0 && c.Length > 0 ? c[(i / 2) % c.Length] : 100 + i % 7 - (i % 3 == 0 ? 210 : 0)).ToList();

        /// <summary>エンジンの記録から、C の記録用の出力と同じ形の行を作る（印のある処理だけ。値は処理の直前の状態）。</summary>
        public static List<string> Expected(Trace t, CCode code, bool returns = false)
        {
            var lines = new List<string>();
            for (var k = 0; k < t.Length; k++)
            {
                var e = t.Events[k];
                if (e.LineId == null) continue;
                var mark = code.Mark(e.LineId);
                Assert.IsNotNull(mark, "エンジンの行の印 " + e.LineId + " がコードに無い");
                var before = t.StateAt(k);
                lines.Add("@" + e.LineId + string.Concat(mark.Vars.Select(v => " " + v + "=" + e.Vars[v])) + " |" +
                          string.Concat(before.Values.Select(x => " " + x)));
            }
            if (returns) lines.Add("ret " + t.ReturnValue().Value);
            lines.Add("end |" + string.Concat(t.Final.Values.Select(x => " " + x)));
            return lines;
        }

        [TestCaseSource(nameof(AlgorithmVariants))]
        public void 表示するCのコードを実行した処理の列は_エンジンの処理の列と完全に一致する(string algorithmId, string variant)
        {
            Gcc.RequireOrIgnore();
            var algorithm = AlgorithmCatalog.Get(algorithmId);
            var v = Content(algorithm).Variant(variant);
            var code = LoadCode(algorithmId, v.CodeFile);
            var cases = CasesFor(algorithm);
            var targets = TargetsFor(cases);
            var actual = Gcc.RunSort(code.Instrumented(), cases, true, v.Entry, algorithm.ReturnsValue, algorithm.UsesTarget ? targets : null);
            Assert.AreEqual(cases.Count, actual.Count);
            for (var c = 0; c < cases.Count; c++)
                CollectionAssert.AreEqual(Expected(algorithm.Run(cases[c], variant, targets[c]), code, algorithm.ReturnsValue), actual[c],
                    algorithmId + " " + variant + " 入力 [" + string.Join(", ", cases[c]) + "]" + (algorithm.UsesTarget ? " x = " + targets[c] : ""));
        }

        [TestCaseSource(nameof(AlgorithmVariants))]
        public void エンジンの行の印はすべてコードにあり_コードの印もすべてエンジンが使う(string algorithmId, string variant)
        {
            var algorithm = AlgorithmCatalog.Get(algorithmId);
            var code = LoadCode(algorithmId, Content(algorithm).Variant(variant).CodeFile);
            var cases = CasesFor(algorithm);
            var targets = TargetsFor(cases);
            var used = cases.SelectMany((c, i) => algorithm.Run(c, variant, targets[i]).Events).Where(e => e.LineId != null).Select(e => e.LineId).Distinct();
            CollectionAssert.AreEquivalent(code.Marks.Select(m => m.Id), used);
            Assert.IsFalse(code.Lines.Any(l => l.Contains("/*@")), "表示する行に印が残らない");
        }

        [Test]
        public void エンジンの一覧と教材データの変種は一対一()
        {
            foreach (var a in AlgorithmCatalog.All)
                CollectionAssert.AreEquivalent(a.VariantIds, Content(a).Variants.Select(v => v.Id), a.Id);
        }
    }
}
