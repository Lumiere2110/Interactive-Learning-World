using System.Linq;
using ILW.Algo.Core;
using ILW.Lab.Content;
using ILW.Lab.Quiz;
using NUnit.Framework;

namespace ILW.Tests.Pure.Lab
{
    /// <summary>
    /// 画面の「回数」の名前（教材データの counts、監査 T1）が、エンジンの記録と合うこと。
    /// 名前の無い回数はその書き方で 1 回も記録されず、名前のある回数はどこかの入力で記録されること。
    /// </summary>
    public class CountNamesTests
    {
        [TestCaseSource(typeof(CVerifyTests), nameof(CVerifyTests.AlgorithmVariants))]
        public void 回数の名前とエンジンの記録が合う(string algorithmId, string variant)
        {
            var a = AlgorithmCatalog.Get(algorithmId);
            var content = CVerifyTests.Content(a);
            Assert.IsNotNull(content.Counts, "教材の counts");
            var names = content.CountsFor(variant);
            var cases = CVerifyTests.CasesFor(a, variant);
            var totals = cases.Select(c => a.Run(c, variant, c.Length > 0 ? c[c.Length / 2] : 0).Totals).ToList();
            var compares = totals.Sum(t => t.Comparisons);
            var swaps = totals.Sum(t => t.Swaps);
            if (names.Compare == null) Assert.AreEqual(0, compares, "名前の無い比較が記録された");
            else Assert.Greater(compares, 0, "「" + names.Compare + "」が 1 回も記録されない");
            if (names.Swap == null) Assert.AreEqual(0, swaps, "名前の無い交換が記録された");
            else Assert.Greater(swaps, 0, "「" + names.Swap + "」が 1 回も記録されない");
        }

        [Test]
        public void 回数の文()
        {
            var n = new CountNames { Compare = "辺を調べた" };
            Assert.AreEqual("辺を調べた 6 回", n.Text(6, 0, 0));
            Assert.AreEqual("辺を調べた 6 回・書き込み 2 回", n.Text(6, 0, 2));
            Assert.AreEqual("比較 3 回・交換 1 回", new CountNames { Compare = "比較", Swap = "交換" }.Text(3, 1, 0));
            Assert.AreEqual("値どうしの比較・交換・書き込みは無い", new CountNames().Text(0, 0, 0));
            Assert.AreEqual("書き込み 4 回", new CountNames().Text(0, 0, 4));
        }

        [Test]
        public void counts_が無い教材データは読めない()
        {
            var a = AlgorithmCatalog.Get("info.sort.bubble");
            var json = System.IO.File.ReadAllText(System.IO.Path.Combine(CVerifyTests.Dir(a.Id), "content.json"));
            var without = System.Text.RegularExpressions.Regex.Replace(json, "\\s*\"counts\": \\{[^}]*\\},", "");
            Assert.AreNotEqual(json, without);
            var e = Assert.Throws<LabContentException>(() => AlgorithmContent.Parse(without, "x", AlgorithmCatalog.RequiredTexts(a), f => CVerifyTests.LoadCode(a.Id, f)));
            StringAssert.Contains("counts", e.Message);
        }
    }
}
