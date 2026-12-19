using System.Collections.Generic;
using System.Linq;
using ILW.CLang;
using NUnit.Framework;

namespace ILW.Tests.Pure.CodeLab
{
    /// <summary>
    /// 1 歩ずつの実行と戻る（設計書 8 章の 4）：進む → 戻る → 進むで同じ状態に戻ること。
    /// どの歩でも、変えたことの記録をたどって戻した状態が、最初から実行し直してその歩まで来た状態と 1 バイトも違わないこと。
    /// 1 歩ずつ実行しても、ふつうに実行したのと同じ結果になること。
    /// </summary>
    public class CLangStepTests
    {
        private static Machine Debug(string source, string input, CLimits limits = null)
        {
            var c = CRunner.Compile(source, limits ?? CLimits.ForTests);
            Assert.IsTrue(c.Ok, string.Join(" / ", c.Errors));
            var m = new Machine(c.Program, input, limits ?? CLimits.ForTests);
            m.StartDebug();
            return m;
        }

        private static void Step(Machine m, StepMode mode = StepMode.Into)
        {
            for (var i = 0; i < 100000 && !m.Advance(mode, 1_000_000); i++) { }
            Assert.IsFalse(m.MidStep);
        }

        /// <summary>最後まで 1 歩ずつ進めて、歩ごとの状態を返す（上限 maxSteps 歩）。</summary>
        private static List<string> Forward(Machine m, int maxSteps)
        {
            var dumps = new List<string> { m.DumpState() };
            while (m.State == RunState.Running && dumps.Count <= maxSteps)
            {
                Step(m);
                dumps.Add(m.DumpState());
            }
            return dumps;
        }

        private static string Check(string name, string source, string input, int maxSteps)
        {
            var m = Debug(source, input);
            var dumps = Forward(m, maxSteps);
            if (m.State != RunState.Running)
            {
                var plain = CRunner.Run(source, input, CLimits.ForTests);
                if (m.Output != plain.Output || m.Error?.ToString() != plain.RuntimeError?.ToString() || (m.State == RunState.Finished && m.ExitCode != plain.ExitCode))
                    return name + "：1 歩ずつ実行した結果が、ふつうの実行と違う。\n" + m.Output + "\n----\n" + plain.Output;
            }
            for (var k = dumps.Count - 2; k >= 0; k--)
            {
                if (!m.Back()) return name + "：" + k + " 歩目へ戻れない";
                if (m.DumpState() != dumps[k]) return name + "：" + k + " 歩目へ戻した状態が違う\n" + Diff(dumps[k], m.DumpState());
            }
            if (m.Back()) return name + "：最初より前へ戻れてしまう";
            for (var k = 1; k < dumps.Count; k++)
            {
                Step(m);
                if (m.DumpState() != dumps[k]) return name + "：戻ってからもう一度進めた " + k + " 歩目の状態が違う\n" + Diff(dumps[k], m.DumpState());
            }
            return null;
        }

        private static string Diff(string a, string b)
        {
            var x = a.Split('\n');
            var y = b.Split('\n');
            for (var i = 0; i < System.Math.Max(x.Length, y.Length); i++)
            {
                var l = i < x.Length ? x[i] : "(なし)";
                var r = i < y.Length ? y[i] : "(なし)";
                if (l != r) return "記録：" + l + "\n戻した：" + r;
            }
            return "";
        }

        [Test]
        public void 小さなプログラムとひな形は_進む戻る進むで同じ状態()
        {
            var programs = CLangPrograms.All().Select(p => (p.Name, p.Source, p.Input))
                .Concat(CodeSamples.All.Select(s => ("sample-" + s.Id, s.Source, (string)null)));
            var bad = programs.Select(p => Check(p.Item1, p.Item2, p.Item3, 3000)).Where(r => r != null).ToList();
            Assert.That(bad, Is.Empty, string.Join("\n\n", bad.Take(5)));
        }

