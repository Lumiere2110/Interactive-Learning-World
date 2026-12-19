using System.Collections.Generic;
using System.Linq;

namespace ILW.CLang
{
    /// <summary>
    /// 字句の列から構文木を作る（再帰下降）。文法の誤りは最初の 1 つで止めて、位置と理由を返す。
    /// 対応する範囲は設計書 3 章。かっこの付いた宣言子（関数へのポインタなど）は対応しない。
    /// </summary>
    public sealed class Parser
    {
        private static readonly HashSet<string> AssignOps = new HashSet<string> { "=", "+=", "-=", "*=", "/=", "%=", "<<=", ">>=", "&=", "|=", "^=" };

        private static readonly string[][] BinaryLevels =
        {
            new[] { "||" }, new[] { "&&" }, new[] { "|" }, new[] { "^" }, new[] { "&" }, new[] { "==", "!=" },
            new[] { "<", ">", "<=", ">=" }, new[] { "<<", ">>" }, new[] { "+", "-" }, new[] { "*", "/", "%" },
        };

        private readonly List<Token> toks;
        private int p;
        private readonly Dictionary<string, StructInfo> structs = new Dictionary<string, StructInfo>();

        private Parser(List<Token> tokens) { toks = tokens; }

        public static TranslationUnit Parse(List<Token> tokens)
        {
            var ps = new Parser(tokens);
            var tu = new TranslationUnit();
            while (ps.Peek.Kind != TokKind.End) ps.TopLevel(tu);
            return tu;
        }

        private Token Peek => toks[p];
        private Token PeekAt(int k) => toks[System.Math.Min(p + k, toks.Count - 1)];
        private Token Take() => toks[p++];

        private static CStop Err(Token t, string msg, CErrorKind kind = CErrorKind.Syntax) => new CStop(new CDiagnostic(kind, t.Line, t.Col, msg));

        private Token Expect(string punct, string what = null)
        {
            if (!Peek.Is(punct))
            {
                // 「;」が無いときは、前の字句の行で知らせる（次の行で気づくより分かりやすい）
                if (punct == ";" && p > 0)
                {
                    var prev = toks[p - 1];
                    throw new CStop(new CDiagnostic(CErrorKind.Syntax, prev.Line, prev.Col + prev.Text.Length, "「;」が無い" + (what != null ? "（" + what + "）" : "") + "。"));
                }
                throw Err(Peek, "「" + punct + "」が要る" + (what != null ? "（" + what + "）" : "") + "のに、「" + Peek + "」がある。");
            }
            return Take();
        }

        private bool Accept(string punct)
        {
            if (!Peek.Is(punct)) return false;
            p++;
            return true;
        }

        private bool StartsType(Token t) => t.Kind == TokKind.Keyword && (t.Text == "int" || t.Text == "char" || t.Text == "void" || t.Text == "struct" || t.Text == "static");

        // ---- 宣言 ----

        private CType Specifiers(out bool isStatic, bool allowStatic)
        {
            isStatic = false;
            CType type = null;
            var first = Peek;
            while (Peek.Kind == TokKind.Keyword)
            {
                var t = Peek;
                if (t.Text == "static")
                {
                    if (!allowStatic) throw Err(t, "ここでは static は使えない。");
                    if (isStatic) throw Err(t, "static が 2 回ある。");
                    isStatic = true; p++; continue;
                }
                if (t.Text != "int" && t.Text != "char" && t.Text != "void" && t.Text != "struct") break;
                if (type != null) throw Err(t, "型が 2 つ書いてある（" + type + " と " + t.Text + "）。");
                p++;
                if (t.Text == "int") type = CType.Int;
                else if (t.Text == "char") type = CType.Char;
                else if (t.Text == "void") type = CType.Void;
                else type = StructSpecifier(t);
            }
            if (type == null && isStatic) throw Err(first, "static の後に型が要る。");
            return type;
        }

