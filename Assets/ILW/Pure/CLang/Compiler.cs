using System;
using System.Collections.Generic;
using System.Linq;

namespace ILW.CLang
{
    /// <summary>
    /// 構文木を調べて（型・宣言・使い方。設計書 2 章の Checker）、仮想機械の命令に直す（Compiler）。
    /// 2 つを 1 回の走査で行う。誤りは止めずに集める（同じ式で続けて出る誤りは最初の 1 つだけ）。
    /// </summary>
    public sealed class Compiler
    {
        private sealed class Sym
        {
            public int Kind; // 0 大域変数, 1 ローカル変数, 2 関数
            public int Index;
            public CType Type;
        }

        private sealed class Loop
        {
            public readonly List<int> Breaks = new List<int>();
            public readonly List<int> Continues = new List<int>();
        }

        private readonly CompiledProgram prog = new CompiledProgram();
        private readonly List<CDiagnostic> errors = new List<CDiagnostic>();
        private readonly Dictionary<string, Sym> globals = new Dictionary<string, Sym>();
        private readonly List<Dictionary<string, Sym>> scopes = new List<Dictionary<string, Sym>>();
        private readonly List<Loop> loops = new List<Loop>();
        private readonly Dictionary<string, int> calledAt = new Dictionary<string, int>();
        private readonly Dictionary<string, (int line, int col)> calledPos = new Dictionary<string, (int, int)>();
        private HashSet<string> included = new HashSet<string>();
        private Function cur;
        private List<Instr> code;
        private int suppress;

        private Compiler() { }

        public static CompiledProgram Compile(TranslationUnit tu, List<CDiagnostic> errors)
        {
            var c = new Compiler { included = tu.Included };
            var init = new Function("(大域変数の初期化)", CType.FunctionOf(CType.Void, new CType[0]), 0) { Defined = true };
            c.prog.Functions.Add(init);
            foreach (var item in tu.Items)
            {
                try
                {
                    if (item is DeclGroup g) foreach (var d in g.Decls) c.GlobalVar(d);
                    else if (item is FuncDecl f) c.FunctionItem(f);
                }
                catch (CStop s) { c.errors.Add(s.Diagnostic); }
            }
            init.Code.Add(new Instr { Op = Op.RetVoid });
            if (!c.globals.TryGetValue("main", out var main) || main.Kind != 2 || !c.prog.Functions[main.Index].Defined)
                c.errors.Add(new CDiagnostic(CErrorKind.Semantic, 0, 0, "main 関数が無い（int main(void) { … } を書く）。"));
            else
            {
                var mt = c.prog.Functions[main.Index].Type;
                if (mt.Elem.Kind != TypeKind.Int || mt.Params.Count != 0)
                    c.errors.Add(new CDiagnostic(CErrorKind.Semantic, c.prog.Functions[main.Index].Line, 0, "main は int main(void) の形にする。"));
                c.prog.MainIndex = main.Index;
            }
            foreach (var kv in c.calledPos)
            {
                var f = c.prog.Functions[c.globals[kv.Key].Index];
                if (!f.Defined) c.errors.Add(new CDiagnostic(CErrorKind.Semantic, kv.Value.line, kv.Value.col, "関数 " + kv.Key + " は宣言だけで、中身（定義）が無い。"));
            }
            errors.AddRange(c.errors.OrderBy(e => e.Line).ThenBy(e => e.Col));
            return c.prog;
        }

        // ---- 誤り ----

        private void Error(Node at, string msg, CErrorKind kind = CErrorKind.Semantic) => Error(at.Line, at.Col, msg, kind);

        private void Error(int line, int col, string msg, CErrorKind kind = CErrorKind.Semantic)
        {
            if (suppress > 0) return;
            if (errors.Any(e => e.Line == line && e.Col == col)) return;
            errors.Add(new CDiagnostic(kind, line, col, msg));
        }

        private static CStop Stop(Node at, string msg, CErrorKind kind = CErrorKind.Semantic) => new CStop(new CDiagnostic(kind, at.Line, at.Col, msg));

        // ---- 命令 ----

        private int Emit(Op op, Node at, int a = 0, int b = -1, int c = 0, int d = -1)
        {
            code.Add(new Instr { Op = op, A = a, B = b, C = c, D = d, Line = at?.Line ?? 0, Col = at?.Col ?? 0 });
            return code.Count - 1;
        }

        private int Here => code.Count;

        private void Patch(int at, int target)
        {
            var i = code[at];
            i.A = target;
            code[at] = i;
        }

        private int Text(Expr e)
        {
            var s = Printer.Print(e).Replace("((void *)0)", "NULL"); // NULL のマクロ（Lexer）を、書いたとおり NULL と出す
            var k = prog.Texts.IndexOf(s);
            if (k >= 0) return k;
            prog.Texts.Add(s);
            return prog.Texts.Count - 1;
        }

        /// <summary>struct の型の番号（Field 命令の C。malloc した記憶をどの形で使ったかを記憶の図に出すため）。</summary>
        private int StructIndex(CType st)
        {
            var k = prog.StructTypes.IndexOf(st);
            if (k >= 0) return k;
            prog.StructTypes.Add(st);
            return prog.StructTypes.Count - 1;
        }

        private static int KindOf(CType t) => t.Kind == TypeKind.Char ? 1 : t.Kind == TypeKind.Int ? 4 : 8;

        /// <summary>式の型だけを調べる（命令は捨てる。誤りも出さない）。</summary>
        private CType TypeOf(Expr e, bool decay = true)
        {
            var saved = code;
            code = new List<Instr>();
            suppress++;
            try { return decay ? Value(e) : ObjectType(e); }
            catch (CStop) { return null; }
            finally { suppress--; code = saved; }
        }

        private CType ObjectType(Expr e)
        {
            if (e is StrLit s) return CType.ArrayOf(CType.Char, s.Bytes.Length + 1);
            if (IsLvalueShape(e)) return Address(e);
            return Value(e);
        }

        private static bool IsLvalueShape(Expr e) =>
            e is Ident || e is Index || e is Member m && (m.Arrow || IsLvalueShape(m.Target)) || e is Unary u && u.Op == "*";

        // ---- 名前 ----

        private Sym Lookup(string name)
        {
            for (var i = scopes.Count - 1; i >= 0; i--) if (scopes[i].TryGetValue(name, out var s)) return s;
            return globals.TryGetValue(name, out var g) ? g : null;
        }

        private static readonly Dictionary<string, (BuiltinFn fn, string header, CType ret)> Builtins = new Dictionary<string, (BuiltinFn, string, CType)>
        {
            { "printf", (BuiltinFn.Printf, "stdio.h", CType.Int) },
            { "scanf", (BuiltinFn.Scanf, "stdio.h", CType.Int) },
            { "putchar", (BuiltinFn.Putchar, "stdio.h", CType.Int) },
            { "malloc", (BuiltinFn.Malloc, "stdlib.h", CType.VoidPtr) },
            { "free", (BuiltinFn.Free, "stdlib.h", CType.Void) },
            { "strlen", (BuiltinFn.Strlen, "string.h", CType.Int) },
        };

