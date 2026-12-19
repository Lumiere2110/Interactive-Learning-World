using System.Collections.Generic;

namespace ILW.CLang
{
    /// <summary>仮想機械の命令（設計書 2 章）。A・B・C の意味は命令ごとに下に書く。</summary>
    public enum Op
    {
        /// <summary>数 A を積む。</summary>
        Const,
        /// <summary>NULL を積む。</summary>
        Null,
        /// <summary>大域変数 A の先頭の番地を積む。</summary>
        GAddr,
        /// <summary>今の関数のローカル変数 A の先頭の番地を積む。</summary>
        LAddr,
        /// <summary>文字列リテラル A の先頭の番地を積む。</summary>
        Str,
        /// <summary>番地を降ろし、そこの値を積む（A = 1 char・4 int・8 ポインタ。B = 説明の式の番号、無ければ −1）。</summary>
        Load,
        /// <summary>[番地, 値] を降ろして書き、値を積む（A・B は Load と同じ）。</summary>
        Store,
        /// <summary>[書く先, 元] の番地を降ろし、A バイトを写し、書く先を積む（struct の代入）。</summary>
        Copy,
        /// <summary>番地を降ろし、そこから A バイトを 0 にする（初期化子の残り）。</summary>
        Zero,
        Pop,
        Dup,
        Swap,
        Add, Sub, Mul, Div, Mod, Shl, Shr, BAnd, BOr, BXor, Lt, Le, Gt, Ge, Eq, Ne, Neg, BNot, LNot,
        /// <summary>[ポインタ, 数] → ポインタ ＋ 数 × A（B = 説明の式）。</summary>
        PtrAdd,
        /// <summary>[ポインタ, ポインタ] → 差 ÷ A。</summary>
        PtrDiff,
        /// <summary>[ポインタ, ポインタ] → 比べた結果（A：0 &lt;、1 &lt;=、2 &gt;、3 &gt;=）。</summary>
        PtrCmp,
        /// <summary>[ポインタ, ポインタ] → 等しいか（A：0 ==、1 !=）。</summary>
        PtrEq,
        /// <summary>struct へのポインタを降ろし、メンバー（A バイト先）の番地を積む（B = 説明の式）。NULL・無くなった記憶なら止める。</summary>
        Field,
        /// <summary>値を char に直す（−128〜127 に折り返す。gcc と同じ）。</summary>
        TruncChar,
        Jmp,
        /// <summary>値を降ろし、0（NULL）なら A へ。</summary>
        Jz,
        /// <summary>値を降ろし、0（NULL）でなければ A へ。</summary>
        Jnz,
        /// <summary>番地を降ろし、値を A だけ増やす（B = 種類 1・4・8、C = 1 なら後置で前の値を積む、0 なら新しい値。ポインタは A バイト）。説明の式は Line 表の外：D。</summary>
        IncDec,
        /// <summary>関数 A を、積んだ引数 B 個で呼ぶ（C = 1 なら返す値を使う）。</summary>
        Call,
        /// <summary>組み込みの関数 A（Builtin）を、引数 B 個で呼ぶ（C = 1 なら返す値を使う）。</summary>
        Builtin,
        /// <summary>値を降ろして関数から戻る。</summary>
        Ret,
        /// <summary>値なしで戻る（void の関数）。</summary>
        RetVoid,
        /// <summary>値を返す関数が return せずに終わった（値を使うなら止める）。</summary>
        FallOff,
        /// <summary>文の始まり（行 Line。1 歩ずつの実行と、行ごとの回数に使う）。</summary>
        Stmt,
        /// <summary>ローカル変数 A の宣言：値をまだ入れていない状態にする（ループで入り直したとき）。</summary>
        Decl,
    }

    public struct Instr
    {
        public Op Op;
        public int A;
        public int B;
        public int C;
        public int D;
        public int Line;
        public int Col;

        public override string ToString() => Op + " " + A + " " + B + " " + C + " @" + Line;
    }

    public enum BuiltinFn { Printf, Scanf, Malloc, Free, Putchar, Strlen }

    public sealed class VarInfo
    {
        public VarInfo(string name, CType type, int line) { Name = name; Type = type; Line = line; }
        public string Name { get; }
        public CType Type { get; }
        public int Line { get; }
    }

    public sealed class Function
    {
        public Function(string name, CType type, int line) { Name = name; Type = type; Line = line; }
        public string Name { get; }
        public CType Type { get; }
        public int Line { get; }
        public bool Defined { get; set; }
        public int ParamCount { get; set; }
        public List<VarInfo> Locals { get; } = new List<VarInfo>();
        public List<Instr> Code { get; } = new List<Instr>();
        public CType Returns => Type.Elem;
    }

    /// <summary>翻訳した結果：関数（0 番は大域変数の初期化）・大域変数・文字列リテラル・説明の式の文字列。</summary>
    public sealed class CompiledProgram
    {
        public List<Function> Functions { get; } = new List<Function>();
        public List<VarInfo> Globals { get; } = new List<VarInfo>();
        public List<byte[]> Strings { get; } = new List<byte[]>();
        public List<string> Texts { get; } = new List<string>();
        /// <summary>-> と . で使った struct の型（Field 命令の C が番号）。</summary>
        public List<CType> StructTypes { get; } = new List<CType>();
        public int MainIndex { get; set; } = -1;
        public string[] SourceLines { get; set; }
    }
}
