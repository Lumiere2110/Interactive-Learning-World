using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace ILW.Lab.Content
{
    /// <summary>
    /// 行の印の付いた C のコード（設計書 §4.6）。印の書き方は行の終わりのコメント：
    /// <c>/*@名前:変数,変数*/</c>（その行の文の前で記録）・<c>/*@名前:変数&gt;*/</c>（行の終わりの「{」の直後＝繰り返しの中身の始まりで記録）。
    /// 表示するときは印を取り除く。テストでは、印の場所に「行の名前・変数の値・配列」を出力する文を差し込んで gcc で実行し、
    /// エンジンの処理の列と一致するかを確かめる。
    /// </summary>
    public sealed class CCode
    {
        private static readonly Regex Marker = new Regex(@"/\*@([a-z]+)(?::([a-z_,]*))?(>)?\*/");

        public sealed class LineMark
        {
            public LineMark(string id, IReadOnlyList<string> vars, bool afterBrace, int line)
            {
                Id = id; Vars = vars; AfterBrace = afterBrace; Line = line;
            }
            public string Id { get; }
            public IReadOnlyList<string> Vars { get; }
            public bool AfterBrace { get; }
            /// <summary>0 から数えた行の番号。</summary>
            public int Line { get; }
        }

        private CCode(IReadOnlyList<string> raw, IReadOnlyList<string> display, IReadOnlyList<LineMark> marks)
        {
            RawLines = raw; Lines = display; Marks = marks;
        }

        public IReadOnlyList<string> RawLines { get; }
        /// <summary>表示する行（印を取り除き、行の終わりの空白も取る）。</summary>
        public IReadOnlyList<string> Lines { get; }
        public IReadOnlyList<LineMark> Marks { get; }

        public LineMark Mark(string id) => Marks.FirstOrDefault(m => m.Id == id);

        public static CCode Parse(string text)
        {
            if (text == null) throw new ArgumentNullException(nameof(text));
            var raw = text.Replace("\r\n", "\n").TrimEnd('\n').Split('\n');
            var display = new List<string>();
            var marks = new List<LineMark>();
            for (var i = 0; i < raw.Length; i++)
            {
                var m = Marker.Match(raw[i]);
                if (m.Success)
                {
                    var vars = (m.Groups[2].Success ? m.Groups[2].Value : "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                    if (marks.Any(x => x.Id == m.Groups[1].Value)) throw new FormatException("印 " + m.Groups[1].Value + " が2回ある。");
                    marks.Add(new LineMark(m.Groups[1].Value, vars, m.Groups[3].Success, i));
                }
                display.Add(Marker.Replace(raw[i], "").TrimEnd());
            }
            return new CCode(raw, display, marks);
        }

        /// <summary>
        /// 記録用の文を差し込んだコード（テスト用）。各印で 1 行：<c>@名前 変数=値 ... | a[0] a[1] ...</c> を出力する。
        /// 配列は ilw_a・ilw_n（大域変数）を通して出す。
        /// </summary>
        public string Instrumented()
        {
            var sb = new StringBuilder();
            sb.Append("#include <stdio.h>\nstatic int *ilw_a; static int ilw_n;\n");
            sb.Append("static void ilw_dump(void) { int k; printf(\" |\"); for (k = 0; k < ilw_n; k++) printf(\" %d\", ilw_a[k]); printf(\"\\n\"); }\n");
            for (var i = 0; i < Lines.Count; i++)
            {
                var mark = Marks.FirstOrDefault(m => m.Line == i);
                if (mark == null) { sb.Append(Lines[i]).Append('\n'); continue; }
                var probe = "{ printf(\"@" + mark.Id + "\");" + string.Concat(mark.Vars.Select(v => " printf(\" " + v + "=%d\", " + v + ");")) + " ilw_dump(); }";
                if (mark.AfterBrace)
                {
                    if (!Lines[i].EndsWith("{", StringComparison.Ordinal)) throw new FormatException("印 " + mark.Id + "（>）の行は「{」で終わること。");
                    sb.Append(Lines[i]).Append(' ').Append(probe).Append('\n');
                }
                else
                {
                    sb.Append(probe).Append('\n').Append(Lines[i]).Append('\n');
                }
            }
            return sb.ToString();
        }
    }
}
