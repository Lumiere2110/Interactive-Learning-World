using System.Collections.Generic;
using System.IO;
using System.Linq;
using ILW.Algo.Core;
using ILW.Algo.Sorting;
using ILW.Lab.Content;
using ILW.Tests.Pure.Architecture;
using NUnit.Framework;

namespace ILW.Tests.Pure.Lab
{
    /// <summary>
    /// 表示する C のコードと、アニメーションを作るエンジンの動きが一致することを、gcc で実際に動かして確かめる（設計書 §4.6）。
    /// </summary>
    public class CVerifyTests
    {
        public static string CodePath(string file) =>
            Path.Combine(AsmdefCatalog.FindProjectRoot(), "Assets", "ILW", "Resources", "Lab", "Algorithms", BubbleSort.Id, file);

        public static CCode Code(BubbleVariant v) =>
            CCode.Parse(File.ReadAllText(CodePath(v == BubbleVariant.Basic ? "code-basic.c.txt" : "code-early.c.txt")));

        private static List<int[]> Cases()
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

        /// <summary>エンジンの記録から、C の記録用の出力と同じ形の行を作る（印のある処理だけ。値は処理の直前の状態）。</summary>
        private static List<string> Expected(Trace t, CCode code)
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
            lines.Add("end |" + string.Concat(t.Final.Values.Select(x => " " + x)));
            return lines;
        }

        [TestCase(BubbleVariant.Basic)]
        [TestCase(BubbleVariant.EarlyExit)]
        public void 表示するCのコードを実行した処理の列は_エンジンの処理の列と完全に一致する(BubbleVariant variant)
        {
            Gcc.RequireOrIgnore();
            var code = Code(variant);
            var cases = Cases();
            var actual = Gcc.RunSort(code.Instrumented(), cases, instrumented: true);
            Assert.AreEqual(cases.Count, actual.Count);
            for (var c = 0; c < cases.Count; c++)
                CollectionAssert.AreEqual(Expected(BubbleSort.Run(cases[c], variant), code), actual[c],
                    variant + " 入力 [" + string.Join(", ", cases[c]) + "]");
        }

        [Test]
        public void エンジンの行の印はすべてコードにあり_コードの印もすべてエンジンが使う()
        {
            foreach (var v in new[] { BubbleVariant.Basic, BubbleVariant.EarlyExit })
            {
                var code = Code(v);
                var used = Cases().SelectMany(c => BubbleSort.Run(c, v).Events).Where(e => e.LineId != null).Select(e => e.LineId).Distinct();
                CollectionAssert.AreEquivalent(code.Marks.Select(m => m.Id), used, v.ToString());
                Assert.IsFalse(code.Lines.Any(l => l.Contains("/*@")), "表示する行に印が残らない");
            }
        }
    }
}