        private static readonly HashSet<string> KnownLibrary = new HashSet<string>
        {
            "puts", "getchar", "gets", "fgets", "fopen", "fclose", "fprintf", "sprintf", "snprintf", "fscanf", "sscanf", "calloc", "realloc", "exit", "abort",
            "atoi", "atol", "rand", "srand", "abs", "qsort", "bsearch", "memset", "memcpy", "memmove", "memcmp", "strcpy", "strncpy", "strcat", "strcmp",
            "strncmp", "strchr", "strstr", "system", "time", "clock", "sqrt", "pow",
        };

        private void Declare(Node at, string name, Sym s)
        {
            if (Builtins.ContainsKey(name) || KnownLibrary.Contains(name)) throw Stop(at, name + " は標準の関数の名前なので、変数や関数の名前に使えない。");
            var scope = scopes.Count > 0 ? scopes[scopes.Count - 1] : globals;
            if (scope.ContainsKey(name)) throw Stop(at, name + " は同じ場所で 2 回宣言されている。");
            scope[name] = s;
        }

        // ---- 大域 ----

        private void GlobalVar(VarDecl d)
        {
            var t = CompleteArray(d);
            CheckObjectType(d, t);
            prog.Globals.Add(new VarInfo(d.Name, t, d.Line));
            var index = prog.Globals.Count - 1;
            Declare(d, d.Name, new Sym { Kind = 0, Index = index, Type = t });
            if (d.Initial != null) StaticInit(d, index, t);
        }

        private CType CompleteArray(VarDecl d)
        {
            var t = d.Type;
            if (t.Kind == TypeKind.Array && t.Length < 0)
            {
                if (d.Initial == null) throw Stop(d, "配列 " + d.Name + " の大きさが無い（[ ] の中に数を書くか、初期化子を付ける）。");
                int n;
                if (d.Initial.List != null) n = d.Initial.List.Count;
                else if (d.Initial.Expr is StrLit s && t.Elem.Kind == TypeKind.Char) n = s.Bytes.Length + 1;
                else throw Stop(d, "配列 " + d.Name + " の初期化は { … } か文字列で書く。");
                t = CType.ArrayOf(t.Elem, n);
                d.Type = t;
            }
            return t;
        }

        private void CheckObjectType(VarDecl d, CType t)
        {
            if (t.IsVoid) throw Stop(d, "void の変数 " + d.Name + " は作れない。");
            if (!t.IsComplete) throw Stop(d, d.Name + " の型 " + t + " は中身（大きさ）が決まっていない。");
            if (t.Size > 64 << 10) throw Stop(d, "変数 " + d.Name + " が大きすぎる（" + t.Size + " バイト。1 つの変数は 65536 バイトまで）。", CErrorKind.Limit);
        }

        /// <summary>大域変数・static のローカル変数の初期化：定数だけ（C の決まり）。初期化の関数（0 番）に命令を足す。</summary>
        private void StaticInit(VarDecl d, int globalIndex, CType t)
        {
            CheckConstInit(d.Initial, t, d.Name);
            var savedCode = code; var savedCur = cur;
            cur = prog.Functions[0];
            code = cur.Code;
            try
            {
                Initialize(d, () => Emit(Op.GAddr, d, globalIndex), t, d.Initial, false);
            }
            finally
            {
                code = savedCode; cur = savedCur;
            }
        }

        private void CheckConstInit(Init init, CType t, string name)
        {
            if (init.List != null) { foreach (var i in init.List) CheckConstInit(i, t.Kind == TypeKind.Array ? t.Elem : t, name); return; }
            var e = init.Expr;
            if (e is StrLit) return;
            if (TryConst(e, out _)) return;
            if (e is Cast c && c.To.IsPointer && TryConst(c.Operand, out var z) && z == 0) return;
            throw Stop(e, "関数の外の変数と static の変数（" + name + "）は、数や文字列などの定数で初期化する（変数や関数の呼び出しは使えない）。");
        }

        private void FunctionItem(FuncDecl f)
        {
            Sym existing = globals.TryGetValue(f.Name, out var ex) ? ex : null;
            if (Builtins.ContainsKey(f.Name) || KnownLibrary.Contains(f.Name)) throw Stop(f, f.Name + " は標準の関数の名前なので、自分の関数の名前に使えない。");
            Function fn;
            if (existing != null)
            {
                if (existing.Kind != 2) throw Stop(f, f.Name + " は変数の名前として使われている。");
                fn = prog.Functions[existing.Index];
                if (!fn.Type.SameAs(f.Type)) throw Stop(f, "関数 " + f.Name + " の型が、前の宣言（" + fn.Type + "）と違う。");
                if (fn.Defined && f.Body != null) throw Stop(f, "関数 " + f.Name + " は 2 回定義されている。");
            }
            else
            {
                if (f.Type.Elem.Kind == TypeKind.Array) throw Stop(f, "関数は配列を返せない。");
                fn = new Function(f.Name, f.Type, f.Line);
                prog.Functions.Add(fn);
                globals[f.Name] = new Sym { Kind = 2, Index = prog.Functions.Count - 1, Type = f.Type };
            }
            if (f.Body == null) return;
            fn.Defined = true;
            cur = fn;
            code = fn.Code;
            fn.Code.Clear();
            fn.Locals.Clear();
            scopes.Clear();
            scopes.Add(new Dictionary<string, Sym>());
            for (var i = 0; i < f.ParamNames.Count; i++)
            {
                var pt = f.Type.Params[i];
                fn.Locals.Add(new VarInfo(f.ParamNames[i], pt, f.ParamTokens[i].Line));
                try { Declare(new IntLit(f.ParamTokens[i], 0), f.ParamNames[i], new Sym { Kind = 1, Index = i, Type = pt }); }
                catch (CStop s) { errors.Add(s.Diagnostic); }
            }
            fn.ParamCount = f.ParamNames.Count;
            BlockBody(f.Body, false);
            var endAt = new IntLit(new Token(TokKind.Punct, "}", f.Body.CloseLine, 1), 0);
            if (fn.Returns.IsVoid) Emit(Op.RetVoid, endAt);
            else if (f.Name == "main") { Emit(Op.Stmt, endAt); Emit(Op.Const, endAt, 0); Emit(Op.Ret, endAt); }
            else Emit(Op.FallOff, endAt);
            scopes.Clear();
            cur = null;
        }

        // ---- 文 ----

        private void BlockBody(Block b, bool newScope)
        {
            if (newScope) scopes.Add(new Dictionary<string, Sym>());
            foreach (var s in b.Items)
            {
                try { Statement(s); }
                catch (CStop st) { errors.Add(st.Diagnostic); }
            }
            if (newScope) scopes.RemoveAt(scopes.Count - 1);
        }

