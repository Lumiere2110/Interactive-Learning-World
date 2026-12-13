using System;
using System.Linq;
using ILW.Learning.Core.Data;
using NUnit.Framework;

namespace ILW.Tests.Pure.Learning
{
    public class JsonTests
    {
        [Test]
        public void 基本の値を読める()
        {
            var v = JsonValue.Parse("{\"a\": 1, \"b\": [true, false, null], \"c\": \"x\", \"d\": -2.5e2, \"e\": {}}");
            Assert.AreEqual(JsonKind.Object, v.Kind);
            Assert.AreEqual(1.0, v["a"].AsNumber);
            CollectionAssert.AreEqual(new[] { JsonKind.Boolean, JsonKind.Boolean, JsonKind.Null }, v["b"].Items.Select(i => i.Kind));
            Assert.IsTrue(v["b"].Items[0].AsBoolean);
            Assert.AreEqual("x", v["c"].AsString);
            Assert.AreEqual(-250.0, v["d"].AsNumber);
            Assert.AreEqual(0, v["e"].Members.Count);
            Assert.IsNull(v["zzz"], "無いキーは null");
        }

        [Test]
        public void キーの順序を保つ()
        {
            var v = JsonValue.Parse("{\"z\":1,\"a\":2,\"m\":3}");
            CollectionAssert.AreEqual(new[] { "z", "a", "m" }, v.Members.Select(m => m.Key));
        }

        [Test]
        public void エスケープと日本語()
        {
            var v = JsonValue.Parse("\"改行\\n引用\\\"\\u2200x\\\\\"");
            Assert.AreEqual("改行\n引用\"∀x\\", v.AsString);
        }

        [Test]
        public void 先頭のBOMと空白は無視する()
        {
            Assert.AreEqual(3.0, JsonValue.Parse("\uFEFF  3 \n").AsNumber);
        }

        [TestCase("", TestName = "空文字")]
        [TestCase("{", TestName = "閉じていないオブジェクト")]
        [TestCase("[1, 2,]", TestName = "末尾のカンマ_配列")]
        [TestCase("{\"a\":1,}", TestName = "末尾のカンマ_オブジェクト")]
        [TestCase("{\"a\":1 \"b\":2}", TestName = "カンマ抜け")]
        [TestCase("\"abc", TestName = "閉じていない文字列")]
        [TestCase("\"a\nb\"", TestName = "文字列中の生の改行")]
        [TestCase("\"\\x\"", TestName = "未知のエスケープ")]
        [TestCase("01", TestName = "先頭ゼロ")]
        [TestCase("1.", TestName = "小数点の後に数字が無い")]
        [TestCase("tru", TestName = "trueの綴り")]
        [TestCase("{\"a\":1,\"a\":2}", TestName = "キーの重複")]
        [TestCase("1 2", TestName = "余分な値")]
        [TestCase("{a:1}", TestName = "キーに引用符が無い")]
        public void 不正なJSONは位置付きで拒否する(string json)
        {
            var e = Assert.Throws<JsonFormatException>(() => JsonValue.Parse(json));
            Assert.That(e.Line, Is.GreaterThanOrEqualTo(1));
            StringAssert.Contains("行", e.Message);
        }

        [Test]
        public void エラーの行番号()
        {
            var e = Assert.Throws<JsonFormatException>(() => JsonValue.Parse("{\n  \"a\": 1,\n  \"b\": ?\n}"));
            Assert.AreEqual(3, e.Line);
        }

        [Test]
        public void 型違いの取り出しは例外()
        {
            var v = JsonValue.Parse("1");
            Assert.Throws<InvalidOperationException>(() => { var _ = v.AsString; });
            Assert.Throws<InvalidOperationException>(() => { var _ = v["a"]; });
            Assert.Throws<ArgumentNullException>(() => JsonValue.Parse(null));
        }
    }
}
