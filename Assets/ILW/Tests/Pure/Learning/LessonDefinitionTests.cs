using System.Linq;
using ILW.Learning.Core;
using ILW.Learning.Core.Data;
using NUnit.Framework;

namespace ILW.Tests.Pure.Learning
{
    public class LessonDefinitionTests
    {
        internal const string Minimal = @"{
          ""id"": ""math.test.sample"", ""unit"": ""テスト"", ""title"": ""見本"", ""summary"": ""要約"",
          ""goals"": [""目標1""], ""terms"": [{""term"": ""用語"", ""definition"": ""定義""}],
          ""formulas"": [{""name"": ""式"", ""expression"": ""a = b"", ""meaning"": ""意味""}],
          ""sections"": [{""heading"": ""見出し"", ""body"": ""本文""}],
          ""parameters"": {
            ""n"": {""label"": ""個数"", ""help"": ""説明""},
            ""kind"": {""label"": ""種類"", ""choices"": {""x"": ""エックス"", ""y"": ""ワイ""}}
          }
        }";

        [Test]
        public void 正しいデータを読める()
        {
            var d = LessonDefinitionParser.Parse(Minimal, "minimal");
            Assert.AreEqual(LessonId.Parse("math.test.sample"), d.Id);
            Assert.AreEqual(Subject.Mathematics, d.Subject);
            Assert.AreEqual("見本", d.Title);
            CollectionAssert.AreEqual(new[] { "目標1" }, d.Goals);
            Assert.AreEqual("定義", d.Terms[0].Definition);
            Assert.AreEqual("意味", d.Formulas[0].Meaning);
            Assert.AreEqual("本文", d.Sections[0].Body);
            Assert.AreEqual("説明", d.Parameters["n"].Help);
            Assert.AreEqual("", d.Parameters["kind"].Help, "help は省略可");
            Assert.AreEqual("ワイ", d.Parameters["kind"].ChoiceLabels["y"]);
        }

        [Test]
        public void 問題は1つずつではなくすべて報告する()
        {
            var json = @"{""id"": ""Math.X"", ""title"": """", ""summary"": 3, ""goals"": [], ""terms"": [{""term"": ""t""}],
                          ""formulas"": [], ""sections"": [], ""parameters"": {}, ""titel"": ""typo""}";
            var e = Assert.Throws<LessonDataException>(() => LessonDefinitionParser.Parse(json, "bad"));
            var all = string.Join("\n", e.Problems);
            StringAssert.Contains("Math.X", all);           // ID 形式
            StringAssert.Contains("\"unit\" が無い", all);
            StringAssert.Contains("\"title\" は空でない文字列", all);
            StringAssert.Contains("\"summary\" は空でない文字列", all);
            StringAssert.Contains("\"goals\" は1つ以上必要", all);
            StringAssert.Contains("terms[0].definition", all);
            StringAssert.Contains("\"titel\" は知らないキー", all);
            Assert.That(e.Problems.Count, Is.GreaterThanOrEqualTo(7));
            Assert.AreEqual("bad", e.DataSource);
        }

        [Test]
        public void JSONの書き方の誤りも教材データの問題として報告する()
        {
            var e = Assert.Throws<LessonDataException>(() => LessonDefinitionParser.Parse("{\"id\": ", "broken"));
            StringAssert.Contains("JSON の書き方", e.Problems.Single());
        }

        [Test]
        public void コードのパラメータと文章の過不足を見つける()
        {
            var d = LessonDefinitionParser.Parse(Minimal, "minimal");
            var specs = new[]
            {
                ParameterSpec.Integer("n", 1, 5),
                ParameterSpec.Choice("kind", "x", "z"),  // z の表示名が無い、y はコードに無い
                ParameterSpec.Integer("m", 0, 1),        // 表示名が無い
            };
            var problems = d.FindMissingTexts(specs);
            Assert.AreEqual(3, problems.Count, string.Join("\n", problems));
            Assert.IsTrue(problems.Any(p => p.Contains("\"kind\" の選択肢 \"z\"")));
            Assert.IsTrue(problems.Any(p => p.Contains("\"kind.y\"")));
            Assert.IsTrue(problems.Any(p => p.Contains("\"m\" の表示名")));

            CollectionAssert.IsEmpty(d.FindMissingTexts(new[] { ParameterSpec.Integer("n", 1, 5), ParameterSpec.Choice("kind", "x", "y") }));
        }

        [TestCase("math.sets.binary-relation", true)]
        [TestCase("physics.mechanics.projectile", true)]
        [TestCase("info.algorithms.sort-2", true)]
        [TestCase("eng.circuits.rc", true)]
        [TestCase("bio.cells.x", false)]        // 未知の分野
        [TestCase("math.sets", false)]          // 区切りが足りない
        [TestCase("math.sets.a.b", false)]      // 多い
        [TestCase("math.Sets.x", false)]        // 大文字
        [TestCase("math.sets.-x", false)]       // ハイフン始まり
        [TestCase("", false)]
        public void 教材IDの形式(string text, bool valid)
        {
            Assert.AreEqual(valid, LessonId.TryParse(text, out _, out var error));
            Assert.AreEqual(valid, error == null);
        }
    }
}