        private void Statement(Stmt s)
        {
            switch (s)
            {
                case Block b: BlockBody(b, true); break;
                case DeclGroup g: foreach (var d in g.Decls) LocalVar(d); break;
                case ExprStmt e:
                    if (e.Expr == null) break;
                    Emit(Op.Stmt, e);
                    FullExpr(e.Expr);
                    Effect(e.Expr);
                    break;
                case If i:
                {
                    Emit(Op.Stmt, i);
                    Condition(i.Test, "if");
                    var jz = Emit(Op.Jz, i, 0, Text(i.Test));
                    Statement(i.Then);
                    if (i.Else != null)
                    {
                        var jmp = Emit(Op.Jmp, i);
                        Patch(jz, Here);
                        Statement(i.Else);
                        Patch(jmp, Here);
                    }
                    else Patch(jz, Here);
                    break;
                }
                case While w when !w.DoWhile:
                {
                    var loop = new Loop();
                    var top = Here;
                    Emit(Op.Stmt, w);
                    Condition(w.Test, "while");
                    var jz = Emit(Op.Jz, w, 0, Text(w.Test));
                    loops.Add(loop);
                    Statement(w.Body);
                    loops.RemoveAt(loops.Count - 1);
                    Emit(Op.Jmp, w, top);
                    Patch(jz, Here);
                    foreach (var k in loop.Breaks) Patch(k, Here);
                    foreach (var k in loop.Continues) Patch(k, top);
                    break;
                }
                case While w:
                {
                    var loop = new Loop();
                    var top = Here;
                    loops.Add(loop);
                    Statement(w.Body);
                    loops.RemoveAt(loops.Count - 1);
                    var cond = Here;
                    Emit(Op.Stmt, w.Test);
                    Condition(w.Test, "do 〜 while");
                    Emit(Op.Jnz, w, top, Text(w.Test));
                    foreach (var k in loop.Breaks) Patch(k, Here);
                    foreach (var k in loop.Continues) Patch(k, cond);
                    break;
                }
                case For f:
                {
                    scopes.Add(new Dictionary<string, Sym>());
                    if (f.InitStmt is DeclGroup g) foreach (var d in g.Decls) LocalVar(d);
                    else if (f.InitStmt is ExprStmt ie) { Emit(Op.Stmt, f); FullExpr(ie.Expr); Effect(ie.Expr); }
                    var loop = new Loop();
                    var top = Here;
                    var jz = -1;
                    if (f.Test != null)
                    {
                        Emit(Op.Stmt, f);
                        Condition(f.Test, "for");
                        jz = Emit(Op.Jz, f, 0, Text(f.Test));
                    }
                    loops.Add(loop);
                    Statement(f.Body);
                    loops.RemoveAt(loops.Count - 1);
                    var step = Here;
                    if (f.Step != null) { Emit(Op.Stmt, f); FullExpr(f.Step); Effect(f.Step); }
                    Emit(Op.Jmp, f, top);
                    if (jz >= 0) Patch(jz, Here);
                    foreach (var k in loop.Breaks) Patch(k, Here);
                    foreach (var k in loop.Continues) Patch(k, step);
                    scopes.RemoveAt(scopes.Count - 1);
                    break;
                }
                case Jump j:
                    if (loops.Count == 0) throw Stop(j, (j.IsBreak ? "break" : "continue") + " はループ（for・while）の中でだけ使える。");
                    Emit(Op.Stmt, j);
                    var jmpAt = Emit(Op.Jmp, j);
                    (j.IsBreak ? loops[loops.Count - 1].Breaks : loops[loops.Count - 1].Continues).Add(jmpAt);
                    break;
                case Return r:
                {
                    Emit(Op.Stmt, r);
                    var rt = cur.Returns;
                    if (r.Value == null)
                    {
                        if (!rt.IsVoid) throw Stop(r, "関数 " + cur.Name + " は " + rt + " を返すので、return の後に値を書く。");
                        Emit(Op.RetVoid, r);
                        break;
                    }
                    if (rt.IsVoid) throw Stop(r, "関数 " + cur.Name + " は void なので、return に値は書けない。");
                    FullExpr(r.Value);
                    var vt = Value(r.Value);
                    Convert(rt, vt, r.Value, "return の値");
                    Emit(Op.Ret, r);
                    break;
                }
                default:
                    throw Stop(s, "この文は対応していない。", CErrorKind.Unsupported);
            }
        }

        private void Condition(Expr e, string what)
        {
            FullExpr(e);
            var t = Value(e);
            if (t == null || !t.IsScalar) throw Stop(e, what + " の条件には数かポインタを書く（" + t + " は使えない）。");
        }

        private void LocalVar(VarDecl d)
        {
            var t = CompleteArray(d);
            CheckObjectType(d, t);
            if (d.IsStatic)
            {
                prog.Globals.Add(new VarInfo(cur.Name + " の " + d.Name, t, d.Line));
                var gi = prog.Globals.Count - 1;
                Declare(d, d.Name, new Sym { Kind = 0, Index = gi, Type = t });
                if (d.Initial != null) StaticInit(d, gi, t);
                return;
            }
            cur.Locals.Add(new VarInfo(d.Name, t, d.Line));
            var slot = cur.Locals.Count - 1;
            Declare(d, d.Name, new Sym { Kind = 1, Index = slot, Type = t });
            Emit(Op.Stmt, d);
            Emit(Op.Decl, d, slot);
            if (d.Initial == null) return;
            if (d.Initial.Expr != null) FullExpr(d.Initial.Expr);
            Initialize(d, () => Emit(Op.LAddr, d, slot), t, d.Initial, true);
        }

        /// <summary>初期化子の値を書く。aggregate（配列・struct）は、足りない分を 0 にする（zeroRest なら先に全体を 0 に）。</summary>
        private void Initialize(Node at, Action pushAddr, CType t, Init init, bool zeroRest)
        {
            if (t.Kind == TypeKind.Array || t.Kind == TypeKind.Struct)
            {
                if (init.Expr is StrLit s && t.Kind == TypeKind.Array && t.Elem.Kind == TypeKind.Char)
                {
                    if (s.Bytes.Length > t.Length) throw Stop(s, "文字列（" + s.Bytes.Length + " 文字）が配列（" + t.Length + " 個）に入りきらない。");
                    if (zeroRest) { pushAddr(); Emit(Op.Zero, at, t.Size); Emit(Op.Pop, at); }
                    for (var i = 0; i < s.Bytes.Length; i++)
                    {
                        pushAddr(); Emit(Op.Const, s, i); Emit(Op.PtrAdd, s, 1);
                        Emit(Op.Const, s, (sbyte)s.Bytes[i]); Emit(Op.Store, s, 1); Emit(Op.Pop, s);
                    }
                    return;
                }
                if (init.Expr != null)
                {
                    if (t.Kind == TypeKind.Struct)
                    {
                        pushAddr();
                        var st = Value(init.Expr);
                        if (st == null || !st.SameAs(t)) throw Stop(init.Expr, "struct " + t.Struct.Tag + " の初期化に " + st + " は使えない。");
                        Emit(Op.Copy, init.Expr, t.Size); Emit(Op.Pop, init.Expr);
                        return;
                    }
                    throw Stop(init.Expr, "配列の初期化は { … } で書く。");
                }
                var list = init.List;
                if (zeroRest) { pushAddr(); Emit(Op.Zero, at, t.Size); Emit(Op.Pop, at); }
                var at2 = new IntLit(new Token(TokKind.Punct, "{", init.Line, init.Col), 0);
                if (t.Kind == TypeKind.Array)
                {
                    if (list.Count > t.Length) throw Stop(at2, "初期化の値が多すぎる（配列の要素は " + t.Length + " 個）。");
                    for (var i = 0; i < list.Count; i++)
                    {
                        var k = i;
                        Initialize(at, () => { pushAddr(); Emit(Op.Const, at, k * t.Elem.Size); Emit(Op.PtrAdd, at, 1); }, t.Elem, list[i], false);
                    }
                }
                else
                {
                    var fields = t.Struct.Fields;
                    if (list.Count > fields.Count) throw Stop(at2, "初期化の値が多すぎる（struct " + t.Struct.Tag + " のメンバーは " + fields.Count + " 個）。");
                    for (var i = 0; i < list.Count; i++)
                    {
                        var off = fields[i].offset;
                        Initialize(at, () => { pushAddr(); Emit(Op.Const, at, off); Emit(Op.PtrAdd, at, 1); }, fields[i].type, list[i], false);
                    }
                }
                return;
            }
            var e = init.Expr;
            if (init.List != null)
            {
                if (init.List.Count != 1 || init.List[0].Expr == null) throw Stop(at, "数やポインタの初期化に { … } は使えない。");
                e = init.List[0].Expr;
            }
            pushAddr();
            var vt = Value(e);
            Convert(t, vt, e, "初期化");
            Emit(Op.Store, e, KindOf(t));
            Emit(Op.Pop, e);
        }

