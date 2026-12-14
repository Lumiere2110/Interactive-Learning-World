using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Learning.Core;
using ILW.Learning.Core.Data;
using NUnit.Framework;

namespace ILW.Tests.Pure.Learning
{
    public class TextTemplateTests
    {
        [Test]
        public void 名前の所に値が入る()
        {
            Assert.AreEqual("(1,2) と (2,3)", TextTemplate.Fill("{a} と {b}", "a", "(1,2)", "b", "(2,3)"));
            Assert.AreEqual("同じ名前は何度でも：x x", TextTemplate.Fill("同じ名前は何度でも：{v} {v}", "v", "x"));
            Assert.AreEqual("{そのまま}", TextTemplate.Fill("{{そのまま}}"));
        }

        [Test]
        public void 値に波かっこがあってもテンプレートとして読み直さない()
        {
            Assert.AreEqual("A = {1, 2}", TextTemplate.Fill("A = {set}", "set", "{1, 2}"));
        }

        [Test]
        public void 名前の一覧は出てきた順で重複なし()
        {
            CollectionAssert.AreEqual(new[] { "b", "a" }, TextTemplate.Placeholders("{b}{a}{b}"));
            CollectionAssert.IsEmpty(TextTemplate.Placeholders("名前なし {{x}}"));
        }

        [TestCase("{閉じない")]
        [TestCase("ひらく無し}")]
        [TestCase("{}")]
        [TestCase("{日本語}")]
        [TestCase("{a b}")]
        public void 書き方の誤りはFormatException(string t)
        {
            Assert.Throws<FormatException>(() => TextTemplate.Placeholders(t));
        }

        [Test]
        public void 値の無い名前は例外で黙って空にしない()
        {
            Assert.Throws<KeyNotFoundException>(() => TextTemplate.Fill("{a}{b}", "a", "1"));
            Assert.Throws<ArgumentException>(() => TextTemplate.Fill("{a}", "a"));
        }

        [Test]
        public void 要求との照合で欠け_使えない名前_余分なキーをすべて報告する()
        {
            var texts = new Dictionary<string, string>
            {
                { "ok", "{x} です" },
                { "typo", "{y} です" },
                { "extra", "使われない" },
                { "broken", "{閉じない" },
            };
            var req = new[]
            {
                new TextRequirement("ok", "x"), new TextRequirement("typo", "x"),
                new TextRequirement("missing"), new TextRequirement("broken"),
            };
            var problems = TextRequirement.Check(texts, req);
            Assert.AreEqual(4, problems.Count, string.Join("\n", problems));
            Assert.IsTrue(problems.Any(p => p.Contains("\"typo\"") && p.Contains("{y}")));
            Assert.IsTrue(problems.Any(p => p.Contains("\"missing\"")));
            Assert.IsTrue(problems.Any(p => p.Contains("\"extra\"")));
            Assert.IsTrue(problems.Any(p => p.Contains("\"broken\"")));
        }

        [Test]
        public void 教材データのtextsは省略でき_書き方の誤りは読み込みで報告する()
        {
            const string head = "{\"id\":\"math.sets.x\",\"unit\":\"u\",\"title\":\"t\",\"summary\":\"s\",\"goals\":[\"g\"],\"terms\":[],\"formulas\":[],\"sections\":[],\"parameters\":{}";
            Assert.AreEqual(0, LessonDefinitionParser.Parse(head + "}", "x").Texts.Count);
            var d = LessonDefinitionParser.Parse(head + ",\"texts\":{\"a\":\"{n} 個\"}}", "x");
            Assert.AreEqual("{n} 個", d.Text("a"));
            Assert.Throws<KeyNotFoundException>(() => d.Text("無い"));
            var e = Assert.Throws<LessonDataException>(() => LessonDefinitionParser.Parse(head + ",\"texts\":{\"a\":\"{閉じない\",\"b\":\"\",\"c\":3}}", "x"));
            Assert.AreEqual(3, e.Problems.Count, string.Join("\n", e.Problems));
        }
    }
}