        [Test]
        public void 乱数のプログラムも_進む戻る進むで同じ状態()
        {
            var bad = Enumerable.Range(0, 2).Select(i => Check("乱数 " + i, CLangRandomTests.Bundle(9100UL + (ulong)i, 10), null, 4000)).Where(r => r != null).ToList();
            Assert.That(bad, Is.Empty, string.Join("\n\n", bad));
        }

        [Test]
        public void 一行は呼んだ関数の中で止まらず_一歩は中に入り_戻ったところでも止まる()
        {
            const string src = "#include <stdio.h>\nint sq(int n)\n{\n    return n * n;\n}\nint main(void)\n{\n    int x = sq(3) + 1;\n    printf(\"%d\\n\", x);\n    return 0;\n}\n";
            var m = Debug(src, null);
            Assert.AreEqual(8, m.PausedLine);
            Step(m, StepMode.Into);
            Assert.AreEqual(2, m.Depth, "sq の中");
            Assert.AreEqual(4, m.PausedLine);
            CollectionAssert.Contains(m.LastStepText().ToList(), "sq(3) を呼んだ");
            CollectionAssert.Contains(m.LastStepText().ToList(), "n に 3 を入れた");
            Step(m, StepMode.Into);
            Assert.AreEqual(1, m.Depth);
            Assert.IsTrue(m.JustReturned, "sq から戻ったところで止まる");
            Assert.AreEqual(8, m.PausedLine, "呼んだ式の行");
            CollectionAssert.Contains(m.LastStepText().ToList(), "sq が 9 を返した");
            Step(m, StepMode.Into);
            CollectionAssert.Contains(m.LastStepText().ToList(), "x に 10 を入れた");
            Assert.AreEqual(9, m.PausedLine);

            m.ToStart();
            Assert.AreEqual(8, m.PausedLine);
            Step(m, StepMode.Over);
            Assert.AreEqual(1, m.Depth);
            Assert.AreEqual(9, m.PausedLine, "1 行は次の文まで");
            Assert.IsTrue(m.LastStepText().Any(t => t.Contains("呼んだ関数の中を")));
            Assert.IsTrue(m.Back());
            Assert.AreEqual(8, m.PausedLine, "1 行の戻るは 1 回で、その行の前へ");
            Assert.AreEqual(0, m.BackCount);
        }

        [Test]
        public void 条件と出力とmallocの説明()
        {
            var m = Debug(CodeSamples.All.Single(s => s.Id == "list").Source, null);
            var all = new List<string>();
            while (m.State == RunState.Running) { Step(m); all.AddRange(m.LastStepText()); }
            Assert.IsTrue(all.Any(t => t.StartsWith("malloc(16) で記憶 #")), string.Join("\n", all.Take(30)));
            Assert.IsTrue(all.Any(t => t.StartsWith("条件 p != NULL の値は")), "for の条件");
            Assert.IsTrue(all.Any(t => t.Contains("printf で「NULL\\n」を出力した")));
            Assert.IsTrue(all.Any(t => t.StartsWith("free で #")));
            Assert.IsTrue(all.Any(t => t.StartsWith("読んだ値：") && t.Contains("p->value = ")));
        }

        [Test]
        public void 記憶の図_ローカル変数と配列と呼び出しの積み重ね()
        {
            var m = Debug(CodeSamples.All.Single(s => s.Id == "array").Source, null);
            var v = m.Snapshot();
            Assert.AreEqual(1, v.Frames.Count);
            Assert.AreEqual("main", v.Frames[0].Function);
            var a = v.Frames[0].Vars.Single(b => b.Title == "a");
            Assert.IsTrue(a.Rows[0].All(c => c.Unset && c.Value == "？"), "初期化前は ？");
            Assert.AreEqual(6, a.Rows[0].Count);
            Step(m);
            a = m.Snapshot().Frames[0].Vars.Single(b => b.Title == "a");
            CollectionAssert.AreEqual(new[] { "31", "4", "15", "92", "6", "53" }, a.Rows[0].Select(c => c.Value));
            CollectionAssert.AreEqual(new[] { "[0]", "[1]", "[2]", "[3]", "[4]", "[5]" }, a.Rows[0].Select(c => c.Label));
            Assert.IsTrue(m.LastWrites().Any(w => w.obj == a.Obj), "書いた所を知らせる");

            var r = Debug(CodeSamples.All.Single(s => s.Id == "recursion").Source, null);
            while (r.Depth < 4) Step(r);
            var rv = r.Snapshot();
            CollectionAssert.AreEqual(new[] { "fact", "fact", "fact", "main" }, rv.Frames.Select(f => f.Function));
            Assert.AreEqual(rv.Frames[0].Line, r.PausedLine);
        }

