using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace ILW.CLang
{
    public enum TokKind { Ident, Keyword, Int, String, Punct, End }

    /// <summary>字句 1 つ。Int は文字の定数（'a'）も含む（C では int）。String は UTF-8 のバイト列（最後の 0 は含まない）。</summary>
    public sealed class Token
    {
        public Token(TokKind kind, string text, int line, int col, long value = 0, byte[] bytes = null)
        {
            Kind = kind; Text = text; Line = line; Col = col; Value = value; Bytes = bytes;
        }

        public TokKind Kind { get; }
        public string Text { get; }
        public int Line { get; }
        public int Col { get; }
        public long Value { get; }
        public byte[] Bytes { get; }

        public Token At(int line, int col) => new Token(Kind, Text, line, col, Value, Bytes);
        public bool Is(string punctOrKeyword) => (Kind == TokKind.Punct || Kind == TokKind.Keyword) && Text == punctOrKeyword;
        public override string ToString() => Kind == TokKind.End ? "コードの終わり" : Text;
    }

    /// <summary>
    /// 字句に分け、前処理（#include と #define）をする（設計書 3 章）。
    /// #include は &lt;stdio.h&gt;・&lt;stdlib.h&gt;・&lt;string.h&gt; だけ受け付ける（中身は組み込みの関数）。
    /// #define は「名前 字句の並び」だけ（かっこの付いたマクロ関数は対応しない）。
    /// </summary>
    public sealed class Lexer
    {
        private static readonly string[] Puncts =
        {
            "<<=", ">>=", "...", "->", "++", "--", "<<", ">>", "<=", ">=", "==", "!=", "&&", "||", "+=", "-=", "*=", "/=", "%=", "&=", "|=", "^=",
            "+", "-", "*", "/", "%", "<", ">", "=", "!", "&", "|", "^", "~", "?", ":", ";", ",", ".", "(", ")", "[", "]", "{", "}",
        };

        public static readonly string[] Headers = { "stdio.h", "stdlib.h", "string.h" };

        private readonly string src;
        private int pos;
        private int line = 1;
        private int lineStart;
        private readonly Dictionary<string, List<Token>> macros = new Dictionary<string, List<Token>>();
        private readonly List<Token> output = new List<Token>();

        public HashSet<string> Included { get; } = new HashSet<string>();

        private Lexer(string source) { src = source.Replace("\r\n", "\n").Replace('\r', '\n'); }

        public static List<Token> Tokenize(string source, out HashSet<string> included)
        {
            var lx = new Lexer(source);
            lx.Run();
            included = lx.Included;
            return lx.output;
        }

        private int Col => pos - lineStart + 1;

        private CStop Error(string message, CErrorKind kind = CErrorKind.Syntax) => new CStop(new CDiagnostic(kind, line, Col, message));

        private void Run()
        {
            var atLineStart = true;
            while (true)
            {
                SkipSpaceAndComments(ref atLineStart);
                if (pos >= src.Length) break;
                if (src[pos] == '#')
                {
                    if (!atLineStart) throw Error("# は行の最初に書く（前処理の命令）。");
                    Directive();
                    atLineStart = true;
                    continue;
                }
                atLineStart = false;
                var t = Next();
                Emit(t, new HashSet<string>());
            }
            output.Add(new Token(TokKind.End, "", line, Col));
        }

        private void Emit(Token t, HashSet<string> expanding)
        {
            if (t.Kind == TokKind.Ident && macros.TryGetValue(t.Text, out var body) && !expanding.Contains(t.Text))
            {
                var inner = new HashSet<string>(expanding) { t.Text };
                foreach (var b in body) Emit(b.At(t.Line, t.Col), inner);
                return;
            }
            output.Add(t);
        }

        private void SkipSpaceAndComments(ref bool atLineStart)
        {
            while (pos < src.Length)
            {
                var c = src[pos];
                if (c == '\n') { pos++; line++; lineStart = pos; atLineStart = true; continue; }
                if (c == ' ' || c == '\t' || c == '\f' || c == '\v') { pos++; continue; }
                if (c == '/' && pos + 1 < src.Length && src[pos + 1] == '/')
                {
                    while (pos < src.Length && src[pos] != '\n') pos++;
                    continue;
                }
                if (c == '/' && pos + 1 < src.Length && src[pos + 1] == '*')
                {
                    var startLine = line; var startCol = Col;
                    pos += 2;
                    while (true)
                    {
                        if (pos + 1 >= src.Length) throw new CStop(new CDiagnostic(CErrorKind.Syntax, startLine, startCol, "/* で始まるコメントが */ で閉じていない。"));
                        if (src[pos] == '*' && src[pos + 1] == '/') { pos += 2; break; }
                        if (src[pos] == '\n') { line++; lineStart = pos + 1; }
                        pos++;
                    }
                    continue;
                }
                if (c == '\u3000') throw Error("全角の空白がある（半角の空白にする）。");
                break;
            }
        }

        private void Directive()
        {
            var dLine = line;
            pos++;
            while (pos < src.Length && (src[pos] == ' ' || src[pos] == '\t')) pos++;
            var startName = pos;
            while (pos < src.Length && char.IsLetter(src[pos])) pos++;
            var name = src.Substring(startName, pos - startName);
            var end = src.IndexOf('\n', pos);
            if (end < 0) end = src.Length;
            var rest = StripComment(src.Substring(pos, end - pos)).Trim();
            if (name == "include")
            {
                if (rest.StartsWith("<") && rest.EndsWith(">"))
                {
                    var h = rest.Substring(1, rest.Length - 2).Trim();
                    if (!Headers.Contains(h)) throw Error("#include <" + h + "> は使えない（使えるのは stdio.h・stdlib.h・string.h）。", CErrorKind.Unsupported);
                    Included.Add(h);
                    if (!macros.ContainsKey("NULL")) macros["NULL"] = SubLex("((void *)0)", dLine);
                }
                else throw Error("#include は <stdio.h> の形で書く（自分で作ったファイルは読み込めない）。", CErrorKind.Unsupported);
                pos = end;
                return;
            }
            if (name == "define")
            {
                var k = 0;
                while (k < rest.Length && (char.IsLetterOrDigit(rest[k]) || rest[k] == '_')) k++;
                var macro = rest.Substring(0, k);
                if (macro.Length == 0 || char.IsDigit(macro[0])) throw Error("#define の後に名前を書く。");
                if (k < rest.Length && rest[k] == '(') throw Error("かっこの付いたマクロ（#define " + macro + "(...)）は対応していない。", CErrorKind.Unsupported);
                if (Names.Keywords.Contains(macro) || Names.Unsupported.Contains(macro)) throw Error("キーワード " + macro + " は #define の名前にできない。");
                if (macros.ContainsKey(macro)) throw Error(macro + " は 2 回 #define されている。", CErrorKind.Semantic);
                macros[macro] = SubLex(rest.Substring(k), dLine);
                pos = end;
                return;
            }
            throw Error("#" + name + " は対応していない（使える前処理は #include と #define だけ）。", CErrorKind.Unsupported);
        }

        private static string StripComment(string s)
        {
            var i = s.IndexOf("//", StringComparison.Ordinal);
            var j = s.IndexOf("/*", StringComparison.Ordinal);
            if (j >= 0)
            {
                var close = s.IndexOf("*/", j + 2, StringComparison.Ordinal);
                if (close >= 0) return StripComment(s.Substring(0, j) + " " + s.Substring(close + 2));
                throw new CStop(new CDiagnostic(CErrorKind.Unsupported, 0, 0, "#define の行のコメントは、その行の中で閉じる。"));
            }
            return i >= 0 ? s.Substring(0, i) : s;
        }

        private List<Token> SubLex(string text, int atLine)
        {
            var sub = new Lexer(text) { line = atLine };
            var list = new List<Token>();
            var dummy = false;
            while (true)
            {
                sub.SkipSpaceAndComments(ref dummy);
                if (sub.pos >= sub.src.Length) break;
                var t = sub.Next();
                if (t.Kind == TokKind.Ident && macros.TryGetValue(t.Text, out var body)) list.AddRange(body);
                else list.Add(t);
            }
            return list;
        }

        private Token Next()
        {
            var c = src[pos];
            var col = Col;
            if (char.IsLetter(c) && c < 128 || c == '_')
            {
                var s = pos;
                while (pos < src.Length && (src[pos] < 128 && char.IsLetterOrDigit(src[pos]) || src[pos] == '_')) pos++;
                var word = src.Substring(s, pos - s);
                if (Names.Unsupported.Contains(word))
                    throw new CStop(new CDiagnostic(CErrorKind.Unsupported, line, col, word + " はこの実験室の C では使えない（対応していない機能。使える型は int・char・void・struct とポインタ・配列）。"));
                return new Token(Names.Keywords.Contains(word) ? TokKind.Keyword : TokKind.Ident, word, line, col);
            }
            if (c >= '0' && c <= '9') return Number(col);
            if (c == '\'') return CharLit(col);
            if (c == '"') return StringLit(col);
            foreach (var p in Puncts)
            {
                if (string.CompareOrdinal(src, pos, p, 0, p.Length) == 0)
                {
                    if (p == "...") throw new CStop(new CDiagnostic(CErrorKind.Unsupported, line, col, "... （引数の数が決まっていない関数）は作れない。"));
                    pos += p.Length;
                    return new Token(TokKind.Punct, p, line, col);
                }
            }
            if (c > 127) throw Error("全角の文字「" + c + "」がある。コードは半角の英数字と記号で書く（日本語はコメントと文字列の中だけ）。");
            throw Error("使えない文字「" + c + "」がある。");
        }

        private Token Number(int col)
        {
            var s = pos;
            long v = 0;
            var tooBig = false;
            if (src[pos] == '0' && pos + 1 < src.Length && (src[pos + 1] == 'x' || src[pos + 1] == 'X'))
            {
                pos += 2;
                var ds = pos;
                while (pos < src.Length && Uri.IsHexDigit(src[pos])) { v = v * 16 + Convert.ToInt32(src[pos].ToString(), 16); if (v > int.MaxValue) tooBig = true; pos++; }
                if (pos == ds) throw Error("0x の後に 16 進数の数字が無い。");
            }
            else if (src[pos] == '0')
            {
                pos++;
                while (pos < src.Length && src[pos] >= '0' && src[pos] <= '9')
                {
                    if (src[pos] > '7') throw Error("0 で始まる数は 8 進数なので、8 と 9 は使えない。");
                    v = v * 8 + (src[pos] - '0'); if (v > int.MaxValue) tooBig = true; pos++;
                }
            }
            else
            {
                while (pos < src.Length && src[pos] >= '0' && src[pos] <= '9') { v = v * 10 + (src[pos] - '0'); if (v > int.MaxValue) tooBig = true; pos++; }
            }
            if (pos < src.Length && (char.IsLetter(src[pos]) || src[pos] == '_' || src[pos] == '.'))
                throw new CStop(new CDiagnostic(CErrorKind.Unsupported, line, Col, "数の後ろの「" + src[pos] + "」は使えない（小数・u・L などは対応していない）。"));
            if (tooBig) throw new CStop(new CDiagnostic(CErrorKind.Unsupported, line, col, "数 " + src.Substring(s, pos - s) + " は int の最大 2147483647 より大きい。"));
            return new Token(TokKind.Int, src.Substring(s, pos - s), line, col, v);
        }

        private int Escape()
        {
            pos++;
            if (pos >= src.Length) throw Error("\\ の後が無い。");
            var e = src[pos++];
            switch (e)
            {
                case 'n': return '\n';
                case 't': return '\t';
                case 'r': return '\r';
                case '0': return 0;
                case '\\': return '\\';
                case '\'': return '\'';
                case '"': return '"';
                case 'a': return 7;
                case 'b': return 8;
                case 'f': return 12;
                case 'v': return 11;
                default: throw Error("\\" + e + " という書き方は対応していない。", CErrorKind.Unsupported);
            }
        }

        private Token CharLit(int col)
        {
            var s = pos;
            pos++;
            if (pos >= src.Length || src[pos] == '\n') throw Error("文字の定数が ' で閉じていない。");
            int v;
            if (src[pos] == '\\') v = Escape();
            else
            {
                if (src[pos] > 127) throw Error("文字の定数 '…' に全角の文字は入れられない（半角の 1 文字だけ）。", CErrorKind.Unsupported);
                if (src[pos] == '\'') throw Error("'' の中に文字が無い。");
                v = src[pos++];
            }
            if (pos >= src.Length || src[pos] != '\'') throw Error("文字の定数は ' と ' の間に 1 文字だけ書く。");
            pos++;
            return new Token(TokKind.Int, src.Substring(s, pos - s), line, col, v);
        }

        private Token StringLit(int col)
        {
            var s = pos;
            pos++;
            var bytes = new List<byte>();
            while (true)
            {
                if (pos >= src.Length || src[pos] == '\n') throw new CStop(new CDiagnostic(CErrorKind.Syntax, line, col, "文字列が \" で閉じていない。"));
                var c = src[pos];
                if (c == '"') { pos++; break; }
                if (c == '\\') { bytes.Add((byte)Escape()); continue; }
                var len = char.IsHighSurrogate(c) && pos + 1 < src.Length ? 2 : 1;
                bytes.AddRange(Encoding.UTF8.GetBytes(src.Substring(pos, len)));
                pos += len;
            }
            return new Token(TokKind.String, src.Substring(s, pos - s), line, col, 0, bytes.ToArray());
        }
    }
}