        // ---- 式 ----

        /// <summary>値を使わない式（式文・for の 1 つ目と 3 つ目）。</summary>
        private void Effect(Expr e)
        {
            if (e is Call c) { CallExpr(c, false); return; }
            if (e is Cast k && k.To.IsVoid)
            {
                // (void)x; は「使わない変数」の警告を消す書き方。値は捨てるので読まない（名前があることだけ確かめる）
                if (k.Operand is Ident vid)
                {
                    var s = Lookup(vid.Name);
                    if (s == null) throw Stop(vid, vid.Name + " は宣言されていない。");
                    return;
                }
                Effect(k.Operand);
                return;
            }
            if (e is Comma m) { Effect(m.Left); Effect(m.Right); return; }
            var t = Value(e);
            if (t != null && !t.IsVoid) Emit(Op.Pop, e);
        }

        /// <summary>値を積む。配列は先頭へのポインタ、struct は番地を積む。void なら何も積まない。</summary>
        private CType Value(Expr e)
        {
            switch (e)
            {
                case IntLit i:
                    Emit(Op.Const, i, i.Value);
                    return CType.Int;
                case StrLit s:
                {
                    var bytes = s.Bytes.Concat(new byte[] { 0 }).ToArray();
                    var k = prog.Strings.FindIndex(b => b.SequenceEqual(bytes));
                    if (k < 0) { prog.Strings.Add(bytes); k = prog.Strings.Count - 1; }
                    Emit(Op.Str, s, k);
                    return CType.CharPtr;
                }
                case Ident id:
                {
                    var sym = Lookup(id.Name);
                    if (sym != null && sym.Kind == 2) throw Stop(id, "関数 " + id.Name + " は ( ) を付けて呼ぶ（関数を値として使うことは対応していない）。", CErrorKind.Unsupported);
                    return LoadOf(Address(id), id);
                }
                case Index _:
                case Member _:
                    return LoadOf(Address(e), e);
                case Unary u:
                    return UnaryValue(u);
                case Postfix pf:
                    return IncDec(pf.Operand, pf.Op == "++", true, pf);
                case Binary b:
                    return BinaryValue(b);
                case Assign a:
                    return AssignValue(a);
                case Cond c:
                    return CondValue(c);
                case Comma m:
                    Effect(m.Left);
                    return Value(m.Right);
                case Call call:
                    return CallExpr(call, true);
                case Cast c:
                    return CastValue(c);
                case SizeOf so:
                {
                    var t = so.OfType ?? TypeOf(so.Operand, false);
                    if (t == null) throw Stop(so, "sizeof の中の式に誤りがある。");
                    if (t.Kind == TypeKind.Function || t.IsVoid || !t.IsComplete) throw Stop(so, "sizeof(" + t + ") は使えない（大きさが決まっていない）。");
                    Emit(Op.Const, so, t.Size);
                    return CType.Int;
                }
            }
            throw Stop(e, "この式は対応していない。", CErrorKind.Unsupported);
        }

        private CType LoadOf(CType t, Expr e)
        {
            if (t.Kind == TypeKind.Array) return CType.PointerTo(t.Elem);
            if (t.Kind == TypeKind.Struct) return t;
            if (t.IsVoid) throw Stop(e, "void の値は読めない。");
            Emit(Op.Load, e, KindOf(t), Text(e));
            return t;
        }

        /// <summary>番地を積む（左辺値）。返すのは、その場所の型。</summary>
        private CType Address(Expr e)
        {
            switch (e)
            {
                case Ident id:
                {
                    var sym = Lookup(id.Name);
                    if (sym == null)
                    {
                        if (Builtins.ContainsKey(id.Name) || KnownLibrary.Contains(id.Name)) throw Stop(id, id.Name + " は関数なので ( ) を付けて呼ぶ。");
                        throw Stop(id, id.Name + " は宣言されていない（変数は使う前に int " + id.Name + "; のように宣言する）。");
                    }
                    if (sym.Kind == 2) throw Stop(id, "関数 " + id.Name + " には代入できない。");
                    Emit(sym.Kind == 0 ? Op.GAddr : Op.LAddr, id, sym.Index);
                    return sym.Type;
                }
                case Index ix:
                {
                    var at = Value(ix.Array);
                    var it = Value(ix.Sub);
                    if (at != null && at.IsInteger && it != null && it.IsPointer) { Emit(Op.Swap, ix); var tmp = at; at = it; it = tmp; }
                    if (at == null || !at.IsPointer) throw Stop(ix, Printer.Print(ix.Array) + " は配列でもポインタでもないので [ ] は使えない（型は " + at + "）。");
                    if (it == null || !it.IsInteger) throw Stop(ix.Sub, "添字には数を書く（" + it + " は使えない）。");
                    if (!at.Elem.IsComplete) throw Stop(ix, at.Elem + " の大きさが決まっていないので [ ] は使えない。");
                    Emit(Op.PtrAdd, ix, at.Elem.Size, Text(ix));
                    return at.Elem;
                }
                case Member m:
                {
                    CType st;
                    if (m.Arrow)
                    {
                        var pt = Value(m.Target);
                        if (pt == null || !pt.IsPointer || pt.Elem.Kind != TypeKind.Struct)
                            throw Stop(m, "-> の左には struct へのポインタを書く（" + Printer.Print(m.Target) + " の型は " + pt + "）。" + (pt != null && pt.Kind == TypeKind.Struct ? "struct そのものなら . を使う。" : ""));
                        st = pt.Elem;
                    }
                    else
                    {
                        st = IsLvalueShape(m.Target) ? Address(m.Target) : Value(m.Target);
                        if (st == null || st.Kind != TypeKind.Struct)
                            throw Stop(m, ". の左には struct を書く（" + Printer.Print(m.Target) + " の型は " + st + "）。" + (st != null && st.IsPointer ? "ポインタなら -> を使う。" : ""));
                    }
                    if (!st.Struct.Complete) throw Stop(m, "struct " + st.Struct.Tag + " の中身が定義されていない。");
                    var f = st.Struct.Field(m.Name);
                    if (f == null) throw Stop(m, "struct " + st.Struct.Tag + " に " + m.Name + " というメンバーは無い。");
                    Emit(Op.Field, m, f.Value.offset, Text(m), StructIndex(st));
                    return f.Value.type;
                }
                case Unary u when u.Op == "*":
                {
                    var pt = Value(u.Operand);
                    if (pt == null || !pt.IsPointer) throw Stop(u, "* はポインタにだけ使える（" + Printer.Print(u.Operand) + " の型は " + pt + "）。");
                    if (pt.Elem.IsVoid) throw Stop(u, "void * の指す先は読めない（型を付けたポインタにする）。");
                    return pt.Elem;
                }
            }
            throw Stop(e, Printer.Print(e) + " は場所（変数・配列の要素など）ではないので、代入や & はできない。");
        }

