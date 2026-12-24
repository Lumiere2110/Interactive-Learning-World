using System;
using System.IO;
using System.Linq;
using ILW.Learning.Core;
using ILW.Learning.Core.Data;
using NUnit.Framework;

namespace ILW.Tests.Pure.Learning
{
    /// <summary>教材データの about（更新日・出典・前提・関係・簡略化）。設計：docs/PLATFORM_DESIGN.md §8。</summary>
    public class LessonAboutTests
    {
        /// <summary>about の無い古い教材。ここには足さない（新しい教材は about を必ず書く）。</summary>
        private static readonly string[] OldLessons = { "eng.circuit.dc", "info.graph.shortest-path", "math.sets.binary-relation" };

        private const string Good = "{\"updated\":\"2026-12-25\",\"sources\":[{\"name\":\"本\",\"checked\":\"2026-12-24\"}],\"prerequisites\":[\"math.sets.a\"],\"related\":[],\"simplifications\":[\"点とする\"]}";

        private static LessonDefinition Parse(string about) => LessonDefinitionParser.Parse(
            "{\"id\":\"math.sets.x\",\"unit\":\"u\",\"title\":\"t\",\"summary\":\"s\",\"goals\":[\"g\"],\"terms\":[],\"formulas\":[],\"sections\":[],\"parameters\":{}" +
            (about == null ? "" : ",\"about\":" + about) + "}", "x.json");

        [Test]
        public void 新しい教材には必ず出典と更新日がある()
        {
            var without = Directory.GetFiles(LessonTestData.LessonsDirectory, "*.json").Select(Path.GetFileNameWithoutExtension)
                .Where(id => LessonTestData.Load(id).About == null).OrderBy(id => id, StringComparer.Ordinal);
            CollectionAssert.IsSubsetOf(without, OldLessons, "新しい教材の JSON に about を書く（docs/ADDING_LESSONS.md §4）");
        }

        [Test]
        public void 前提と関係する教材は本当にあり_前提は輪にならない()
        {
            var root = LessonTestData.LessonsDirectory;
            var all = Directory.GetFiles(root, "*.json").Select(f => LessonTestData.Load(Path.GetFileNameWithoutExtension(f))).ToDictionary(d => d.Id.Value);
            var lab = Directory.GetDirectories(Path.Combine(root, "..", "Lab", "Algorithms")).Select(Path.GetFileName).ToList();
            foreach (var d in all.Values.Where(d => d.About != null))
                foreach (var id in d.About.Prerequisites.Concat(d.About.Related))
                    Assert.IsTrue(all.ContainsKey(id.Value) || lab.Contains(id.Value), d.Id + " → " + id);
            foreach (var start in all.Keys)
            {
                var next = new System.Collections.Generic.Stack<string>(new[] { start });
                var seen = new System.Collections.Generic.HashSet<string>();
                while (next.Count > 0)
                    if (all.TryGetValue(next.Pop(), out var d) && d.About != null)
                        foreach (var p in d.About.Prerequisites)
                        {
                            Assert.AreNotEqual(start, p.Value, "前提が輪になっている");
                            if (seen.Add(p.Value)) next.Push(p.Value);
                        }
            }
        }

        [Test]
        public void 日付は未来でない()
        {
            var tomorrow = DateTime.UtcNow.AddDays(1).ToString("yyyy-MM-dd");
            foreach (var f in Directory.GetFiles(LessonTestData.LessonsDirectory, "*.json"))
            {
                var a = LessonTestData.Load(Path.GetFileNameWithoutExtension(f)).About;
                if (a == null) continue;
                foreach (var day in a.Sources.Select(s => s.Checked).Concat(new[] { a.Updated }))
                    Assert.LessOrEqual(string.CompareOrdinal(day, tomorrow), 0, f + "：" + day);
            }
        }

        [Test]
        public void aboutを読める_無い教材は無いまま読める()
        {
            var a = Parse(Good).About;
            Assert.AreEqual("2026-12-25", a.Updated);
            Assert.AreEqual("本", a.Sources.Single().Name);
            Assert.IsNull(a.Sources.Single().Url);
            Assert.IsNull(a.AsOf);
            Assert.AreEqual("math.sets.a", a.Prerequisites.Single().Value);
            CollectionAssert.AreEqual(new[] { "点とする" }, a.Simplifications);
            Assert.IsNull(Parse(null).About);
        }

        [TestCase("\"2026-12-25\"", "\"2026-02-30\"", "about.updated")]
        [TestCase("\"2026-12-25\"", "\"12/25\"", "about.updated")]
        [TestCase("\"updated\":\"2026-12-25\",", "", "about.updated")]
        [TestCase("[{\"name\":\"本\",\"checked\":\"2026-12-24\"}]", "[]", "about.sources")]
        [TestCase(",\"checked\":\"2026-12-24\"", "", "about.sources[0].checked")]
        [TestCase("\"checked\"", "\"url\":\"javascript:x\",\"checked\"", "about.sources[0].url")]
        [TestCase("math.sets.a", "math.sets.x", "自分自身")]
        [TestCase("math.sets.a", "nothing", "about.prerequisites[0]")]
        [TestCase("\"related\":[]", "\"related\":[\"math.sets.b\",\"math.sets.b\"]", "重複")]
        [TestCase("\"related\":[],", "", "about.related")]
        [TestCase("\"related\"", "\"relate\"", "about.relate")]
        [TestCase("\"点とする\"", "\" \"", "about.simplifications[0]")]
        public void 不備は場所を知らせる(string from, string to, string expected)
        {
            StringAssert.Contains(from, Good);
            var e = Assert.Throws<LessonDataException>(() => Parse(Good.Replace(from, to)));
            StringAssert.Contains(expected, e.Message);
        }
    }
}