        [Test]
        public void 記憶の図_mallocした構造体は使った形で出し_ポインタは指す先を持つ()
        {
            var m = Debug(CodeSamples.All.Single(s => s.Id == "list").Source, null);
            while (m.Snapshot().Heap.Count < 2 || m.Snapshot().Heap.Any(h => h.Rows[0].Any(c => c.Unset))) Step(m);
            var v = m.Snapshot();
            var first = v.Heap[0];
            CollectionAssert.AreEqual(new[] { "value", "next" }, first.Rows[0].Select(c => c.Label));
            Assert.AreEqual("10", first.Rows[0][0].Value);
            Assert.AreEqual("NULL", first.Rows[0][1].Value);
            var second = v.Heap[1];
            Assert.AreEqual("20", second.Rows[0][0].Value);
            Assert.AreEqual(first.Obj, second.Rows[0][1].TargetObj, "2 つ目の next は 1 つ目を指す");
            Assert.AreEqual("→ #" + first.Obj, second.Rows[0][1].Value);
            StringAssert.Contains("struct node", first.TypeText);
        }

        [Test]
        public void 二次元配列は行ごとに出す()
        {
            const string src = "int main(void)\n{\n    int g[2][3] = {{1, 2, 3}, {4, 5, 6}};\n    return g[1][2];\n}\n";
            var m = Debug(src, null);
            Step(m);
            var g = m.Snapshot().Frames[0].Vars.Single(b => b.Title == "g");
            CollectionAssert.AreEqual(new[] { "[0]", "[1]" }, g.RowLabels);
            CollectionAssert.AreEqual(new[] { "4", "5", "6" }, g.Rows[1].Select(c => c.Value));
        }

        [Test]
        public void 止まったところから戻れる()
        {
            var m = Debug(CodeSamples.All.Single(s => s.Id == "bug-array").Source, null);
            while (m.State == RunState.Running) Step(m);
            Assert.AreEqual(RunState.Stopped, m.State);
            Assert.IsTrue(m.LastStepText().Last().StartsWith("止まった："));
            Assert.IsTrue(m.Back());
            Assert.AreEqual(RunState.Running, m.State);
            Assert.IsNull(m.Error);
            Assert.AreEqual(11, m.PausedLine);
        }

        [Test]
        public void 記録が上限に達したら記録をやめ_戻れないが最後まで同じ結果で動く()
        {
            var limits = new CLimits { MaxHistory = 50 };
            var src = CodeSamples.All.Single(s => s.Id == "loop").Source;
            var m = Debug(src, null, limits);
            while (!m.HistoryFull && m.State == RunState.Running) Step(m);
            Assert.IsTrue(m.HistoryFull);
            Assert.AreEqual(0, m.BackCount);
            Assert.IsFalse(m.Back());
            while (m.RunFree(10000) == RunState.Running) { }
            Assert.AreEqual(CRunner.Run(src, null, CLimits.Default).Output, m.Output);
        }

        [Test]
        public void 一歩の説明の数には上限がある()
        {
            const string src = "#include <stdio.h>\nint main(void)\n{\n    int a[100];\n    int s = 0;\n    for (int i = 0; i < 100; i++) a[i] = i;\n    printf(\"%d\\n\", s);\n    return 0;\n}\n";
            var m = Debug(src, null);
            Step(m);
            Step(m);
            Step(m);
            Assert.LessOrEqual(m.LastStepText().Count, Machine.MaxEventsPerStep + 1);
        }
    }
}
