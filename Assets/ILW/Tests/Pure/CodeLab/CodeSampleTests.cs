using System.Linq;
using ILW.CLang;
using NUnit.Framework;

namespace ILW.Tests.Pure.CodeLab
{
    /// <summary>コード実験室のひな形：止まらないものは gcc と同じ出力、わざと誤りのものは決めた理由で止まる（画面と同じ上限で）。</summary>
    public class CodeSampleTests
    {
        [Test]
        public void ひな形のIDは重ならず_ASCIIのコードだけ()
        {
            Assert.AreEqual(CodeSamples.All.Count, CodeSamples.All.Select(s => s.Id).Distinct().Count());
            foreach (var s in CodeSamples.All)
                Assert.IsTrue(s.Source.All(c => c == '\n' || (c >= 0x20 && c < 0x7F)), s.Id + " に打てない文字がある（Q7：打てるのは ASCII）");
        }

        [Test]
        public void 止まらないひな形は画面と同じ上限で最後まで動く()
        {
            foreach (var s in CodeSamples.All.Where(x => x.Stops == null))
            {
                var r = CRunner.Run(s.Source, null, CLimits.Default);
                Assert.IsTrue(r.Finished, s.Id + "：" + CLangCheck.Describe(r));
                Assert.AreEqual(0, r.ExitCode, s.Id);
                Assert.IsEmpty(r.Notes, s.Id + " にお知らせが出た");
            }
        }

        [Test]
        public void 止まらないひな形はgccと同じ出力()
        {
            CLangCheck.AllSame(CodeSamples.All.Where(x => x.Stops == null).Select(s => new CLangCheck.Program("sample-" + s.Id, s.Source)));
        }

        [Test]
        public void わざと誤りのひな形は決めた理由で止まる()
        {
            var bugs = CodeSamples.All.Where(x => x.Stops != null).ToList();
            Assert.AreEqual(2, bugs.Count);
            foreach (var s in bugs)
            {
                var r = CRunner.Run(s.Source, null, CLimits.Default);
                Assert.IsEmpty(r.CompileErrors, s.Id);
                Assert.IsNotNull(r.RuntimeError, s.Id + " が止まらなかった");
                Assert.AreEqual(s.Stops, r.RuntimeError.Kind, s.Id + "：" + r.RuntimeError);
            }
            Assert.AreEqual(11, CRunner.Run(bugs.Single(b => b.Id == "bug-array").Source, null, CLimits.Default).RuntimeError.Line, "a[i] の行");
        }

        [Test]
        public void 入力の無い画面ではscanfを使うと理由を出して止まる()
        {
            const string src = "#include <stdio.h>\nint main(void)\n{\n    int x;\n    scanf(\"%d\", &x);\n    return 0;\n}\n";
            var r = CRunner.Run(src, null, CLimits.Default);
            Assert.IsNotNull(r.RuntimeError);
            Assert.AreEqual(CErrorKind.Unsupported, r.RuntimeError.Kind);
            Assert.AreEqual(5, r.RuntimeError.Line);
            StringAssert.Contains("scanf", r.RuntimeError.Message);
            // テスト用に入力を渡せば読める（これまでどおり）
            Assert.IsTrue(CRunner.Run(src, "3", CLimits.Default).Finished);
        }

        [Test]
        public void 画面と同じように少しずつ実行しても_一度に実行したのと同じ結果()
        {
            foreach (var s in CodeSamples.All)
            {
                var c = CRunner.Compile(s.Source, CLimits.Default);
                var m = new Machine(c.Program, null, CLimits.Default);
                while (m.Run(2000) == RunState.Running) { }
                var whole = CRunner.Run(s.Source, null, CLimits.Default);
                Assert.AreEqual(whole.Output, m.Output, s.Id);
                Assert.AreEqual(whole.Steps, m.Steps, s.Id);
                Assert.AreEqual(whole.RuntimeError?.ToString(), m.Error?.ToString(), s.Id);
            }
        }
    }
}