        private CType UnaryValue(Unary u)
        {
            switch (u.Op)
            {
                case "&":
                {
                    if (u.Operand is Ident fid && Lookup(fid.Name)?.Kind == 2) throw Stop(u, "関数へのポインタは対応していない。", CErrorKind.Unsupported);
                    var t = Address(u.Operand);
                    return CType.PointerTo(t);
                }
                case "*":
                    return LoadOf(Address(u), u);
                case "++":
                case "--":
                    return IncDec(u.Operand, u.Op == "++", false, u);
                case "-":
                case "+":
                case "~":
                {
                    var t = Value(u.Operand);
                    if (t == null || !t.IsInteger) throw Stop(u, u.Op + " は数にだけ使える（" + t + " は使えない）。");
                    if (u.Op == "-") Emit(Op.Neg, u);
                    else if (u.Op == "~") Emit(Op.BNot, u);
                    return CType.Int;
                }
                case "!":
                {
                    var t = Value(u.Operand);
                    if (t == null || !t.IsScalar) throw Stop(u, "! は数かポインタにだけ使える。");
                    Emit(Op.LNot, u);
                    return CType.Int;
                }
            }
            throw Stop(u, u.Op + " は対応していない。", CErrorKind.Unsupported);
        }

        private CType IncDec(Expr target, bool inc, bool post, Expr at)
        {
            var t = Address(target);
            if (!t.IsScalar) throw Stop(at, (inc ? "++" : "--") + " は数かポインタの変数にだけ使える（" + t + " は使えない）。");
            if (t.IsPointer && !t.Elem.IsComplete) throw Stop(at, t + " は ++・-- できない（指す先の大きさが決まっていない）。");
            var delta = t.IsPointer ? t.Elem.Size : 1;
            Emit(Op.IncDec, at, inc ? delta : -delta, KindOf(t), post ? 1 : 0, Text(target));
            return t;
        }

        private CType Arith(string op, CType l, CType r, Node at, Expr le, Expr re)
        {
            if (l == null || r == null) throw Stop(at, "式に誤りがある。");
            if (op == "+" || op == "-")
            {
                if (l.IsInteger && r.IsInteger) { Emit(op == "+" ? Op.Add : Op.Sub, at); return CType.Int; }
                if (l.IsPointer && r.IsInteger)
                {
                    if (!l.Elem.IsComplete) throw Stop(at, l + " に数を足し引きできない（指す先の大きさが決まっていない）。");
                    if (op == "-") Emit(Op.Neg, at);
                    Emit(Op.PtrAdd, at, l.Elem.Size, Text(le));
                    return l;
                }
                if (op == "+" && l.IsInteger && r.IsPointer)
                {
                    if (!r.Elem.IsComplete) throw Stop(at, r + " に数を足せない（指す先の大きさが決まっていない）。");
                    Emit(Op.Swap, at);
                    Emit(Op.PtrAdd, at, r.Elem.Size, Text(re));
                    return r;
                }
                if (op == "-" && l.IsPointer && r.IsPointer)
                {
                    if (!l.Elem.SameAs(r.Elem) || !l.Elem.IsComplete) throw Stop(at, "ポインタの引き算は、同じ型のポインタどうしだけ（" + l + " と " + r + "）。");
                    Emit(Op.PtrDiff, at, l.Elem.Size);
                    return CType.Int;
                }
                throw Stop(at, l + " " + op + " " + r + " は計算できない。");
            }
            if (!l.IsInteger || !r.IsInteger) throw Stop(at, op + " は数どうしにだけ使える（" + l + " " + op + " " + r + "）。");
            switch (op)
            {
                case "*": Emit(Op.Mul, at); break;
                case "/": Emit(Op.Div, at); break;
                case "%": Emit(Op.Mod, at); break;
                case "<<": Emit(Op.Shl, at); break;
                case ">>": Emit(Op.Shr, at); break;
                case "&": Emit(Op.BAnd, at); break;
                case "|": Emit(Op.BOr, at); break;
                case "^": Emit(Op.BXor, at); break;
                default: throw Stop(at, op + " は対応していない。", CErrorKind.Unsupported);
            }
            return CType.Int;
        }

        private CType BinaryValue(Binary b)
        {
            if (b.Op == "&&" || b.Op == "||")
            {
                var lt = Value(b.Left);
                if (lt == null || !lt.IsScalar) throw Stop(b.Left, b.Op + " の左には数かポインタを書く。");
                var j1 = Emit(b.Op == "&&" ? Op.Jz : Op.Jnz, b);
                var rt = Value(b.Right);
                if (rt == null || !rt.IsScalar) throw Stop(b.Right, b.Op + " の右には数かポインタを書く。");
                var j2 = Emit(b.Op == "&&" ? Op.Jz : Op.Jnz, b);
                Emit(Op.Const, b, b.Op == "&&" ? 1 : 0);
                var jEnd = Emit(Op.Jmp, b);
                Patch(j1, Here); Patch(j2, Here);
                Emit(Op.Const, b, b.Op == "&&" ? 0 : 1);
                Patch(jEnd, Here);
                return CType.Int;
            }
            if (b.Op == "==" || b.Op == "!=" || b.Op == "<" || b.Op == "<=" || b.Op == ">" || b.Op == ">=")
            {
                var lt0 = TypeOf(b.Left);
                var rt0 = TypeOf(b.Right);
                var lt = lt0 != null && lt0.IsInteger && rt0 != null && rt0.IsPointer && IsNullConst(b.Left) ? NullValue(b.Left) : Value(b.Left);
                var rt = rt0 != null && rt0.IsInteger && lt != null && lt.IsPointer && IsNullConst(b.Right) ? NullValue(b.Right) : Value(b.Right);
                if (lt == null || rt == null) throw Stop(b, "式に誤りがある。");
                if (lt.IsInteger && rt.IsInteger)
                {
                    Emit(b.Op == "==" ? Op.Eq : b.Op == "!=" ? Op.Ne : b.Op == "<" ? Op.Lt : b.Op == "<=" ? Op.Le : b.Op == ">" ? Op.Gt : Op.Ge, b);
                    return CType.Int;
                }
                if (lt.IsPointer && rt.IsPointer)
                {
                    if (!(lt.Elem.SameAs(rt.Elem) || lt.Elem.IsVoid || rt.Elem.IsVoid))
                        throw Stop(b, "型の違うポインタは比べられない（" + lt + " と " + rt + "）。");
                    if (b.Op == "==" || b.Op == "!=") Emit(Op.PtrEq, b, b.Op == "==" ? 0 : 1);
                    else Emit(Op.PtrCmp, b, b.Op == "<" ? 0 : b.Op == "<=" ? 1 : b.Op == ">" ? 2 : 3);
                    return CType.Int;
                }
                throw Stop(b, lt + " と " + rt + " は比べられない（ポインタと比べられる数は NULL だけ）。");
            }
            var l = Value(b.Left);
            var r = Value(b.Right);
            return Arith(b.Op, l, r, b, b.Left, b.Right);
        }