        private CType StructSpecifier(Token kw)
        {
            string tag;
            if (Peek.Kind == TokKind.Ident) tag = Take().Text;
            else if (Peek.Is("{")) throw Err(Peek, "名前の無い struct は対応していない（struct node { … } のように名前を付ける）。", CErrorKind.Unsupported);
            else throw Err(Peek, "struct の後に名前が要る。");
            if (!structs.TryGetValue(tag, out var info)) structs[tag] = info = new StructInfo(tag);
            if (!Peek.Is("{")) return CType.StructOf(info);
            var open = Take();
            if (info.Complete) throw Err(kw, "struct " + tag + " は 2 回定義されている。", CErrorKind.Semantic);
            while (!Peek.Is("}"))
            {
                if (Peek.Kind == TokKind.End) throw Err(open, "struct " + tag + " の { が } で閉じていない。");
                var ft = Specifiers(out _, false);
                if (ft == null) throw Err(Peek, "struct の中の並びには型を書く。");
                do
                {
                    var d = Declarator(ft, false);
                    if (d.type.Kind == TypeKind.Function) throw Err(d.name, "struct の中に関数は書けない。");
                    if (!d.type.IsComplete) throw Err(d.name, d.type.Kind == TypeKind.Struct && ReferenceEquals(d.type.Struct, info)
                        ? "struct " + tag + " の中に、自分自身は入れられない（ポインタ struct " + tag + " * にする）。"
                        : "大きさの決まっていない型 " + d.type + " は struct の中に置けない。", CErrorKind.Semantic);
                    if (info.Field(d.name.Text) != null) throw Err(d.name, "struct " + tag + " に " + d.name.Text + " が 2 つある。", CErrorKind.Semantic);
                    info.Fields.Add((d.name.Text, d.type, 0));
                } while (Accept(","));
                Expect(";", "struct の並びの終わり");
            }
            Take();
            if (info.Fields.Count == 0) throw Err(open, "struct " + tag + " の中が空。", CErrorKind.Semantic);
            info.Finish();
            return CType.StructOf(info);
        }

        /// <summary>宣言子：* の並び、名前、[ ] や ( ) の並び。abstractOk なら名前を省ける（キャスト・sizeof・プロトタイプの引数）。</summary>
        private (Token name, CType type, List<string> pnames, List<Token> ptoks) Declarator(CType baseType, bool abstractOk)
        {
            var t = baseType;
            while (Accept("*")) t = CType.PointerTo(t);
            Token name = null;
            if (Peek.Kind == TokKind.Ident) name = Take();
            else if (Peek.Is("(") && !abstractOk)
                throw Err(Peek, "かっこの付いた宣言（関数へのポインタ・配列へのポインタなど）は対応していない。", CErrorKind.Unsupported);
            else if (!abstractOk) throw Err(Peek, Peek.Kind == TokKind.Keyword ? "キーワード " + Peek.Text + " は名前に使えない。" : "名前が要るのに、「" + Peek + "」がある。");
            var dims = new List<(Token at, int n)>();
            List<CType> ptypes = null;
            List<string> pnames = null;
            List<Token> ptoks = null;
            while (true)
            {
                if (Peek.Is("["))
                {
                    var at = Take();
                    if (ptypes != null) throw Err(at, "関数は配列を返せない。", CErrorKind.Semantic);
                    if (Accept("]")) { dims.Add((at, -1)); continue; }
                    var e = Conditional();
                    var n = ConstEval(e);
                    if (n <= 0) throw Err(at, "配列の大きさは 1 以上にする（" + n + " になっている）。", CErrorKind.Semantic);
                    Expect("]");
                    dims.Add((at, n));
                    continue;
                }
                if (Peek.Is("(") && name != null && ptypes == null && dims.Count == 0)
                {
                    Take();
                    ptypes = new List<CType>(); pnames = new List<string>(); ptoks = new List<Token>();
                    if (Peek.Is("void") && PeekAt(1).Is(")")) { p += 2; continue; }
                    if (Accept(")")) continue;
                    do
                    {
                        var pt0 = Peek;
                        var ps = Specifiers(out _, false);
                        if (ps == null) throw Err(Peek, "引数には型を書く（例：int x）。");
                        var d = Declarator(ps, true);
                        var pt = d.type;
                        if (pt.Kind == TypeKind.Array) pt = CType.PointerTo(pt.Elem);
                        if (pt.Kind == TypeKind.Function) throw Err(pt0, "関数を引数にすることは対応していない。", CErrorKind.Unsupported);
                        if (pt.IsVoid) throw Err(pt0, "引数の型に void は使えない（引数が無いなら (void) と書く）。", CErrorKind.Semantic);
                        if (pt.Kind == TypeKind.Struct) throw Err(pt0, "struct をそのまま引数にすることは対応していない（ポインタで渡す）。", CErrorKind.Unsupported);
                        ptypes.Add(pt); pnames.Add(d.name?.Text); ptoks.Add(d.name ?? pt0);
                    } while (Accept(","));
                    Expect(")", "引数の並びの終わり");
                    continue;
                }
                break;
            }
            for (var i = dims.Count - 1; i >= 0; i--)
            {
                if (dims[i].n < 0 && i > 0) throw Err(dims[i].at, "大きさを省けるのは、いちばん左の [ ] だけ。", CErrorKind.Semantic);
                if (t.IsVoid) throw Err(dims[i].at, "void の配列は作れない。", CErrorKind.Semantic);
                t = CType.ArrayOf(t, dims[i].n);
            }
            if (ptypes != null)
            {
                if (t.Kind == TypeKind.Struct) throw Err(name, "struct をそのまま返す関数は対応していない（ポインタで返す）。", CErrorKind.Unsupported);
                t = CType.FunctionOf(t, ptypes);
            }
            return (name, t, pnames, ptoks);
        }

