using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace ILW.Lab.Content
{
    /// <summary>
    /// 教材の C のコードを、コード実験室で動かせるプログラムにする（Phase 6e）。
    /// 教材のコード（関数だけ。記録の印 /*@…*/ は取り除いて表示どおりにする）の下に、変種ごとの試すための main
    /// （demo-*.c.txt。教材のコードと同じフォルダ）をつなぐ。main のファイルの頭の #include はプログラムの先頭へ出す。
    /// </summary>
    public static class LessonProgram
    {
        /// <summary>教材のコードのファイル名（code-basic.c.txt）から、試すための main のファイル名（demo-basic.c.txt）。</summary>
        public static string DemoFile(string codeFile)
        {
            if (codeFile == null || !codeFile.StartsWith("code-", StringComparison.Ordinal))
                throw new ArgumentException("教材のコードのファイル名は code- で始まること：" + codeFile);
            return "demo-" + codeFile.Substring("code-".Length);
        }

        public static string Compose(CCode code, string demo)
        {
            if (code == null) throw new ArgumentNullException(nameof(code));
            if (demo == null) throw new ArgumentNullException(nameof(demo));
            var lines = demo.Replace("\r\n", "\n").Split('\n').ToList();
            var includes = new List<string>();
            while (lines.Count > 0 && (lines[0].StartsWith("#include", StringComparison.Ordinal) || lines[0].Trim().Length == 0))
            {
                if (lines[0].Trim().Length > 0) includes.Add(lines[0].TrimEnd());
                lines.RemoveAt(0);
            }
            var sb = new StringBuilder();
            foreach (var i in includes) sb.Append(i).Append('\n');
            if (includes.Count > 0) sb.Append('\n');
            foreach (var l in code.Lines) sb.Append(l).Append('\n');
            sb.Append('\n');
            sb.Append(string.Join("\n", lines).TrimEnd('\n')).Append('\n');
            return sb.ToString();
        }
    }
}
