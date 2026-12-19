using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ILW.Learning.Core;
using ILW.Save;
using NUnit.Framework;

namespace ILW.Tests.Pure.Save
{
    public class ProgressSaveTests
    {
        private static readonly LessonId Lesson = LessonId.Parse("math.sets.binary-relation");

        private static ProgressRecord Sample()
        {
            var record = new ProgressRecord();
            var p = record.Lesson(Lesson);
            p.SetState(new Dictionary<string, ParameterValue>
            {
                { "size", ParameterValue.Integer(3) },
                { "preset", ParameterValue.Choice("custom") },
                { "relation", ParameterValue.Matrix(new[,] { { true, false, true }, { false, false, false }, { false, true, true } }) },
            });
            p.Record("properties", true);
            p.Record("properties", false);
            p.Record("hasse", true);
            record.Lesson(LessonId.Parse("physics.motion.projectile")).Record("x", false);
            return record;
        }

        [Test]
        public void JSONにして読み直すと同じ進捗()
        {
            var json = ProgressSerializer.ToJson(Sample());
            var back = ProgressSerializer.FromJson(json);
            var p = back.Lesson(Lesson);
            Assert.AreEqual(3, p.State["size"].AsInteger);
            Assert.AreEqual("custom", p.State["preset"].AsChoice);
            Assert.AreEqual(Sample().Lesson(Lesson).State["relation"], p.State["relation"]);
            Assert.AreEqual(new ExerciseScore(2, 1), p.Score("properties"));
            Assert.AreEqual(new ExerciseScore(1, 1), p.Score("hasse"));
            Assert.AreEqual(ExerciseScore.Zero, p.Score("equivalence"));
            Assert.AreEqual(2, back.LessonIds.Count);
            Assert.AreEqual(json, ProgressSerializer.ToJson(back), "同じ内容なら同じ文字列（順序が決まっている）");
            StringAssert.Contains("\"matrix\": [\"101\", \"000\", \"011\"]", json, "人が読める形");
        }

        [Test]
        public void 空の進捗も書いて読める()
        {
            var back = ProgressSerializer.FromJson(ProgressSerializer.ToJson(new ProgressRecord()));
            CollectionAssert.IsEmpty(back.LessonIds);
            Assert.IsFalse(back.Has(Lesson));
            Assert.IsNull(back.Lesson(Lesson).State);
        }

        [Test]
        public void おかしな保存データは問題をすべて報告する()
        {
            const string bad = "{\"format\":1,\"lessons\":{" +
                               "\"not an id\":{}," +
                               "\"math.sets.binary-relation\":{\"state\":{\"size\":{\"integer\":2.5},\"relation\":{\"matrix\":[\"10\",\"2\"]},\"preset\":{\"color\":\"red\"}}," +
                               "\"exercises\":{\"a\":{\"attempts\":1,\"correct\":2},\"b\":{\"attempts\":-1,\"correct\":0}},\"extra\":1}}}";
            var e = Assert.Throws<SaveDataException>(() => ProgressSerializer.FromJson(bad));
            Assert.AreEqual(7, e.Problems.Count, string.Join("\n", e.Problems));
            Assert.Throws<SaveDataException>(() => ProgressSerializer.FromJson("{\"format\":2,\"lessons\":{}}"));
            Assert.Throws<SaveDataException>(() => ProgressSerializer.FromJson("壊れた"));
            Assert.Throws<SaveDataException>(() => ProgressSerializer.FromJson("[]"));
        }