        private CType TypeName()
        {
            var at = Peek;
            var s = Specifiers(out _, false);
            if (s == null) throw Err(at, "型が要る。");
            var d = Declarator(s, true);
            if (d.name != null) throw Err(d.name, "ここには名前を書かない（型だけ）。");
            return d.type;
        }

        private void TopLevel(TranslationUnit tu)
        {
            var at = Peek;
            var spec = Specifiers(out var isStatic, true);
            if (spec == null)
            {
                if (Peek.Kind == TokKind.Ident && PeekAt(1).Is("("))
                    throw Err(Peek, "関数 " + Peek.Text + " の前に、返す型（int・void など）を書く。");
                throw Err(Peek, "ここには宣言（型から始まる）か関数の定義を書く。「" + Peek + "」は書けない。");
            }
            if (Accept(";")) return;
            var decls = new List<VarDecl>();
            var first = true;
            do
            {
                var d = Declarator(spec, false);
                if (d.type.Kind == TypeKind.Function)
                {
                    if (first && Peek.Is("{"))
                    {
                        if (d.pnames.Any(n => n == null)) throw Err(d.name, "関数の定義では、引数に名前を付ける。");
                        var body = BlockStmt();
                        tu.Items.Add(new FuncDecl(d.name, d.name.Text, d.type, d.pnames, d.ptoks, body));
                        return;
                    }
                    tu.Items.Add(new FuncDecl(d.name, d.name.Text, d.type, d.pnames, d.ptoks, null));
                }
                else decls.Add(new VarDecl(d.name, d.name.Text, d.type, isStatic, Accept("=") ? Initializer() : null));
                first = false;
            } while (Accept(","));
            Expect(";", "宣言の終わり");
            if (decls.Count > 0) tu.Items.Add(new DeclGroup(at, decls));
        }

        private Init Initializer()
        {
            if (Peek.Is("{"))
            {
                var at = Take();
                var list = new List<Init>();
                while (!Peek.Is("}"))
                {
                    list.Add(Initializer());
                    if (!Accept(",")) break;
                }
                Expect("}", "初期化の { } の終わり");
                if (list.Count == 0) throw Err(at, "{ } の中が空（少なくとも 1 つ値を書く）。", CErrorKind.Semantic);
                return new Init(list, at);
            }
            return new Init(Assignment());
        }

        private DeclGroup LocalDecl()
        {
            var at = Peek;
            var spec = Specifiers(out var isStatic, true);
            if (Accept(";")) return new DeclGroup(at, new List<VarDecl>());
            var decls = new List<VarDecl>();
            do
            {
                var d = Declarator(spec, false);
                if (d.type.Kind == TypeKind.Function) throw Err(d.name, "関数の中で関数を宣言することは対応していない（関数の外に書く）。", CErrorKind.Unsupported);
                decls.Add(new VarDecl(d.name, d.name.Text, d.type, isStatic, Accept("=") ? Initializer() : null));
            } while (Accept(","));
            Expect(";", "宣言の終わり");
            return new DeclGroup(at, decls);
        }

        // ---- 文 ----

        private Block BlockStmt()
        {
            var open = Expect("{");
            var items = new List<Stmt>();
            while (!Peek.Is("}"))
            {
                if (Peek.Kind == TokKind.End) throw Err(open, "{ が } で閉じていない。");
                items.Add(StartsType(Peek) ? LocalDecl() : Statement());
            }
            var close = Take();
            return new Block(open, items, close);
        }

