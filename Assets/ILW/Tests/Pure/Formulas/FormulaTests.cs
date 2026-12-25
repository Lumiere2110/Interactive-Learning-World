using System;
using System.Linq;
using ILW.Formulas;
using ILW.Tests.Pure.Learning;
using NUnit.Framework;

namespace ILW.Tests.Pure.Formulas
{
    /// <summary>数式の書き方と並べ方。</summary>
    public class FormulaTests
    {
        /// <summary>半角は 0.55、全角は 1 の幅とみなす。</summary>
        private sealed class Widths : IGlyphWidths { public double Width(string t) => t.Sum(c => c < 0x3000 ? 0.55 : 1.0); }

        private static readonly Widths W = new Widths();
        private static MathLayout Lay(string s, double size = 20) => MathLayout.Of(MathParser.Parse(s), size, W);
        private static PlacedText Of(MathLayout l, string text) => l.Texts.Single(t => t.Text == text);

        [TestCase("a^2 + b_1", "a^2 + b_1")]
        [TestCase("\\frac{n!}{r!(n−r)!}", "(n!)/(r!(n−r)!)")]
        [TestCase("\\frac{a}{b}", "a/b")]
        [TestCase("\\binom{n}{r}", "C(n, r)")]
        [TestCase("\\sqrt{x + 1}", "√(x + 1)")]
        [TestCase("\\sum_{i=1}^{n}i", "Σ[i=1 〜 n] i")]
        [TestCase("\\int_{0}^{1}f(x) dx", "∫[0 〜 1] f(x) dx")]
        [TestCase("\\matrix{1 & 2 \\\\ 3 & 4}", "[1, 2; 3, 4]")]
        [TestCase("\\ceil{\\frac{N}{k}}", "切り上げ(N/k)")]
        [TestCase("g\\comp f", "g○ f")]
        public void 書いた数式を_1行の文字にも戻せる(string source, string plain) => Assert.AreEqual(plain, MathParser.Parse(source).ToPlain());

        [TestCase("")]
        [TestCase("a}")]
        [TestCase("{a")]
        [TestCase("\\frac{a}")]
        [TestCase("\\nothing{a}")]
        [TestCase("^2")]
        [TestCase("a^2^3")]
        [TestCase("a_")]
        [TestCase("\\matrix{1 & 2 \\\\ 3}")]
        public void 書き間違いは_場所つきの例外になる(string source) => StringAssert.Contains("数式", Assert.Throws<FormatException>(() => MathParser.Parse(source)).Message);

        [Test]
        public void 分数は_分子が線の上_分母が線の下_どちらも線の中央()
        {
            var l = Lay("\\frac{あ}{いうえ}");
            var bar = l.Lines.Single();
            PlacedText a = Of(l, "あ"), b = Of(l, "いうえ");
            Assert.Greater(a.Y - MathLayout.SymbolDescent * a.Size, bar.Y0);
            Assert.Less(b.Y + MathLayout.SymbolAscent * b.Size, bar.Y0);
            Assert.AreEqual(a.X + a.Width / 2, b.X + b.Width / 2, 1e-9);
            Assert.LessOrEqual(bar.X0, b.X); Assert.GreaterOrEqual(bar.X1, b.X + b.Width);
        }

        [Test]
        public void 添字は_小さく_上付きは上_下付きは下_同時に付けても重ならない()
        {
            var l = Lay("x_i^2");
            PlacedText x = Of(l, "x"), i = Of(l, "i"), two = Of(l, "2");
            Assert.Less(two.Size, x.Size); Assert.Greater(two.Y, x.Y); Assert.Less(i.Y, x.Y);
            Assert.GreaterOrEqual(two.X, x.X + x.Width);
            Assert.GreaterOrEqual(two.Y - MathLayout.SymbolDescent * two.Size, i.Y + 0.74 * i.Size - 1e-9);
        }

        [Test]
        public void 和の範囲は_記号の真上と真下_積分は右()
        {
            var l = Lay("\\sum_{k=0}^{n}k");
            PlacedText s = Of(l, "Σ"), lo = Of(l, "k=0"), hi = Of(l, "n");
            Assert.Greater(hi.Y, s.Y); Assert.Less(lo.Y, s.Y);
            Assert.AreEqual(s.X + s.Width / 2, lo.X + lo.Width / 2, 1e-9);
            var g = Lay("\\int_{a}^{b}x");
            Assert.Greater(Of(g, "a").X, Of(g, "∫").X + 1);
        }

