using ILW.Formulas;
using NUnit.Framework;

namespace ILW.Tests.Pure.Formulas
{
    /// <summary>1 行の文字にしたときに、分数のまとまりが変わって別の式に読めないこと。</summary>
    public class FormulaGroupingTests
    {
        [TestCase("2^{\\frac{n}{2}}", "2^(n/2)")]
        [TestCase("\\sqrt{\\frac{L}{C}}", "√(L/C)")]
        [TestCase("\\frac{\\frac{a}{b}}{c}", "(a/b)/c")]
        [TestCase("\\frac{a}{\\frac{b}{c}}", "a/(b/c)")]
        [TestCase("\\frac{a}{b} + 1", "a/b + 1")]
        [TestCase("\\paren{\\frac{a}{b}}", "(a/b)")]
        public void 指数_根号_分母の中の分数はかっこで囲む(string layout, string plain) =>
            Assert.AreEqual(plain, MathParser.Parse(layout).ToPlain());
    }
}
