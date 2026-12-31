using System;
using System.IO;
using System.Linq;
using ILW.Save;
using NUnit.Framework;

namespace ILW.Tests.Pure.Quality
{
    using Math = System.Math;
    /// <summary>保存ファイルの障害（途中で切れる・壊れる・一時的に読めない）で、前の記録を失わないか。</summary>
    public class SaveFaultTests
    {
        private string dir, path;

        [SetUp]
        public void MakeDirectory()
        {
            dir = Path.Combine(Path.GetTempPath(), "ilw-qa-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            path = Path.Combine(dir, "progress.json");
        }

        [TearDown]
        public void RemoveDirectory() => Directory.Delete(dir, true);

        private static ProgressRecord Sample()
        {
            var r = new ProgressRecord();
            r.Lesson(ILW.Learning.Core.LessonId.Parse("math.sets.binary-relation")).Record("properties", true);
            return r;
        }

        private bool SomewhereContains(string text) => Directory.GetFiles(dir).Any(f => File.ReadAllText(f) == text);

        [Test]
        public void どこで切れたファイルでも_例外を出さず_中身を捨てない()
        {
            var full = ProgressSerializer.ToJson(Sample());
            for (var length = 0; length < full.Length; length += Math.Max(1, full.Length / 60))
            {
                foreach (var f in Directory.GetFiles(dir)) File.Delete(f);
                var cut = full.Substring(0, length);
                File.WriteAllText(path, cut);
                var store = new FileSaveStore(path);
                var record = store.Load(out var problems);
                Assert.IsNotNull(record, "長さ " + length);
                if (problems.Count > 0)
                {
                    store.Save(record);
                    Assert.IsTrue(SomewhereContains(cut), "長さ " + length + " の壊れたファイルが残っていない");
                }
            }
        }

        [Test]
        public void 書きかけの一時ファイルが残っていても_前の記録を読める()
        {
            var store = new FileSaveStore(path);
            store.Save(Sample());
            File.WriteAllText(path + ".tmp", "{ 書きかけ");
            var before = File.ReadAllText(path);
            var record = store.Load(out var problems);
            CollectionAssert.IsEmpty(problems);
            store.Save(record);
            Assert.AreEqual(before, File.ReadAllText(path));
        }

        [Test]
        [Explicit("既知の不具合 QA-01：読めなかったときに空の進捗で上書きする（docs/CLAUDE_QUALITY_AUDIT.md）")]
        public void 既知の不具合_一時的に読めなかった進捗を_次の保存で失わない()
        {
            new FileSaveStore(path).Save(Sample());
            var original = File.ReadAllText(path);
            var store = new FileSaveStore(path);
            ProgressRecord record;
            using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                record = store.Load(out var problems);
                CollectionAssert.IsNotEmpty(problems, "読めなかったことは知らせる");
            }
            try { store.Save(record); } catch (IOException) { /* 保存を断る直し方でもよい */ }
            Assert.IsTrue(SomewhereContains(original), "元の進捗がどこにも残っていない");
        }
    }
}