        private CType NullValue(Expr e)
        {
            Emit(Op.Null, e);
            return CType.VoidPtr;
        }

        private CType AssignValue(Assign a)
        {
            var lt = TypeOf(a.Left, false);
            if (lt != null && lt.Kind == TypeKind.Array) throw Stop(a, "配列 " + Printer.Print(a.Left) + " にはまとめて代入できない（要素ごとに代入する）。");
            var t = Address(a.Left);
            if (a.Op == "=")
            {
                if (t.Kind == TypeKind.Struct)
                {
                    var st = Value(a.Right);
                    if (st == null || !st.SameAs(t)) throw Stop(a, "struct " + t.Struct.Tag + " に " + st + " は代入できない。");
                    Emit(Op.Copy, a, t.Size);
                    return t;
                }
                var rt0 = TypeOf(a.Right);
                var rt = t.IsPointer && rt0 != null && rt0.IsInteger && IsNullConst(a.Right) ? NullValue(a.Right) : Value(a.Right);
                Convert(t, rt, a.Right, "代入");
                Emit(Op.Store, a, KindOf(t), Text(a.Left));
                return t;
            }
            if (!t.IsScalar) throw Stop(a, a.Op + " は数かポインタの変数にだけ使える。");
            Emit(Op.Dup, a);
            Emit(Op.Load, a, KindOf(t), Text(a.Left));
            var r = Value(a.Right);
            var op = a.Op.Substring(0, a.Op.Length - 1);
            var res = Arith(op, t, r, a, a.Left, a.Right);
            Convert(t, res, null, "代入");
            Emit(Op.Store, a, KindOf(t), Text(a.Left));
            return t;
        }

        private CType CondValue(Cond c)
        {
            var tt = TypeOf(c.Then);
            var et = TypeOf(c.Else);
            if (tt == null || et == null) { Value(c.Then); Value(c.Else); throw Stop(c, "式に誤りがある。"); }
            CType result;
            if (tt.IsInteger && et.IsInteger) result = CType.Int;
            else if (tt.IsVoid && et.IsVoid) result = CType.Void;
            else if (tt.IsPointer && et.IsPointer && (tt.Elem.SameAs(et.Elem) || tt.Elem.IsVoid || et.Elem.IsVoid)) result = tt.Elem.IsVoid ? et : tt;
            else if (tt.IsPointer && et.IsInteger && IsNullConst(c.Else)) result = tt;
            else if (et.IsPointer && tt.IsInteger && IsNullConst(c.Then)) result = et;
            else if (tt.Kind == TypeKind.Struct && tt.SameAs(et)) result = tt;
            else throw Stop(c, "? : の 2 つの値の型が合わない（" + tt + " と " + et + "）。");
            var ct = Value(c.Test);
            if (ct == null || !ct.IsScalar) throw Stop(c.Test, "? の前には数かポインタの条件を書く。");
            var jz = Emit(Op.Jz, c, 0, Text(c.Test));
            Branch(c.Then, tt, result);
            var jmp = Emit(Op.Jmp, c);
            Patch(jz, Here);
            Branch(c.Else, et, result);
            Patch(jmp, Here);
            return result;
        }

        private void Branch(Expr e, CType t, CType result)
        {
            if (result.IsPointer && t.IsInteger) { NullValue(e); return; }
            Value(e);
        }

        private CType CastValue(Cast c)
        {
            var to = c.To;
            if (to.IsVoid) { Effect(c.Operand); return CType.Void; }
            if (to.Kind == TypeKind.Struct || to.Kind == TypeKind.Array) throw Stop(c, "(" + to + ") へのキャストはできない。");
            if (to.IsPointer && TryConst(c.Operand, out var z) && z == 0 && TypeOf(c.Operand)?.IsInteger == true) { Emit(Op.Null, c); return to; }
            var from = Value(c.Operand);
            if (from == null) throw Stop(c, "式に誤りがある。");
            if (to.IsInteger && from.IsInteger) { if (to.Kind == TypeKind.Char) Emit(Op.TruncChar, c); return to; }
            if (to.IsPointer && from.IsPointer)
            {
                if (to.Elem.IsVoid || from.Elem.IsVoid || to.Elem.SameAs(from.Elem)) return to;
                throw Stop(c, from + " から " + to + " へのキャストは対応していない（void * との間だけ）。", CErrorKind.Unsupported);
            }
            throw Stop(c, from + " から " + to + " へのキャストは対応していない（数とポインタの間は変えられない）。", CErrorKind.Unsupported);
        }

        /// <summary>代入・引数・return・初期化で、値の型 from を to に合わせる（命令を足す）。合わなければ誤り。</summary>
        private void Convert(CType to, CType from, Expr e, string what)
        {
            var at = (Node)e ?? new IntLit(new Token(TokKind.Punct, "", 0, 0), 0);
            if (from == null) throw Stop(at, "式に誤りがある。");
            if (to.IsInteger && from.IsInteger) { if (to.Kind == TypeKind.Char) Emit(Op.TruncChar, at); return; }
            if (to.IsPointer && from.IsPointer)
            {
                if (to.Elem.SameAs(from.Elem) || to.Elem.IsVoid || from.Elem.IsVoid) return;
                throw Stop(at, what + "：型が合わない（" + to + " に " + from + " は入れられない）。");
            }
            if (to.IsPointer && from.IsInteger && e != null && IsNullConst(e))
            {
                Emit(Op.Pop, at); Emit(Op.Null, at);
                return;
            }
            if (to.IsPointer && from.IsInteger) throw Stop(at, what + "：ポインタ " + to + " に数は入れられない（入れられる数は NULL だけ）。");
            if (to.IsInteger && from.IsPointer) throw Stop(at, what + "：数 " + to + " にポインタ " + from + " は入れられない。");
            if (from.IsVoid) throw Stop(at, what + "：void の関数の結果は値として使えない。");
            throw Stop(at, what + "：型が合わない（" + to + " に " + from + " は入れられない）。");
        }

        private bool IsNullConst(Expr e) =>
            TryConst(e, out var v) && v == 0 || e is Cast c && c.To.IsPointer && c.To.Elem.IsVoid && TryConst(c.Operand, out var z) && z == 0;