        [Test]
        public void 成績は正解数が解いた数を超えない()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new ExerciseScore(1, 2));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ExerciseScore(-1, 0));
            Assert.AreEqual(new ExerciseScore(3, 2), ExerciseScore.Zero.Add(true).Add(false).Add(true));
        }

        // ---------------- ファイル ----------------

        private string dir;

        [SetUp]
        public void MakeDir()
        {
            dir = Path.Combine(Path.GetTempPath(), "ilw-save-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
        }

        [TearDown]
        public void RemoveDir()
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }

        [Test]
        public void ファイルが無ければ空の進捗で問題なし()
        {
            var store = new FileSaveStore(Path.Combine(dir, "sub", "progress.json"));
            var r = store.Load(out var problems);
            CollectionAssert.IsEmpty(problems);
            CollectionAssert.IsEmpty(r.LessonIds);
        }

        [Test]
        public void ファイルに保存して読み直せ_上書きもできる()
        {
            var path = Path.Combine(dir, "sub", "progress.json");
            var store = new FileSaveStore(path);
            store.Save(Sample());
            var r = Sample();
            r.Lesson(Lesson).Record("properties", true);
            store.Save(r);
            var back = store.Load(out var problems);
            CollectionAssert.IsEmpty(problems);
            Assert.AreEqual(new ExerciseScore(3, 2), back.Lesson(Lesson).Score("properties"));
            Assert.IsFalse(File.Exists(path + ".tmp"), "一時ファイルは残らない");
        }

        [Test]
        public void 壊れたファイルは名前を変えて残し_空の進捗と理由を返す()
        {
            var path = Path.Combine(dir, "progress.json");
            File.WriteAllText(path, "{ 壊れている");
            var store = new FileSaveStore(path);
            var r = store.Load(out var problems);
            CollectionAssert.IsEmpty(r.LessonIds);
            Assert.IsTrue(problems.Count >= 2);
            StringAssert.Contains("壊れていた", problems[0]);
            Assert.IsFalse(File.Exists(path));
            var backups = Directory.GetFiles(dir, "progress.json.broken-*");
            Assert.AreEqual(1, backups.Length);
            Assert.AreEqual("{ 壊れている", File.ReadAllText(backups[0]), "元の中身は消さない");
        }

        [Test]
        public void メモリの置き場所はファイルを使わない()
        {
            var m = new MemorySaveStore();
            CollectionAssert.IsEmpty(m.Load(out _).LessonIds);
            m.Save(Sample());
            Assert.AreEqual(1, m.SaveCount);
            Assert.AreEqual(new ExerciseScore(2, 1), m.Load(out var p).Lesson(Lesson).Score("properties"));
            CollectionAssert.IsEmpty(p);
        }
        [Test]
        public void コード実験室で保存したコードも読み直せる_日本語や記号もそのまま()
        {
            var record = Sample();
            const string code = "#include <stdio.h>\n/* 日本語のコメント \"引用\" \\ */\nint main(void) { printf(\"%d\\n\", 1); return 0; }\n";
            record.SetCode("free2", code);
            var json = ProgressSerializer.ToJson(record);
            var back = ProgressSerializer.FromJson(json);
            Assert.AreEqual(code, back.Code("free2"));
            Assert.IsNull(back.Code("free1"));
            Assert.AreEqual(3, back.Lesson(Lesson).State["size"].AsInteger, "教材の進捗も残る");
        }

        [Test]
        public void コードが無ければcodeのキーを書かない_前の版の保存データと同じ形()
        {
            StringAssert.DoesNotContain("\"code\"", ProgressSerializer.ToJson(Sample()));
        }

        [Test]
        public void コードの保存場所は3つだけ_長すぎるコードは保存しない()
        {
            CollectionAssert.AreEqual(new[] { "free1", "free2", "free3" }, ProgressRecord.CodeSlots);
            var r = new ProgressRecord();
            Assert.Throws<ArgumentException>(() => r.SetCode("free4", "x"));
            Assert.Throws<ArgumentException>(() => r.SetCode("free1", new string('a', ProgressRecord.MaxCodeLength + 1)));
            r.SetCode("free1", "x");
            r.SetCode("free1", null);
            Assert.IsNull(r.Code("free1"));
        }

        [Test]
        public void 保存データのコードの不備はすべて集めて出す()
        {
            var json = "{\"format\": 1, \"lessons\": {}, \"code\": {\"free9\": \"x\", \"free1\": 3}}";
            var e = Assert.Throws<SaveDataException>(() => ProgressSerializer.FromJson(json));
            Assert.AreEqual(2, e.Problems.Count, string.Join("\n", e.Problems));
        }

        [Test]
        public void 正解した種類の数は_一度でも正解した種類だけを数える()
        {
            var p = new ProgressRecord().Lesson(LessonId.Parse("info.sort.bubble"));
            Assert.AreEqual(0, p.CorrectKinds(new[] { "a", "b" }));
            p.Record("a", false);
            Assert.AreEqual(0, p.CorrectKinds(new[] { "a", "b" }));
            p.Record("a", true);
            p.Record("a", false);
            Assert.AreEqual(1, p.CorrectKinds(new[] { "a", "b", "a" }), "同じ種類は 1 回だけ数える");
            p.Record("c", true);
            Assert.AreEqual(1, p.CorrectKinds(new[] { "a", "b" }), "数える種類にないものは数えない");
        }
    }
}
