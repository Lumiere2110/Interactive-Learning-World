using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ILW.CLang;
using NUnit.Framework;

namespace ILW.Tests.Pure.CodeLab
{
    /// <summary>
    /// 同じ C のコードを gcc とコード実験室の仮想機械（ILW.CLang）で実行して、出力と終了コードを比べる（設計書 docs/CODE_LAB_DESIGN.md 8 章）。
    /// gcc が無い PC では Ignore（合格扱いにしない）。
    /// </summary>
    public static class CLangCheck
    {
        public sealed class Program
        {
            public Program(string name, string source, string input = "") { Name = name; Source = source; Input = input; }
            public string Name { get; }
            public string Source { get; }
            public string Input { get; }
        }

        /// <summary>gcc で実行した出力と終了コード（コンパイルできなければ例外）。</summary>
        public static (int code, string output) Gcc(string source, string input)
        {
            var dir = Path.Combine(Path.GetTempPath(), "ilw-clang-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                var src = Path.Combine(dir, "p.c");
                var exe = Path.Combine(dir, "p.exe");
                File.WriteAllText(src, source, new UTF8Encoding(false));
                var (c, _, err) = Exec("gcc", "-std=c99 -O0 -o \"" + exe + "\" \"" + src + "\"", null);
                if (c != 0) throw new InvalidOperationException("gcc でコンパイルできない：\n" + err);
                var (rc, output, _) = Exec(exe, "", input ?? "");
                return (rc, output.Replace("\r\n", "\n"));
            }
            finally
            {
                try { Directory.Delete(dir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
        }

        private static (int, string, string) Exec(string file, string args, string stdin)
        {
            var psi = new ProcessStartInfo(file, args)
            {
                RedirectStandardInput = stdin != null, RedirectStandardOutput = true, RedirectStandardError = true,
                UseShellExecute = false, CreateNoWindow = true, StandardOutputEncoding = new UTF8Encoding(false),
            };
            using (var p = Process.Start(psi))
            {
                var o = p.StandardOutput.ReadToEndAsync();
                var e = p.StandardError.ReadToEndAsync();
                if (stdin != null) { p.StandardInput.Write(stdin); p.StandardInput.Close(); }
                if (!p.WaitForExit(60000)) { p.Kill(); throw new TimeoutException(file + " が 60 秒で終わらなかった。"); }
                return (p.ExitCode, o.Result, e.Result);
            }
        }

        /// <summary>仮想機械で実行した結果（翻訳の誤り・止まった理由も含めて文字にする）。</summary>
        public static CRunResult Mine(string source, string input, CLimits limits = null) => CRunner.Run(source, input, limits ?? CLimits.ForTests);

        public static string Describe(CRunResult r) =>
            r.CompileErrors.Count > 0 ? "翻訳の誤り：" + string.Join(" / ", r.CompileErrors) :
            r.RuntimeError != null ? "止まった：" + r.RuntimeError + "\n出力：" + r.Output : "終了コード " + r.ExitCode + "\n出力：" + r.Output;

        /// <summary>1 つのコードを両方で実行して、違いがあれば説明を返す（一致すれば null）。</summary>
        public static string Compare(Program p)
        {
            (int code, string output) g;
            try { g = Gcc(p.Source, p.Input); }
            catch (Exception ex) { return p.Name + "：" + ex.Message; }
            var m = Mine(p.Source, p.Input);
            if (!m.Finished) return p.Name + "：gcc は終了コード " + g.code + " で終わったが、仮想機械は " + Describe(m);
            if (m.Output != g.output || m.ExitCode != g.code)
                return p.Name + "：結果が違う。\ngcc：終了コード " + g.code + "\n" + g.output + "\n仮想機械：終了コード " + m.ExitCode + "\n" + m.Output;
            return null;
        }

        /// <summary>まとめて比べる（gcc の実行は並べて行う）。違いをすべて並べて失敗にする。</summary>
        public static void AllSame(IEnumerable<Program> programs)
        {
            Lab.Gcc.RequireOrIgnore();
            var list = programs.ToList();
            var results = new string[list.Count];
            Parallel.For(0, list.Count, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount }, i => results[i] = Compare(list[i]));
            var bad = results.Where(r => r != null).ToList();
            Assert.That(bad, Is.Empty, bad.Count + " 個が gcc と違う：\n\n" + string.Join("\n\n", bad.Take(10)));
        }
    }
}
