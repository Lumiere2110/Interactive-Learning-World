using System.Collections.Generic;
using System.Linq;

namespace ILW.CLang
{
    /// <summary>翻訳の結果：命令の並び（誤りがあれば null）と誤りの一覧。</summary>
    public sealed class CompileResult
    {
        public CompiledProgram Program { get; internal set; }
        public List<CDiagnostic> Errors { get; } = new List<CDiagnostic>();
        public bool Ok => Program != null && Errors.Count == 0;
    }

    /// <summary>実行の結果。</summary>
    public sealed class CRunResult
    {
        public List<CDiagnostic> CompileErrors { get; internal set; } = new List<CDiagnostic>();
        /// <summary>実行の途中で止まった理由（最後まで動いたら null）。</summary>
        public CDiagnostic RuntimeError { get; internal set; }
        public string Output { get; internal set; } = "";
        public int ExitCode { get; internal set; }
        public long Steps { get; internal set; }
        public List<string> Notes { get; internal set; } = new List<string>();
        public bool Finished => CompileErrors.Count == 0 && RuntimeError == null;
    }

    /// <summary>C のコードを翻訳して実行する入口（設計書 2 章）。</summary>
    public static class CRunner
    {
        public static CompileResult Compile(string source, CLimits limits = null)
        {
            limits = limits ?? CLimits.Default;
            var r = new CompileResult();
            source = source ?? "";
            var lines = source.Replace("\r\n", "\n").Split('\n');
            if (source.Length > limits.MaxChars || lines.Length > limits.MaxLines)
            {
                r.Errors.Add(new CDiagnostic(CErrorKind.Limit, 0, 0, "コードが長すぎる（" + limits.MaxLines + " 行・" + limits.MaxChars + " 文字まで）。"));
                return r;
            }
            try
            {
                var tokens = Lexer.Tokenize(source, out var included);
                var tu = Parser.Parse(tokens);
                tu.Included = included;
                var prog = Compiler.Compile(tu, r.Errors);
                prog.SourceLines = lines;
                if (r.Errors.Count == 0) r.Program = prog;
            }
            catch (CStop s) { r.Errors.Add(s.Diagnostic); }
            return r;
        }

        /// <summary>翻訳して、終わるか止まるまで実行する。input は scanf が読む文字。</summary>
        public static CRunResult Run(string source, string input = "", CLimits limits = null)
        {
            limits = limits ?? CLimits.Default;
            var c = Compile(source, limits);
            if (!c.Ok) return new CRunResult { CompileErrors = c.Errors };
            var m = new Machine(c.Program, input, limits);
            m.RunToEnd();
            return new CRunResult
            {
                RuntimeError = m.Error, Output = m.Output, ExitCode = m.ExitCode, Steps = m.Steps, Notes = m.Notes.ToList(),
            };
        }
    }
}
