using System.Collections.Generic;

namespace ILW.CLang
{
    /// <summary>構文木の節（式・文・宣言）。行と列は、その節の最初の字句の位置。</summary>
    public abstract class Node
    {
        protected Node(Token at) { Line = at.Line; Col = at.Col; }
        public int Line { get; }
        public int Col { get; }
    }

    public abstract class Expr : Node { protected Expr(Token at) : base(at) { } }

    public sealed class IntLit : Expr { public IntLit(Token at, int v) : base(at) { Value = v; } public int Value { get; } }
    public sealed class StrLit : Expr { public StrLit(Token at, byte[] b) : base(at) { Bytes = b; } public byte[] Bytes { get; } }
    public sealed class Ident : Expr { public Ident(Token at) : base(at) { Name = at.Text; } public string Name { get; } }

    /// <summary>前に付く演算子：- + ! ~ * &amp; ++ --（++・-- は前置）。</summary>
    public sealed class Unary : Expr
    {
        public Unary(Token at, string op, Expr e) : base(at) { Op = op; Operand = e; }
        public string Op { get; }
        public Expr Operand { get; }
    }

    /// <summary>後ろに付く ++・--。</summary>
    public sealed class Postfix : Expr
    {
        public Postfix(Token at, string op, Expr e) : base(at) { Op = op; Operand = e; }
        public string Op { get; }
        public Expr Operand { get; }
    }

    public sealed class Binary : Expr
    {
        public Binary(Token at, string op, Expr l, Expr r) : base(at) { Op = op; Left = l; Right = r; }
        public string Op { get; }
        public Expr Left { get; }
        public Expr Right { get; }
    }

    /// <summary>代入（= と +=・-= など）。</summary>
    public sealed class Assign : Expr
    {
        public Assign(Token at, string op, Expr l, Expr r) : base(at) { Op = op; Left = l; Right = r; }
        public string Op { get; }
        public Expr Left { get; }
        public Expr Right { get; }
    }

    public sealed class Cond : Expr
    {
        public Cond(Token at, Expr c, Expr a, Expr b) : base(at) { Test = c; Then = a; Else = b; }
        public Expr Test { get; }
        public Expr Then { get; }
        public Expr Else { get; }
    }

    public sealed class Comma : Expr
    {
        public Comma(Token at, Expr l, Expr r) : base(at) { Left = l; Right = r; }
        public Expr Left { get; }
        public Expr Right { get; }
    }

    public sealed class Call : Expr
    {
        public Call(Token at, string name, List<Expr> args) : base(at) { Name = name; Args = args; }
        public string Name { get; }
        public List<Expr> Args { get; }
    }

    public sealed class Index : Expr
    {
        public Index(Token at, Expr a, Expr i) : base(at) { Array = a; Sub = i; }
        public Expr Array { get; }
        public Expr Sub { get; }
    }

    public sealed class Member : Expr
    {
        public Member(Token at, Expr e, string name, bool arrow) : base(at) { Target = e; Name = name; Arrow = arrow; }
        public Expr Target { get; }
        public string Name { get; }
        public bool Arrow { get; }
    }

    public sealed class Cast : Expr
    {
        public Cast(Token at, CType t, Expr e) : base(at) { To = t; Operand = e; }
        public CType To { get; }
        public Expr Operand { get; }
    }

    /// <summary>sizeof（型 または 式。式は実行しない）。</summary>
    public sealed class SizeOf : Expr
    {
        public SizeOf(Token at, CType t, Expr e) : base(at) { OfType = t; Operand = e; }
        public CType OfType { get; }
        public Expr Operand { get; }
    }

    /// <summary>初期化子：式 1 つ、または { … } の並び。</summary>
    public sealed class Init
    {
        public Init(Expr e) { Expr = e; }
        public Init(List<Init> list, Token at) { List = list; Line = at.Line; Col = at.Col; }
        public Expr Expr { get; }
        public List<Init> List { get; }
        public int Line { get; }
        public int Col { get; }
    }

    public abstract class Stmt : Node { protected Stmt(Token at) : base(at) { } }

    public sealed class VarDecl : Stmt
    {
        public VarDecl(Token at, string name, CType type, bool isStatic, Init init) : base(at) { Name = name; Type = type; IsStatic = isStatic; Initial = init; }
        public string Name { get; }
        public CType Type { get; set; }
        public bool IsStatic { get; }
        public Init Initial { get; }
    }

    /// <summary>宣言の並び（int a, b = 1;）。何も宣言しない struct の定義だけのときは空。</summary>
    public sealed class DeclGroup : Stmt
    {
        public DeclGroup(Token at, List<VarDecl> decls) : base(at) { Decls = decls; }
        public List<VarDecl> Decls { get; }
    }

    public sealed class Block : Stmt
    {
        public Block(Token at, List<Stmt> items, Token close) : base(at) { Items = items; CloseLine = close.Line; }
        public List<Stmt> Items { get; }
        public int CloseLine { get; }
    }

    public sealed class ExprStmt : Stmt { public ExprStmt(Token at, Expr e) : base(at) { Expr = e; } public Expr Expr { get; } }

    public sealed class If : Stmt
    {
        public If(Token at, Expr c, Stmt a, Stmt b) : base(at) { Test = c; Then = a; Else = b; }
        public Expr Test { get; }
        public Stmt Then { get; }
        public Stmt Else { get; }
    }

    public sealed class While : Stmt
    {
        public While(Token at, Expr c, Stmt body, bool doWhile) : base(at) { Test = c; Body = body; DoWhile = doWhile; }
        public Expr Test { get; }
        public Stmt Body { get; }
        public bool DoWhile { get; }
    }

    public sealed class For : Stmt
    {
        public For(Token at, Stmt init, Expr c, Expr step, Stmt body) : base(at) { InitStmt = init; Test = c; Step = step; Body = body; }
        public Stmt InitStmt { get; }
        public Expr Test { get; }
        public Expr Step { get; }
        public Stmt Body { get; }
    }

    public sealed class Jump : Stmt { public Jump(Token at, bool isBreak) : base(at) { IsBreak = isBreak; } public bool IsBreak { get; } }

    public sealed class Return : Stmt { public Return(Token at, Expr e) : base(at) { Value = e; } public Expr Value { get; } }

    /// <summary>関数の定義（Body あり）または宣言（Body が null）。</summary>
    public sealed class FuncDecl : Node
    {
        public FuncDecl(Token at, string name, CType type, List<string> paramNames, List<Token> paramTokens, Block body) : base(at)
        {
            Name = name; Type = type; ParamNames = paramNames; ParamTokens = paramTokens; Body = body;
        }

        public string Name { get; }
        public CType Type { get; }
        public List<string> ParamNames { get; }
        public List<Token> ParamTokens { get; }
        public Block Body { get; }
    }

    public sealed class TranslationUnit
    {
        /// <summary>上から順に：DeclGroup（大域変数）と FuncDecl。</summary>
        public List<Node> Items { get; } = new List<Node>();
        public HashSet<string> Included { get; set; } = new HashSet<string>();
    }
}
