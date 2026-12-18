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
    /// <c>/*@名前:変数?*/</c>（その行の if・while・for の条件を調べるたびに記録。条件が成り立たなかった最後の 1 回も記録する）。
    /// 変数には、構造体の値（<c>t-&gt;value</c>）も書ける（記録する時点で NULL でないこと）。
    /// 表示するときは印を取り除く。テストでは、印の場所に「行の名前・変数の値・配列」を出力する文を差し込んで gcc で実行し、
    /// エンジンの処理の列と一致するかを確かめる。
    /// </summary>
    public sealed class CCode
    {
        private static readonly Regex Marker = new Regex(@"/\*@([a-z]+)(?::((?:[a-z_,]|->)*))?(>|\?)?\*/");

        public sealed class LineMark
        {
            public LineMark(string id, IReadOnlyList<string> vars, bool afterBrace, int line, bool inCondition = false)
            {
                Id = id; Vars = vars; AfterBrace = afterBrace; Line = line; InCondition = inCondition;
            }
            /// <summary>条件を調べるたびに記録する（?）。</summary>
            public bool InCondition { get; }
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
                    marks.Add(new LineMark(m.Groups[1].Value, vars, m.Groups[3].Value == ">", i, m.Groups[3].Value == "?"));
                }
                display.Add(Marker.Replace(raw[i], "").TrimEnd());
            }
            return new CCode(raw, display, marks);
        }

        /// <summary>
        /// 記録用の文を差し込んだコード（テスト用）。各印で 1 行：<c>@名前 変数=値 ... | a[0] a[1] ...</c> を出力する。
        /// 配列は ilw_a・ilw_n（大域変数）を通して出す。
        /// </summary>
        /// <param name="arrayDump">
        /// true：配列 ilw_a を出す記録用の関数を付ける（配列のアルゴリズム）。false：ilw_dump は宣言だけ付け、
        /// 中身を出す関数はテスト用の main（データ構造ごとの harness）が書く。
        /// </param>
        public string Instrumented(bool arrayDump = true)
        {
            var sb = new StringBuilder();
            if (arrayDump)
            {
                sb.Append("#include <stdio.h>\nstatic int *ilw_a; static int ilw_n;\n");
                sb.Append("static void ilw_dump(void) { int k; printf(\" |\"); for (k = 0; k < ilw_n; k++) printf(\" %d\", ilw_a[k]); printf(\"\\n\"); }\n");
            }
            else sb.Append("#include <stdio.h>\n#include <stdlib.h>\nstatic void ilw_dump(void);\n");
            // 条件の中で記録するための関数（値を受け取って出力し、0 を返す。条件の値は変えない）
            foreach (var m in Marks.Where(m => m.InCondition))
                sb.Append("static int ilw_p_" + m.Id + "(" + (m.Vars.Count == 0 ? "void" : string.Join(", ", m.Vars.Select((v, k) => "int ilw_v" + k))) + ") { printf(\"@" + m.Id + "\");" +
                          string.Concat(m.Vars.Select((v, k) => " printf(\" " + v + "=%d\", ilw_v" + k + ");")) + " ilw_dump(); return 0; }\n");
            for (var i = 0; i < Lines.Count; i++)
            {
                var mark = Marks.FirstOrDefault(m => m.Line == i);
                if (mark == null) { sb.Append(Lines[i]).Append('\n'); continue; }
                var probe = "{ printf(\"@" + mark.Id + "\");" + string.Concat(mark.Vars.Select(v => " printf(\" " + v + "=%d\", " + v + ");")) + " ilw_dump(); }";
                if (mark.InCondition)
                {
                    sb.Append(WrapCondition(Lines[i], "ilw_p_" + mark.Id + "(" + string.Join(", ", mark.Vars) + ")", mark.Id)).Append('\n');
                }
                else if (mark.AfterBrace)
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

        /// <summary>行の if・while・for の条件 C を「(probe, C)」に書き換える（for は 2 つ目の ; の前の部分）。</summary>
        public static string WrapCondition(string line, string probe, string id)
        {
            foreach (var head in new[] { "for (", "while (", "if (" })
            {
                var start = line.IndexOf(head, StringComparison.Ordinal);
                if (start < 0) continue;
                var open = start + head.Length - 1;
                var depth = 0;
                var close = -1;
                for (var k = open; k < line.Length; k++)
                {
                    if (line[k] == '(') depth++;
                    else if (line[k] == ')' && --depth == 0) { close = k; break; }
                }
                if (close < 0) break;
                var inner = line.Substring(open + 1, close - open - 1);
                string wrapped;
                if (head == "for (")
                {
                    var parts = inner.Split(';');
                    if (parts.Length != 3) throw new FormatException("印 " + id + "（?）の for の中は 3 つに分けられること。");
                    wrapped = parts[0] + "; (" + probe + ", " + parts[1].Trim() + ");" + parts[2];
                }
                else wrapped = "(" + probe + ", " + inner + ")";
                return line.Substring(0, open + 1) + wrapped + line.Substring(close);
            }
            throw new FormatException("印 " + id + "（?）の行に if・while・for の条件が無い。");
        }
    }
}
