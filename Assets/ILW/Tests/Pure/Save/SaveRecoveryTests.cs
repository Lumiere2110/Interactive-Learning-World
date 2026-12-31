using System;
using System.IO;
using System.Linq;
using ILW.Learning.Core;
using ILW.Save;
using ILW.Study;
using NUnit.Framework;

namespace ILW.Tests.Pure.Save
{
    /// <summary>読めなかった・退避できなかった・置き換えの途中で落ちた、のどれでも、前の進捗と履歴を上書きで失わない。</summary>
    public class SaveRecoveryTests
    {
        private string dir, path;

        [SetUp]
        public void MakeDirectory()
        {
            dir = Path.Combine(Path.GetTempPath(), "ilw-save-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            path = Path.Combine(dir, "save.json");
        }

        [TearDown]
        public void RemoveDirectory() => Directory.Delete(dir, true);

        private static ProgressRecord Sample()
        {
            var r = new ProgressRecord();
            r.Lesson(LessonId.Parse("math.sets.binary-relation")).Record("properties", true);
            return r;
        }

        private FileStream Lock() => new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        private string[] Aside(string mark) => Directory.GetFiles(dir).Where(f => f.Contains(mark)).ToArray();

        [Test]
        public void 進捗を一時的に読めなかったら_次の保存の前に控えを1つだけ残す()
        {
            new FileSaveStore(path).Save(Sample());
            var original = File.ReadAllText(path);
            var store = new FileSaveStore(path);
            ProgressRecord record;
            using (Lock())
            {
                record = store.Load(out var problems);
                Assert.AreEqual(1, problems.Count);
                Assert.Throws<IOException>(() => store.Save(record), "控えを残せないうちは上書きしない");
            }
            Assert.AreEqual(original, File.ReadAllText(path));
            store.Save(record);
            store.Save(record);
            Assert.AreEqual(original, File.ReadAllText(Aside(".unread-").Single()));
            Assert.AreNotEqual(original, File.ReadAllText(path));
        }

        [Test]
        public void 履歴を一時的に読めなかったら_次の保存の前に控えを1つだけ残す()
        {
            const string original = "{ \"元の\": \"履歴\" }";
            File.WriteAllText(path, original);
            var store = new FileStudyStore(path);
            StudyLog log;
            using (Lock())
            {
                log = store.Load(out var problems);
                Assert.AreEqual(1, problems.Count);
                Assert.Throws<IOException>(() => store.Save(log));
            }
            store.Save(log);
            store.Save(log);
            Assert.AreEqual(original, File.ReadAllText(Aside(".unread-").Single()));
        }

        [Test]
        public void 同じ秒に2回壊れていても_どちらの中身も残る()
        {
            foreach (var text in new[] { "壊れた 1", "壊れた 2", "壊れた 3" })
            {
                File.WriteAllText(path, text);
                var store = new FileSaveStore(path);
                store.Save(store.Load(out var problems));
                CollectionAssert.IsNotEmpty(problems);
            }
            CollectionAssert.AreEquivalent(new[] { "壊れた 1", "壊れた 2", "壊れた 3" }, Aside(".broken-").Select(File.ReadAllText));
        }

        [Test]
        public void 本体を消した後に落ちていたら_書き終えていた一時ファイルから戻す()
        {
            new FileSaveStore(path).Save(Sample());
            var original = File.ReadAllText(path);
            File.Move(path, path + ".tmp");
            var record = new FileSaveStore(path).Load(out var problems);
            CollectionAssert.IsEmpty(problems);
            Assert.AreEqual(original, ProgressSerializer.ToJson(record));
            Assert.IsTrue(File.Exists(path));
        }

        [Test]
        public void 本体があれば_残った一時ファイルは使わない()
        {
            new FileSaveStore(path).Save(Sample());
            var original = File.ReadAllText(path);
            File.WriteAllText(path + ".tmp", "書きかけ");
            var record = new FileSaveStore(path).Load(out var problems);
            CollectionAssert.IsEmpty(problems);
            Assert.AreEqual(original, ProgressSerializer.ToJson(record));
        }

        [Test]
        public void ふつうの保存と読み込みでは_控えを作らない()
        {
            var store = new FileSaveStore(path);
            store.Save(store.Load(out _));
            store.Save(store.Load(out _));
            Assert.AreEqual(1, Directory.GetFiles(dir).Length);
        }
    }
}
