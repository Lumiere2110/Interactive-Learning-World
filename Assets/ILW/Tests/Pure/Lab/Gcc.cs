using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;

namespace ILW.Tests.Pure.Lab
{
    /// <summary>
    /// テストで C のコードを gcc でコンパイルして実行する（設計書 §4.6。開発する PC だけ）。
    /// gcc が見つからなければ、テストを「未実行」（Ignore）にする：合格扱いにしない。
    /// </summary>
    public static class Gcc
    {
        private static bool? available;

        public static void RequireOrIgnore()
        {
            if (available == null)
            {
                try
                {
                    var p = Process.Start(new ProcessStartInfo("gcc", "--version")
                        { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true });
                    p.WaitForExit(20000);
                    available = p.ExitCode == 0;
                }
                catch (Exception) { available = false; }
            }
            if (available != true) Assert.Ignore("gcc が見つからないので、C のコードの検証は未実行（設計書 §4.6）。");
        }

        /// <summary>
        /// bubble_sort(int a[], int n) を持つ C のコードに、テスト用の main を付けて実行する。
        /// 入力は配列の並び。出力は「各ケースの行の列」と最後の「end | 配列」。
        /// </summary>
        /// <param name="entry">呼ぶ関数の名前（引数は (int a[], int n)）。</param>
        /// <param name="returns">関数が値を返すなら、その値を「ret 値」の行で出す。</param>
        /// <param name="targets">探す値（ケースごと）。null なら関数の引数は (a, n)、あれば (a, n, x)。</param>
        public static List<List<string>> RunSort(string functionSource, IReadOnlyList<int[]> cases, bool instrumented, string entry = "bubble_sort",
            bool returns = false, IReadOnlyList<int> targets = null)
        {
            var sb = new StringBuilder();
            if (!instrumented) sb.Append("#include <stdio.h>\nstatic int *ilw_a; static int ilw_n;\n");
            sb.Append(functionSource).Append('\n');
            sb.Append("#define ENTRY ").Append(entry).Append('\n');
            var call = targets != null ? "ENTRY(a, n, x)" : "ENTRY(a, n)";
            sb.Append(@"
int main(void)
{
    int t, c, n, k, x;
    static int a[4096];
    if (scanf(""%d"", &t) != 1) return 2;
    for (c = 0; c < t; c++) {
        if (scanf(""%d %d"", &n, &x) != 2) return 3;
        for (k = 0; k < n; k++) if (scanf(""%d"", &a[k]) != 1) return 4;
        ilw_a = a; ilw_n = n;
        printf(""case\n"");
        " + (returns ? "printf(\"ret %d\\n\", " + call + ");" : call + ";") + @"
        (void)x;
        printf(""end |"");
        for (k = 0; k < n; k++) printf("" %d"", a[k]);
        printf(""\n"");
    }
    return 0;
}
");
            var dir = Path.Combine(Path.GetTempPath(), "ilw-cverify-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                var src = Path.Combine(dir, "prog.c");
                var exe = Path.Combine(dir, "prog.exe");
                File.WriteAllText(src, sb.ToString(), new UTF8Encoding(false));
                var (code, _, err) = Exec("gcc", "-std=c99 -O0 -Wall -o \"" + exe + "\" \"" + src + "\"", null);
                if (code != 0) Assert.Fail("gcc でコンパイルできない：\n" + err + "\n" + sb);
                var input = new StringBuilder();
                input.Append(cases.Count).Append('\n');
                for (var i = 0; i < cases.Count; i++)
                    input.Append(cases[i].Length).Append(' ').Append(targets != null ? targets[i] : 0).Append(' ').Append(string.Join(" ", cases[i])).Append('\n');
                var (runCode, output, runErr) = Exec(exe, "", input.ToString());
                if (runCode != 0) Assert.Fail("実行に失敗（終了コード " + runCode + "）：" + runErr);
                AlsoVm(sb.ToString(), input.ToString(), output, runCode);
                var result = new List<List<string>>();
                foreach (var line in output.Replace("\r\n", "\n").Split('\n').Where(l => l.Length > 0))
                {
                    if (line == "case") { result.Add(new List<string>()); continue; }
                    result[result.Count - 1].Add(line);
                }
                return result;
            }
            finally
            {
                try { Directory.Delete(dir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
        }

        private static (int code, string stdout, string stderr) Exec(string file, string args, string stdin)
        {
            var psi = new ProcessStartInfo(file, args)
            {
                RedirectStandardInput = stdin != null, RedirectStandardOutput = true, RedirectStandardError = true,
                UseShellExecute = false, CreateNoWindow = true,
            };
            using (var p = Process.Start(psi))
            {
                // 出力を先に読み始める（入力が多いと、入力と出力の両方の管が詰まって止まるため）
                var outTask = p.StandardOutput.ReadToEndAsync();
                var errTask = p.StandardError.ReadToEndAsync();
                if (stdin != null) { p.StandardInput.Write(stdin); p.StandardInput.Close(); }
                if (!p.WaitForExit(60000)) { p.Kill(); Assert.Fail(file + " が 60 秒で終わらなかった。"); }
                return (p.ExitCode, outTask.Result, errTask.Result);
            }
        }

        /// <summary>
        /// データ構造：記録用の文を差し込んだコードと、テスト用の main（harness）をつないで実行する。
        /// 各ケースは操作の並び（種類 × 10000 ＋ 引数1 × 100 ＋ 引数2）。出力は各ケースの行の列（記録の行・ret・end）。
        /// </summary>
        /// <param name="threeArgs">操作の引数を 3 つ書く（グラフの add_edge u v w）。そうでなければ 2 つ。</param>
        public static List<List<string>> RunProgram(string program, IReadOnlyList<int[]> cases, bool threeArgs = false)
        {
            var dir = Path.Combine(Path.GetTempPath(), "ilw-cverify-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                var src = Path.Combine(dir, "prog.c");
                var exe = Path.Combine(dir, "prog.exe");
                File.WriteAllText(src, program, new UTF8Encoding(false));
                var (code, _, err) = Exec("gcc", "-std=c99 -O0 -Wall -o \"" + exe + "\" \"" + src + "\"", null);
                if (code != 0) Assert.Fail("gcc でコンパイルできない：\n" + err + "\n" + program);
                var input = new StringBuilder();
                input.Append(cases.Count).Append('\n');
                foreach (var ops in cases)
                {
                    input.Append(ops.Length);
                    foreach (var op in ops)
                    {
                        input.Append(' ').Append(op / 10000 % 100).Append(' ').Append(op / 100 % 100).Append(' ').Append(op % 100);
                        if (threeArgs) input.Append(' ').Append(op / 1000000);
                    }
                    input.Append('\n');
                }
                var (runCode, output, runErr) = Exec(exe, "", input.ToString());
                if (runCode != 0) Assert.Fail("実行に失敗（終了コード " + runCode + "）：" + runErr);
                AlsoVm(program, input.ToString(), output, runCode);
                var result = new List<List<string>>();
                foreach (var line in output.Replace("\r\n", "\n").Split('\n').Where(l => l.Length > 0))
                {
                    if (line == "case") { result.Add(new List<string>()); continue; }
                    result[result.Count - 1].Add(line);
                }
                return result;
            }
            finally
            {
                try { Directory.Delete(dir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
        }

        /// <summary>
        /// 同じプログラムと入力を、コード実験室の仮想機械（ILW.CLang）でも実行し、gcc と出力・終了コードが一致することを確かめる
        /// （docs/CODE_LAB_DESIGN.md 8 章の 1：教材の C がすべて仮想機械で動くこと）。
        /// </summary>
        private static void AlsoVm(string program, string input, string gccOutput, int gccCode)
        {
            var r = ILW.CLang.CRunner.Run(program, input, ILW.CLang.CLimits.ForTests);
            if (r.CompileErrors.Count > 0) Assert.Fail("仮想機械で翻訳できない：" + string.Join(" / ", r.CompileErrors) + "\n" + program);
            if (r.RuntimeError != null) Assert.Fail("仮想機械が途中で止まった：" + r.RuntimeError + "\n" + program);
            var g = gccOutput.Replace("\r\n", "\n");
            if (r.Output != g || r.ExitCode != gccCode)
            {
                var gl = g.Split('\n'); var ml = r.Output.Split('\n');
                var k = 0;
                while (k < gl.Length && k < ml.Length && gl[k] == ml[k]) k++;
                Assert.Fail("仮想機械の出力が gcc と違う（" + (k + 1) + " 行目）：\ngcc：" + (k < gl.Length ? gl[k] : "（終わり）") + "\n仮想機械：" + (k < ml.Length ? ml[k] : "（終わり）") +
                            "\n終了コード gcc " + gccCode + "・仮想機械 " + r.ExitCode);
            }
        }

        /// <summary>出力の最後の行「end | 1 2 3」から配列を取り出す。</summary>
        public static int[] Output(List<string> caseLines)
        {
            var last = caseLines.Last();
            if (!last.StartsWith("end |", StringComparison.Ordinal)) Assert.Fail("出力の終わりが無い：" + last);
            return last.Substring(5).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray();
        }
    }
}
