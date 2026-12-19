using System;
using System.Collections.Generic;

namespace ILW.CLang
{
    /// <summary>誤りの種類（設計書 docs/CODE_LAB_DESIGN.md 4・5 章）。</summary>
    public enum CErrorKind
    {
        /// <summary>文法の誤り（; が無い、かっこが合わないなど）。</summary>
        Syntax,
        /// <summary>型・宣言・使い方の誤り（宣言していない変数、int にポインタを入れるなど）。</summary>
        Semantic,
        /// <summary>この実験室の C で扱っていない機能（double・switch など）。</summary>
        Unsupported,
        /// <summary>本物の C では結果が決まらない書き方（未定義動作）を実行しようとした。</summary>
        Undefined,
        /// <summary>安全の上限を超えた（命令の数・呼び出しの深さ・記憶・出力）。</summary>
        Limit,
    }

    /// <summary>誤り 1 つ：種類・行と列（1 から数える。分からなければ 0）・説明の文。</summary>
    public sealed class CDiagnostic
    {
        public CDiagnostic(CErrorKind kind, int line, int col, string message)
        {
            Kind = kind; Line = line; Col = col; Message = message ?? "";
        }

        public CErrorKind Kind { get; }
        public int Line { get; }
        public int Col { get; }
        public string Message { get; }

        public static string KindName(CErrorKind k)
        {
            switch (k)
            {
                case CErrorKind.Syntax: return "文法の誤り";
                case CErrorKind.Semantic: return "書き方の誤り";
                case CErrorKind.Unsupported: return "対応していない機能";
                case CErrorKind.Undefined: return "結果が決まらない処理（未定義動作）";
                default: return "上限";
            }
        }

        public override string ToString() => (Line > 0 ? Line + " 行目" + (Col > 0 ? " " + Col + " 文字目" : "") + "：" : "") + KindName(Kind) + "：" + Message;
    }

    /// <summary>字句・構文の段階で、続けられない誤りが見つかったときに投げる（外には出さず、CDiagnostic にして返す）。</summary>
    internal sealed class CStop : Exception
    {
        public CStop(CDiagnostic d) : base(d.ToString()) { Diagnostic = d; }
        public CDiagnostic Diagnostic { get; }
    }

    /// <summary>安全の上限（設計書 5 章）。テストでは大きくできる。</summary>
    public sealed class CLimits
    {
        /// <summary>1 回の実行で実行する命令の数の上限。</summary>
        public long MaxSteps = 2_000_000;
        /// <summary>呼び出しの深さ（main を 1 段と数える）。</summary>
        public int MaxDepth = 1000;
        /// <summary>記憶の合計（バイト。グローバル＋ローカル＋malloc＋文字列）。</summary>
        public int MaxMemory = 1 << 20;
        /// <summary>1 つの配列・malloc の大きさ（バイト）。</summary>
        public int MaxObject = 64 << 10;
        /// <summary>出力の大きさ（バイト）。</summary>
        public int MaxOutput = 20_000;
        /// <summary>1 歩ずつ見るための記録の数（歩）。超えたら記録をやめる（設計書 5 章）。</summary>
        public int MaxHistory = 200_000;
        /// <summary>コードの行の数。</summary>
        public int MaxLines = 400;
        /// <summary>コードの文字の数。</summary>
        public int MaxChars = 20_000;

        public static CLimits Default => new CLimits();

        /// <summary>テスト用：教材の C の検査（多くのケースを 1 回で実行する）に足りる大きさ。</summary>
        public static CLimits ForTests => new CLimits
        {
            MaxSteps = 2_000_000_000, MaxMemory = 64 << 20, MaxOutput = 64 << 20, MaxLines = 100_000, MaxChars = 10_000_000,
        };
    }

    internal static class Names
    {
        public static readonly HashSet<string> Unsupported = new HashSet<string>
        {
            "float", "double", "long", "short", "unsigned", "signed", "switch", "case", "default", "goto", "typedef", "enum", "union",
            "const", "volatile", "extern", "register", "auto", "inline", "restrict", "_Bool", "_Complex", "_Imaginary",
        };

        public static readonly HashSet<string> Keywords = new HashSet<string>
        {
            "int", "char", "void", "struct", "static", "if", "else", "while", "for", "do", "break", "continue", "return", "sizeof",
        };
    }
}