        /// <summary>数だけでできた式（副作用なし）なら、その値。</summary>
        private bool TryConst(Expr e, out int v)
        {
            v = 0;
            switch (e)
            {
                case IntLit i: v = i.Value; return true;
                case SizeOf s:
                {
                    var t = s.OfType ?? TypeOf(s.Operand, false);
                    if (t == null || !t.IsComplete || t.Kind == TypeKind.Function) return false;
                    v = t.Size; return true;
                }
                case Unary u when u.Op == "-" || u.Op == "+" || u.Op == "~" || u.Op == "!":
                    if (!TryConst(u.Operand, out var x)) return false;
                    if (u.Op == "-") { if (x == int.MinValue) return false; v = -x; }
                    else if (u.Op == "+") v = x;
                    else if (u.Op == "~") v = ~x;
                    else v = x == 0 ? 1 : 0;
                    return true;
                case Cast c when c.To.IsInteger:
                    if (!TryConst(c.Operand, out var y)) return false;
                    v = c.To.Kind == TypeKind.Char ? (sbyte)y : y;
                    return true;
                case Binary b:
                {
                    if (!TryConst(b.Left, out var l) || !TryConst(b.Right, out var r)) return false;
                    long res;
                    switch (b.Op)
                    {
                        case "+": res = (long)l + r; break;
                        case "-": res = (long)l - r; break;
                        case "*": res = (long)l * r; break;
                        case "/": if (r == 0 || l == int.MinValue && r == -1) return false; res = l / r; break;
                        case "%": if (r == 0 || l == int.MinValue && r == -1) return false; res = l % r; break;
                        case "<": res = l < r ? 1 : 0; break;
                        case ">": res = l > r ? 1 : 0; break;
                        case "<=": res = l <= r ? 1 : 0; break;
                        case ">=": res = l >= r ? 1 : 0; break;
                        case "==": res = l == r ? 1 : 0; break;
                        case "!=": res = l != r ? 1 : 0; break;
                        case "&": res = l & r; break;
                        case "|": res = l | r; break;
                        case "^": res = l ^ r; break;
                        case "&&": res = l != 0 && r != 0 ? 1 : 0; break;
                        case "||": res = l != 0 || r != 0 ? 1 : 0; break;
                        case "<<": if (l < 0 || r < 0 || r >= 32) return false; res = (long)l << r; break;
                        case ">>": if (l < 0 || r < 0 || r >= 32) return false; res = l >> r; break;
                        default: return false;
                    }
                    if (res < int.MinValue || res > int.MaxValue) return false;
                    v = (int)res;
                    return true;
                }
                case Cond c:
                    if (!TryConst(c.Test, out var t0) || !TryConst(c.Then, out var a) || !TryConst(c.Else, out var b2)) return false;
                    v = t0 != 0 ? a : b2;
                    return true;
            }
            return false;
        }

        private CType CallExpr(Call c, bool want)
        {
            if (Builtins.TryGetValue(c.Name, out var bi))
            {
                if (Lookup(c.Name) != null) throw Stop(c, c.Name + " は標準の関数の名前。");
                if (!included.Contains(bi.header)) throw Stop(c, c.Name + " を使うには、最初に #include <" + bi.header + "> を書く。");
                BuiltinArgs(c, bi.fn);
                if (want && bi.ret.IsVoid) throw Stop(c, c.Name + " は値を返さない（void）ので、値として使えない。");
                Emit(Op.Builtin, c, (int)bi.fn, c.Args.Count, want ? 1 : 0);
                return want ? bi.ret : CType.Void;
            }
            var sym = Lookup(c.Name);
            if (sym == null)
            {
                if (KnownLibrary.Contains(c.Name)) throw Stop(c, "標準の関数 " + c.Name + " は対応していない（使えるのは printf・scanf・putchar・malloc・free・strlen）。", CErrorKind.Unsupported);
                throw Stop(c, "関数 " + c.Name + " は宣言されていない（使う前に定義するか、プロトタイプ宣言を書く）。");
            }
            if (sym.Kind != 2) throw Stop(c, c.Name + " は関数ではない（" + sym.Type + "）。");
            var fn = prog.Functions[sym.Index];
            var ps = fn.Type.Params;
            if (c.Args.Count != ps.Count) throw Stop(c, "関数 " + c.Name + " の引数は " + ps.Count + " 個（" + c.Args.Count + " 個渡している）。");
            for (var i = 0; i < ps.Count; i++)
            {
                var a = c.Args[i];
                var at0 = TypeOf(a);
                var at = ps[i].IsPointer && at0 != null && at0.IsInteger && IsNullConst(a) ? NullValue(a) : Value(a);
                Convert(ps[i], at, a, c.Name + " の " + (i + 1) + " つ目の引数");
            }
            if (want && fn.Returns.IsVoid) throw Stop(c, "関数 " + c.Name + " は void なので、値として使えない。");
            if (!calledPos.ContainsKey(c.Name)) calledPos[c.Name] = (c.Line, c.Col);
            Emit(Op.Call, c, sym.Index, ps.Count, want ? 1 : 0);
            return want ? fn.Returns : CType.Void;
        }

        private void BuiltinArgs(Call c, BuiltinFn fn)
        {
            void Need(int n, string sig)
            {
                if (c.Args.Count != n) throw Stop(c, c.Name + " の引数は " + n + " 個（" + sig + "）。");
            }

            switch (fn)
            {
                case BuiltinFn.Printf:
                case BuiltinFn.Scanf:
                {
                    if (c.Args.Count == 0) throw Stop(c, c.Name + " には書式の文字列を渡す。");
                    var ft = Value(c.Args[0]);
                    if (ft == null || !ft.IsPointer || ft.Elem.Kind != TypeKind.Char) throw Stop(c.Args[0], c.Name + " の 1 つ目の引数は書式の文字列。");
                    var fmt = c.Args[0] as StrLit;
                    if (fn == BuiltinFn.Scanf && fmt == null) throw Stop(c.Args[0], "scanf の書式は \"%d\" のように直接書く。", CErrorKind.Unsupported);
                    var specs = fmt != null ? FormatSpecs(fmt, fn == BuiltinFn.Scanf) : null;
                    if (specs != null && specs.Count != c.Args.Count - 1)
                        throw Stop(c, c.Name + " の書式の % の数（" + specs.Count + "）と、渡した値の数（" + (c.Args.Count - 1) + "）が合わない。");
                    for (var i = 1; i < c.Args.Count; i++)
                    {
                        var a = c.Args[i];
                        var t = Value(a);
                        if (t == null || t.IsVoid) throw Stop(a, c.Name + " に値の無いものは渡せない。");
                        if (t.Kind == TypeKind.Struct) throw Stop(a, c.Name + " に struct はそのまま渡せない。");
                        if (specs == null) continue;
                        var sp = specs[i - 1];
                        if (fn == BuiltinFn.Scanf)
                        {
                            if (!(t.IsPointer && t.Elem.Kind == TypeKind.Int)) throw Stop(a, "scanf の %d には int の変数の番地（&x）を渡す（" + t + " は使えない）。");
                        }
                        else if ((sp == 'd' || sp == 'c') && !t.IsInteger) throw Stop(a, "printf の %" + sp + " には数を渡す（" + t + " は使えない）。");
                        else if (sp == 's' && !(t.IsPointer && t.Elem.Kind == TypeKind.Char)) throw Stop(a, "printf の %s には文字列（char *）を渡す（" + t + " は使えない）。");
                    }
                    return;
                }
                case BuiltinFn.Putchar:
                {
                    Need(1, "int c");
                    var t = Value(c.Args[0]);
                    if (t == null || !t.IsInteger) throw Stop(c.Args[0], "putchar には文字（数）を渡す。");
                    return;
                }
                case BuiltinFn.Malloc:
                {
                    Need(1, "大きさ（バイト）");
                    var t = Value(c.Args[0]);
                    if (t == null || !t.IsInteger) throw Stop(c.Args[0], "malloc には大きさ（バイトの数）を渡す。");
                    return;
                }
                case BuiltinFn.Free:
                {
                    Need(1, "ポインタ");
                    var t0 = TypeOf(c.Args[0]);
                    var t = t0 != null && t0.IsInteger && IsNullConst(c.Args[0]) ? NullValue(c.Args[0]) : Value(c.Args[0]);
                    if (t == null || !t.IsPointer) throw Stop(c.Args[0], "free には malloc で受け取ったポインタを渡す。");
                    return;
                }
                case BuiltinFn.Strlen:
                {
                    Need(1, "文字列");
                    var t = Value(c.Args[0]);
                    if (t == null || !(t.IsPointer && t.Elem.Kind == TypeKind.Char)) throw Stop(c.Args[0], "strlen には文字列（char *）を渡す。");
                    return;
                }
            }
        }