        private Stmt Statement()
        {
            var t = Peek;
            if (t.Is("{")) return BlockStmt();
            if (t.Is(";")) { p++; return new ExprStmt(t, null); }
            if (StartsType(t)) throw Err(t, "宣言は { } の中に直接書く（if や for の後に 1 文だけで書くことはできない）。");
            if (t.Kind == TokKind.Keyword)
            {
                switch (t.Text)
                {
                    case "if":
                    {
                        p++;
                        Expect("(", "if の条件");
                        var c = Expression();
                        Expect(")", "if の条件の終わり");
                        var a = Statement();
                        Stmt b = null;
                        if (Accept("else")) b = Statement();
                        return new If(t, c, a, b);
                    }
                    case "while":
                    {
                        p++;
                        Expect("(", "while の条件");
                        var c = Expression();
                        Expect(")", "while の条件の終わり");
                        return new While(t, c, Statement(), false);
                    }
                    case "do":
                    {
                        p++;
                        var body = Statement();
                        if (!Peek.Is("while")) throw Err(Peek, "do の後の文の次に while ( 条件 ); を書く。");
                        p++;
                        Expect("(", "while の条件");
                        var c = Expression();
                        Expect(")", "while の条件の終わり");
                        Expect(";", "do 〜 while の終わり");
                        return new While(t, c, body, true);
                    }
                    case "for":
                    {
                        p++;
                        Expect("(", "for の ( ; ; )");
                        Stmt init = null;
                        if (StartsType(Peek))
                        {
                            var g = LocalDecl();
                            if (g.Decls.Any(d => d.IsStatic)) throw Err(t, "for の ( ) の中では static は使えない。");
                            init = g;
                        }
                        else if (!Accept(";")) { var e = Expression(); init = new ExprStmt(t, e); Expect(";", "for の 1 つ目の ; "); }
                        var c = Peek.Is(";") ? null : Expression();
                        Expect(";", "for の 2 つ目の ;");
                        var step = Peek.Is(")") ? null : Expression();
                        Expect(")", "for の ( ) の終わり");
                        return new For(t, init, c, step, Statement());
                    }
                    case "break":
                    case "continue":
                        p++;
                        Expect(";");
                        return new Jump(t, t.Text == "break");
                    case "return":
                    {
                        p++;
                        if (Accept(";")) return new Return(t, null);
                        var e = Expression();
                        Expect(";", "return の終わり");
                        return new Return(t, e);
                    }
                    case "else":
                        throw Err(t, "else の前に、対応する if が無い（if の後の文が { } で閉じているか確かめる）。");
                }
            }
            var ex = Expression();
            Expect(";", "文の終わり");
            return new ExprStmt(t, ex);
        }

        // ---- 式 ----

        private Expr Expression()
        {
            var e = Assignment();
            while (Peek.Is(","))
            {
                var at = Take();
                e = new Comma(at, e, Assignment());
            }
            return e;
        }

        private Expr Assignment()
        {
            var lhs = Conditional();
            if (Peek.Kind == TokKind.Punct && AssignOps.Contains(Peek.Text))
            {
                var at = Take();
                return new Assign(at, at.Text, lhs, Assignment());
            }
            return lhs;
        }

        private Expr Conditional()
        {
            var c = BinaryExpr(0);
            if (!Peek.Is("?")) return c;
            var at = Take();
            var a = Expression();
            Expect(":", "? の後の :");
            var b = Conditional();
            return new Cond(at, c, a, b);
        }

        private Expr BinaryExpr(int level)
        {
            if (level >= BinaryLevels.Length) return CastExpr();
            var e = BinaryExpr(level + 1);
            while (Peek.Kind == TokKind.Punct && BinaryLevels[level].Contains(Peek.Text))
            {
                var at = Take();
                e = new Binary(at, at.Text, e, BinaryExpr(level + 1));
            }
            return e;
        }

        private bool IsTypeAfterParen() => Peek.Is("(") && StartsType(PeekAt(1)) && !PeekAt(1).Is("static");

        private Expr CastExpr()
        {
            if (IsTypeAfterParen())
            {
                var at = Take();
                var t = TypeName();
                Expect(")", "キャストの型の終わり");
                if (Peek.Is("{")) throw Err(Peek, "(型){ … } の書き方（複合リテラル）は対応していない。", CErrorKind.Unsupported);
                return new Cast(at, t, CastExpr());
            }
            return UnaryExpr();
        }