        [Test]
        public void 行列は_行と列がそろい_かっこが全体を囲む()
        {
            var l = Lay("\\matrix{1 & 22 \\\\ 333 & 4}");
            Assert.AreEqual(Of(l, "1").Y, Of(l, "22").Y);
            Assert.Greater(Of(l, "1").Y, Of(l, "333").Y);
            Assert.AreEqual(Of(l, "1").X + Of(l, "1").Width / 2, Of(l, "333").X + Of(l, "333").Width / 2, 1e-9);
            Assert.Less(l.Lines.Min(x => x.X0), Of(l, "333").X);
            Assert.Greater(l.Lines.Max(x => x.X0), Of(l, "22").X + Of(l, "22").Width);
        }

        [Test]
        public void 入れ子にしても_文字は決めた大きさより小さくならない()
        {
            var l = Lay("a^{b^{c^{d}}} + \\frac{\\frac{\\frac{x}{y}}{z}}{w}");
            Assert.GreaterOrEqual(l.Texts.Min(t => t.Size), 20 * MathLayout.SmallestScale - 1e-9);
        }

        [Test]
        public void 幅が足りないと_すき間で折り返し_行は重ならず_それでも無理なら縮む()
        {
            var node = MathParser.Parse("|A∪B∪C| = |A| + |B| + |C| − |A∩B| − |B∩C| − |C∩A| + |A∩B∩C|");
            var one = MathLayout.Of(node, 20, W);
            var l = MathLayout.Fit(node, 20, one.Width * 0.4, W);
            Assert.LessOrEqual(l.Width, one.Width * 0.4);
            Assert.AreEqual(20, l.Texts[0].Size, "縮めずに折り返す");
            var ys = l.Texts.Select(t => t.Y).Distinct().OrderByDescending(y => y).ToList();
            Assert.GreaterOrEqual(ys.Count, 3);
            for (var i = 1; i < ys.Count; i++) Assert.GreaterOrEqual(ys[i - 1] - ys[i], 20, "行が重ならない");
            var narrow = MathLayout.Fit(MathParser.Parse("とても長くて折り返せない式"), 20, 100, W);
            Assert.LessOrEqual(narrow.Width, 100.1);
        }

        [Test]
        public void 部品はすべて_報告した枠の中にある([Values("\\frac{n!}{r!(n−r)!}", "\\sqrt{\\frac{a}{b}}", "\\binom{n+r−1}{r}", "\\sum_{i=1}^{n}x_i^2", "\\matrix{1 & 2 \\\\ 3 & 4}", "\\floor{\\frac{N}{k}}", "\\int_{0}^{1}x dx", "\\paren{g\\comp f}(a)")] string s)
        {
            var l = Lay(s);
            foreach (var t in l.Texts)
            {
                Assert.GreaterOrEqual(t.X, -1e-9); Assert.LessOrEqual(t.X + t.Width, l.Width + 1e-9);
                Assert.LessOrEqual(t.Y + MathLayout.SymbolAscent * t.Size, l.Ascent + 1e-9); Assert.GreaterOrEqual(t.Y - MathLayout.SymbolDescent * t.Size, -l.Descent - 1e-9);
            }
            foreach (var g in l.Lines)
                foreach (var (x, y) in new[] { (g.X0, g.Y0), (g.X1, g.Y1) })
                {
                    Assert.That(x, Is.InRange(-1e-9, l.Width + 1e-9)); Assert.That(y, Is.InRange(-l.Descent - 1e-9, l.Ascent + 1e-9));
                }
        }

        [Test]
        public void 教材データの数式は_すべて読め_文字の式と同じ内容()
        {
            var count = 0;
            foreach (var id in LessonTestData.AllIds())
                foreach (var f in LessonTestData.Load(id).Formulas.Where(f => f.Layout != null))
                {
                    count++;
                    Assert.AreEqual(f.Expression, MathParser.Parse(f.Layout).ToPlain(), id + " " + f.Name);
                }
            Assert.Greater(count, 15);
        }
    }
}