        /// <summary>書式の % の並び（d・c・s）。対応していない書き方は誤り。</summary>
        public static List<char> FormatSpecs(StrLit fmt, bool scan)
        {
            var list = new List<char>();
            var b = fmt.Bytes;
            for (var i = 0; i < b.Length; i++)
            {
                if (b[i] != '%') continue;
                i++;
                if (i < b.Length && b[i] == '%') continue;
                if (!scan)
                {
                    while (i < b.Length && (b[i] == '-' || b[i] == '0')) i++;
                    while (i < b.Length && b[i] >= '0' && b[i] <= '9') i++;
                }
                if (i >= b.Length) throw Stop(fmt, "書式の最後の % の後に文字が無い。");
                var ch = (char)b[i];
                if (scan ? ch != 'd' : ch != 'd' && ch != 'c' && ch != 's')
                    throw Stop(fmt, "書式 %" + ch + " は対応していない（使えるのは " + (scan ? "%d" : "%d・%c・%s・%%（幅と - 0 も）") + "）。", CErrorKind.Unsupported);
                list.Add(ch);
            }
            return list;
        }

        // ---- 1 つの式の中で同じ変数を 2 回変える（未定義動作）----

        private void FullExpr(Expr e)
        {
            var occ = new List<(string name, bool mod, Expr at, Assign within, bool viaIncDec)>();
            Collect(e, occ, new List<Assign>());
            foreach (var g in occ.GroupBy(o => o.name))
            {
                var mods = g.Where(o => o.mod).ToList();
                if (mods.Count >= 2)
                {
                    Error(mods[1].at, g.Key + " を 1 つの式の中で 2 回変えている（C では結果が決まらない：未定義動作）。式を分ける。", CErrorKind.Undefined);
                    continue;
                }
                if (mods.Count == 1)
                {
                    var m = mods[0];
                    var badRead = g.FirstOrDefault(o => !o.mod && (m.viaIncDec || o.within != m.within));
                    if (badRead.at != null)
                        Error(m.at, g.Key + " を変えながら、同じ式の別の場所で " + g.Key + " を読んでいる（C ではどちらが先か決まらない：未定義動作）。式を分ける。", CErrorKind.Undefined);
                }
            }
        }

        /// <summary>
        /// 名前の付いた変数の読み書きを集める。&amp;&amp;・||・?:・, は順番が決まっている（区切り）ので、その中は別に調べる。
        /// within は、読んだ場所を囲む「その変数への代入」（x = x + 1 の右の x は、代入の値を作るための読みなので良い）。
        /// </summary>
        private void Collect(Expr e, List<(string, bool, Expr, Assign, bool)> occ, List<Assign> enclosing)
        {
            switch (e)
            {
                case Ident id:
                    occ.Add((id.Name, false, id, enclosing.LastOrDefault(a => a.Left is Ident li && li.Name == id.Name), false));
                    break;
                case Unary u when u.Op == "++" || u.Op == "--":
                    if (u.Operand is Ident ui) occ.Add((ui.Name, true, u, null, true)); else Collect(u.Operand, occ, enclosing);
                    break;
                case Postfix pf:
                    if (pf.Operand is Ident pi) occ.Add((pi.Name, true, pf, null, true)); else Collect(pf.Operand, occ, enclosing);
                    break;
                case Unary u when u.Op == "&":
                    if (!(u.Operand is Ident)) Collect(u.Operand, occ, enclosing);
                    break;
                case Unary u:
                    Collect(u.Operand, occ, enclosing);
                    break;
                case Assign a:
                {
                    if (a.Left is Ident li)
                    {
                        occ.Add((li.Name, true, a, a, false));
                        var inner = new List<Assign>(enclosing) { a };
                        Collect(a.Right, occ, inner);
                    }
                    else
                    {
                        Collect(a.Left, occ, enclosing);
                        Collect(a.Right, occ, enclosing);
                    }
                    break;
                }
                case Binary b when b.Op == "&&" || b.Op == "||":
                    FullExpr(b.Left); FullExpr(b.Right);
                    break;
                case Binary b:
                    Collect(b.Left, occ, enclosing); Collect(b.Right, occ, enclosing);
                    break;
                case Cond c:
                    FullExpr(c.Test); FullExpr(c.Then); FullExpr(c.Else);
                    break;
                case Comma m:
                    FullExpr(m.Left); FullExpr(m.Right);
                    break;
                case Call c:
                    foreach (var a in c.Args) Collect(a, occ, enclosing);
                    break;
                case Index ix:
                    Collect(ix.Array, occ, enclosing); Collect(ix.Sub, occ, enclosing);
                    break;
                case Member m:
                    Collect(m.Target, occ, enclosing);
                    break;
                case Cast c:
                    Collect(c.Operand, occ, enclosing);
                    break;
            }
        }
    }

    /// <summary>式を C の形の文字列に戻す（誤りの説明に使う）。</summary>
    public static class Printer
    {
        public static string Print(Expr e)
        {
            switch (e)
            {
                case IntLit i: return i.Value.ToString();
                case StrLit _: return "\"…\"";
                case Ident id: return id.Name;
                case Unary u: return u.Op + Wrap(u.Operand);
                case Postfix p: return Wrap(p.Operand) + p.Op;
                case Binary b: return Wrap(b.Left) + " " + b.Op + " " + Wrap(b.Right);
                case Assign a: return Print(a.Left) + " " + a.Op + " " + Print(a.Right);
                case Cond c: return Wrap(c.Test) + " ? " + Wrap(c.Then) + " : " + Wrap(c.Else);
                case Comma m: return Print(m.Left) + ", " + Print(m.Right);
                case Call c: return c.Name + "(" + string.Join(", ", c.Args.Select(Print)) + ")";
                case Index ix: return Wrap(ix.Array) + "[" + Print(ix.Sub) + "]";
                case Member m: return Wrap(m.Target) + (m.Arrow ? "->" : ".") + m.Name;
                case Cast c: return "(" + c.To + ")" + Wrap(c.Operand);
                case SizeOf s: return "sizeof(" + (s.OfType != null ? s.OfType.ToString() : Print(s.Operand)) + ")";
            }
            return "?";
        }

        private static string Wrap(Expr e) =>
            e is Ident || e is IntLit || e is Index || e is Member || e is Call || e is StrLit ? Print(e) : "(" + Print(e) + ")";
    }
}