        private Expr UnaryExpr()
        {
            var t = Peek;
            if (t.Kind == TokKind.Punct)
            {
                switch (t.Text)
                {
                    case "++":
                    case "--":
                        p++;
                        return new Unary(t, t.Text, UnaryExpr());
                    case "-":
                    case "+":
                    case "!":
                    case "~":
                    case "*":
                    case "&":
                        p++;
                        return new Unary(t, t.Text, CastExpr());
                }
            }
            if (t.Is("sizeof"))
            {
                p++;
                if (IsTypeAfterParen())
                {
                    Take();
                    var ty = TypeName();
                    Expect(")", "sizeof の型の終わり");
                    return new SizeOf(t, ty, null);
                }
                return new SizeOf(t, null, UnaryExpr());
            }
            return PostfixExpr();
        }

        private Expr PostfixExpr()
        {
            var e = Primary();
            while (true)
            {
                var t = Peek;
                if (t.Is("["))
                {
                    p++;
                    var i = Expression();
                    Expect("]", "添字の終わり");
                    e = new Index(t, e, i);
                }
                else if (t.Is("("))
                {
                    if (!(e is Ident id)) throw Err(t, "関数は名前で呼ぶ（関数へのポインタは対応していない）。", CErrorKind.Unsupported);
                    p++;
                    var args = new List<Expr>();
                    if (!Peek.Is(")"))
                    {
                        do args.Add(Assignment()); while (Accept(","));
                    }
                    Expect(")", "関数の呼び出しの終わり");
                    e = new Call(new Token(TokKind.Ident, id.Name, id.Line, id.Col), id.Name, args);
                }
                else if (t.Is(".") || t.Is("->"))
                {
                    p++;
                    if (Peek.Kind != TokKind.Ident) throw Err(Peek, t.Text + " の後にメンバーの名前が要る。");
                    e = new Member(t, e, Take().Text, t.Text == "->");
                }
                else if (t.Is("++") || t.Is("--"))
                {
                    p++;
                    e = new Postfix(t, t.Text, e);
                }
                else return e;
            }
        }

        private Expr Primary()
        {
            var t = Peek;
            switch (t.Kind)
            {
                case TokKind.Ident: p++; return new Ident(t);
                case TokKind.Int: p++; return new IntLit(t, (int)t.Value);
                case TokKind.String:
                {
                    var bytes = new List<byte>();
                    while (Peek.Kind == TokKind.String) bytes.AddRange(Take().Bytes);
                    return new StrLit(t, bytes.ToArray());
                }
                case TokKind.Punct when t.Text == "(":
                {
                    p++;
                    var e = Expression();
                    Expect(")", "かっこの終わり");
                    return e;
                }
                case TokKind.End:
                    throw Err(t, "式の途中でコードが終わっている。");
                default:
                    throw Err(t, "ここには値や変数を書く。「" + t + "」は書けない。");
            }
        }

        /// <summary>配列の大きさなど、数だけでできた式の値。</summary>
        private static int ConstEval(Expr e)
        {
            switch (e)
            {
                case IntLit i: return i.Value;
                case Unary u when u.Op == "-": return checked(-ConstEval(u.Operand));
                case Unary u when u.Op == "+": return ConstEval(u.Operand);
                case Unary u when u.Op == "~": return ~ConstEval(u.Operand);
                case Unary u when u.Op == "!": return ConstEval(u.Operand) == 0 ? 1 : 0;
                case SizeOf s when s.OfType != null && s.OfType.IsComplete: return s.OfType.Size;
                case Cond c: return ConstEval(c.Test) != 0 ? ConstEval(c.Then) : ConstEval(c.Else);
                case Binary b:
                {
                    var l = ConstEval(b.Left);
                    var r = ConstEval(b.Right);
                    try
                    {
                        switch (b.Op)
                        {
                            case "+": return checked(l + r);
                            case "-": return checked(l - r);
                            case "*": return checked(l * r);
                            case "/": if (r == 0) break; return checked(l / r);
                            case "%": if (r == 0) break; return l % r;
                            case "<": return l < r ? 1 : 0;
                            case ">": return l > r ? 1 : 0;
                            case "<=": return l <= r ? 1 : 0;
                            case ">=": return l >= r ? 1 : 0;
                            case "==": return l == r ? 1 : 0;
                            case "!=": return l != r ? 1 : 0;
                            case "&&": return l != 0 && r != 0 ? 1 : 0;
                            case "||": return l != 0 || r != 0 ? 1 : 0;
                        }
                    }
                    catch (System.OverflowException) { }
                    break;
                }
            }
            throw new CStop(new CDiagnostic(CErrorKind.Semantic, e.Line, e.Col, "配列の大きさは数の式（#define した定数を含む）で書く。"));
        }
    }
}
