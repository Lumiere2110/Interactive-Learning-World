using System.Collections.Generic;
using System.IO;
using System.Linq;
using ILW.Algo.Core;
using ILW.CLang;
using ILW.Lab.Content;
using ILW.Lab.Quiz;
using ILW.Learning.Core;
using ILW.Save;
using ILW.Tests.Pure.Lab;
using NUnit.Framework;

namespace ILW.Tests.Pure.CodeLab
{
    /// <summary>
    /// 6e：全部の教材の全部の変種で、教材のコード ＋ 試すための main が、コード実験室の画面と同じ上限で最後まで動き、
    /// gcc と同じ出力になること。変種ごとの保存の場所。
    /// </summary>
    public class LessonProgramTests
    {
        public static IEnumerable<(string id, string variant, string source)> All()
        {
            foreach (var a in AlgorithmCatalog.All)
            {
                var content = CVerifyTests.Content(a);
                foreach (var v in content.Variants)
                {
                    var code = CVerifyTests.LoadCode(a.Id, v.CodeFile);
                    var demo = File.ReadAllText(Path.Combine(CVerifyTests.Dir(a.Id), LessonProgram.DemoFile(v.CodeFile)));
                    yield return (a.Id, v.Id, LessonProgram.Compose(code, demo));
                }
            }
        }

        [Test]
        public void 全部の教材の変種に試すためのmainがあり_印を含まない()
        {
            var all = All().ToList();
            Assert.AreEqual(AlgorithmCatalog.All.Sum(a => a.VariantIds.Count), all.Count);
            Assert.AreEqual(45, all.Count, "教材の変種は 45");
            foreach (var p in all)
            {
                StringAssert.DoesNotContain("/*@", p.source, p.id);
                StringAssert.StartsWith("#include <stdio.h>\n", p.source, p.id);
                StringAssert.Contains("int main(void)", p.source, p.id);
            }
        }

        [Test]
        public void 全部の教材の変種が画面と同じ上限で最後まで動く()
        {
            var bad = new List<string>();
            foreach (var p in All())
            {
                var r = CRunner.Run(p.source, null, CLimits.Default);
                if (!r.Finished || r.ExitCode != 0 || r.Output.Length == 0) bad.Add(p.id + "/" + p.variant + "：" + CLangCheck.Describe(r));
            }
            Assert.That(bad, Is.Empty, string.Join("\n\n", bad));
        }

        [Test]
        public void 全部の教材の変種がgccと同じ出力() =>
            CLangCheck.AllSame(All().Select(p => new CLangCheck.Program(p.id + "/" + p.variant, p.source)));

        [Test]
        public void 一歩ずつ進めても戻れる_バブルソート()
        {
            var src = All().First(p => p.id == "info.sort.bubble" && p.variant == "early").source;
            var m = new Machine(CRunner.Compile(src, CLimits.Default).Program, null, CLimits.Default);
            m.StartDebug();
            var start = m.DumpState();
            while (m.State == RunState.Running) for (var i = 0; i < 100000 && !m.Advance(StepMode.Into, 100000); i++) { }
            Assert.AreEqual(RunState.Finished, m.State);
            m.ToStart();
            Assert.AreEqual(start, m.DumpState());
        }

        [Test]
        public void 教材の変種ごとの保存の場所()
        {
            var id = LessonId.Parse("info.graph.dfs");
            Assert.AreEqual("lesson:info.graph.dfs/matrix.rec", ProgressRecord.LessonCodeSlot(id, "matrix.rec"));
            Assert.IsTrue(ProgressRecord.IsCodeSlot("free2"));
            Assert.IsFalse(ProgressRecord.IsCodeSlot("free4"));
            Assert.IsFalse(ProgressRecord.IsCodeSlot("lesson:info.graph.dfs"));
            Assert.IsFalse(ProgressRecord.IsCodeSlot("lesson:info.graph.dfs/"));
            Assert.IsFalse(ProgressRecord.IsCodeSlot("lesson:nope/basic"));
            Assert.IsFalse(ProgressRecord.IsCodeSlot("lesson:info.graph.dfs/A B"));
            Assert.IsFalse(ProgressRecord.IsCodeSlot("lesson:info.graph.dfs/x/y"));

            var r = new ProgressRecord();
            r.SetCode("lesson:info.sort.bubble/early", "int main(void) { return 0; }\n");
            r.SetCode("free1", "x");
            var back = ProgressSerializer.FromJson(ProgressSerializer.ToJson(r));
            Assert.AreEqual("int main(void) { return 0; }\n", back.Code("lesson:info.sort.bubble/early"));
            Assert.AreEqual("x", back.Code("free1"));
            Assert.Throws<System.ArgumentException>(() => r.SetCode("lesson:bad", "x"));
        }
    }
}
