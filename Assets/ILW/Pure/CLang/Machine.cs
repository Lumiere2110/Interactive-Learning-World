using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace ILW.CLang
{
    /// <summary>値：数（Obj = −1）またはポインタ（Obj = 記憶の番号、0 は NULL。Num = 先頭からのバイト数）。</summary>
    public struct Val
    {
        public int Num;
        public int Obj;

        public static Val Int(int v) => new Val { Num = v, Obj = -1 };
        public static readonly Val NullPtr = new Val { Num = 0, Obj = 0 };
        public bool IsPointer => Obj >= 0;
        public bool IsZero => Obj < 0 ? Num == 0 : Obj == 0;
        public override string ToString() => Obj < 0 ? Num.ToString() : Obj == 0 ? "NULL" : "#" + Obj + "+" + Num;
    }

    public enum MemKind { Global, Local, Heap, String }

    /// <summary>記憶 1 つ（変数 1 つ・malloc 1 回・文字列リテラル 1 つ）。バイトごとに「値を入れたか」を持つ。</summary>
    public sealed class MemObj
    {
        public int Id;
        public string Name;
        public MemKind Kind;
        public CType Type;
        public byte[] Data;
        public bool[] Init;
        public Dictionary<int, Val> Ptrs;
        public bool Freed;
        public int Line;
        public int Size;
        /// <summary>malloc した記憶を、どの形で使ったか（記憶の図に出すため。-> で使った struct・読み書きの大きさ 1/4/8）。</summary>
        public CType ShapeStruct;
        public int ShapeKind;
    }

    public enum RunState { Running, Finished, Stopped }

    /// <summary>
    /// 仮想機械（設計書 2・4・5 章）。命令を 1 つずつ実行する。記憶はすべて自分で持ち、
    /// 配列の外・値を入れる前の読み・NULL・free した記憶・int のあふれ・0 で割るなど（未定義動作）と、上限を超えることを見つけたら止める。
    /// Run(budget) で少しずつ実行できる（Web 版で 1 フレームずつ動かすため）。
    /// </summary>
    public sealed partial class Machine
    {
        private sealed class Frame
        {
            public Function F;
            public int Pc;
            public int[] Locals;
            public bool Want;
        }

        private readonly CompiledProgram prog;
        private readonly CLimits limits;
        private readonly string input;
        private readonly bool hasInput;
        private int inPos;
        private readonly List<byte> output = new List<byte>();
        private readonly Dictionary<int, MemObj> objects = new Dictionary<int, MemObj>();
        private int nextId = 1;
        private long memUsed;
        private readonly int[] globalObj;
        private readonly int[] stringObj;
        private readonly List<Frame> frames = new List<Frame>();
        private Val[] stack = new Val[256];
        private int sp;
        private bool inMain;
        private Instr curInstr;

        /// <param name="stdin">scanf が読む文字。null なら入力が無い（コード実験室の画面。scanf を使うと止める：設計書 Q4）。</param>
        public Machine(CompiledProgram program, string stdin = "", CLimits lim = null)
        {
            prog = program;
            limits = lim ?? CLimits.Default;
            input = stdin ?? "";
            hasInput = stdin != null;
            globalObj = new int[prog.Globals.Count];
            stringObj = new int[prog.Strings.Count];
            State = RunState.Running;
            try
            {
                for (var i = 0; i < prog.Globals.Count; i++)
                {
                    var o = NewObj(prog.Globals[i].Name, MemKind.Global, prog.Globals[i].Type, prog.Globals[i].Type.Size, prog.Globals[i].Line);
                    for (var k = 0; k < o.Size; k++) o.Init[k] = true;
                    globalObj[i] = o.Id;
                }
                for (var i = 0; i < prog.Strings.Count; i++)
                {
                    var b = prog.Strings[i];
                    var o = NewObj("文字列リテラル", MemKind.String, CType.ArrayOf(CType.Char, b.Length), b.Length, 0);
                    Array.Copy(b, o.Data, b.Length);
                    for (var k = 0; k < o.Size; k++) o.Init[k] = true;
                    stringObj[i] = o.Id;
                }
                PushFrame(prog.Functions[0], new Val[0], false);
            }
            catch (StopRun s) { Stop(s.D); }
        }

        public RunState State { get; private set; }
        public CDiagnostic Error { get; private set; }
        public int ExitCode { get; private set; }
        public long Steps { get; private set; }
        public Dictionary<int, long> LineCounts { get; } = new Dictionary<int, long>();
        public List<string> Notes { get; } = new List<string>();
        public string Output => Encoding.UTF8.GetString(output.ToArray());
        public int Depth => frames.Count;

        /// <summary>今の行（止まったときは止まった行）。</summary>
        public int CurrentLine => curInstr.Line;

        private sealed class StopRun : Exception
        {
            public StopRun(CDiagnostic d) { D = d; }
            public CDiagnostic D { get; }
        }

        private StopRun Fail(string msg, CErrorKind kind = CErrorKind.Undefined) => new StopRun(new CDiagnostic(kind, curInstr.Line, curInstr.Col, msg));

        private void Stop(CDiagnostic d)
        {
            Error = d;
            State = RunState.Stopped;
        }

        /// <summary>命令を最大 budget 個実行する。終わる・止まると State が変わる。</summary>
        public RunState Run(long budget)
        {
            try
            {
                while (State == RunState.Running && budget-- > 0) Exec();
            }
            catch (StopRun s) { Stop(s.D); }
            return State;
        }

        /// <summary>終わるか止まるまで実行する（テスト用）。</summary>
        public RunState RunToEnd()
        {
            while (State == RunState.Running) Run(1_000_000);
            return State;
        }

        // ---- 記憶 ----

        private MemObj NewObj(string name, MemKind kind, CType type, int size, int line)
        {
            if (size > limits.MaxObject)
                throw Fail((kind == MemKind.Heap ? "malloc で" : name + " に") + " " + size + " バイトは大きすぎる（1 つの記憶は " + limits.MaxObject + " バイトまで）。", CErrorKind.Limit);
            if (memUsed + size > limits.MaxMemory)
                throw Fail("記憶の合計が上限（" + limits.MaxMemory + " バイト）を超えた" + (kind == MemKind.Local ? "（再帰が深すぎないか、大きな配列をローカル変数にしていないか確かめる）" : "") + "。", CErrorKind.Limit);
            memUsed += size;
            var o = new MemObj { Id = nextId++, Name = name, Kind = kind, Type = type, Size = size, Data = new byte[size], Init = new bool[size], Line = line };
            objects[o.Id] = o;
            if (rec) undo.Add(() => objects.Remove(o.Id));
            return o;
        }

        private void Release(MemObj o)
        {
            if (rec)
            {
                var d = o.Data; var i = o.Init; var p = o.Ptrs;
                undo.Add(() => { o.Data = d; o.Init = i; o.Ptrs = p; });
            }
            memUsed -= o.Size;
            o.Data = null;
            o.Init = null;
            o.Ptrs = null;
        }

        private MemObj Target(Val p, string text, string verb)
        {
            if (p.Obj < 0) throw Fail("内部の誤り：数を番地として使った。", CErrorKind.Semantic);
            if (p.Obj == 0) throw Fail("NULL ポインタの指す先を" + verb + "とした" + Of(text) + "。");
            if (!objects.TryGetValue(p.Obj, out var o)) throw Fail("関数から戻って、もう無くなったローカル変数を" + verb + "とした" + Of(text) + "（ローカル変数の番地を返していないか確かめる）。");
            if (o.Freed) throw Fail("free した記憶を" + verb + "とした" + Of(text) + "（" + Where(o) + "）。");
            return o;
        }

        private static string Of(string text) => text == null ? "" : "（" + text + "）";

        private static string Where(MemObj o) =>
            o.Kind == MemKind.Heap ? o.Line + " 行目の malloc で確保した " + o.Size + " バイト" : o.Name;

        private void CheckRange(MemObj o, int off, int size, string text, string verb)
        {
            if (off >= 0 && off + size <= o.Size) return;
            throw Fail((text != null ? text + "：" : "") + Describe(o) + " の外を" + verb + "とした" + IndexNote(o, off) + "。");
        }

        private static string Describe(MemObj o)
        {
            if (o.Kind == MemKind.Heap) return o.Line + " 行目の malloc で確保した記憶（" + o.Size + " バイト）";
            if (o.Kind == MemKind.String) return "文字列リテラル（" + (o.Size - 1) + " 文字と最後の 0）";
            if (o.Type != null && o.Type.Kind == TypeKind.Array) return "配列 " + o.Name + "（要素 " + o.Type.Length + " 個：添字は 0〜" + (o.Type.Length - 1) + "）";
            return "変数 " + o.Name;
        }

        private static string IndexNote(MemObj o, int off)
        {
            if (o.Type != null && o.Type.Kind == TypeKind.Array && o.Type.Elem.Size > 0)
            {
                var es = o.Type.Elem.Size;
                var k = off >= 0 ? off / es : -((-off + es - 1) / es);
                return "（" + o.Name + "[" + k + "] にあたる）";
            }
            return off < 0 ? "（先頭より " + (-off) + " バイト前）" : "（先頭から " + off + " バイト目）";
        }

        private Val Read(Val p, int kind, string text)
        {
            var o = Target(p, text, "読もう");
            CheckRange(o, p.Num, kind, text, "読もう");
            for (var k = 0; k < kind; k++)
                if (!o.Init[p.Num + k])
                    throw Fail((text ?? PathOf(o, p.Num)) + " は、値を入れる前に読まれた（C では何が入っているか決まっていない）。");
            Shape(o, kind);
            Val r;
            if (kind == 8)
            {
                if (o.Ptrs != null && o.Ptrs.TryGetValue(p.Num, out var v)) r = v;
                else
                {
                    for (var k = 0; k < 8; k++)
                        if (o.Data[p.Num + k] != 0) throw Fail((text ?? PathOf(o, p.Num)) + " をポインタとして読んだが、ポインタを書いた場所ではない。");
                    r = Val.NullPtr;
                }
            }
            else if (kind == 4) r = Val.Int(BitConverter.ToInt32(o.Data, p.Num));
            else r = Val.Int((sbyte)o.Data[p.Num]);
            if (events != null && text != null) Note(StepEventKind.Read, text, Show(r, kind));
            return r;
        }

        private void Write(Val p, int kind, Val v, string text)
        {
            var o = Target(p, text, "書こう");
            if (o.Kind == MemKind.String) throw Fail("文字列リテラル（\"…\"）は書き換えられない" + Of(text) + "。文字の配列 char s[] = \"…\"; にする。");
            CheckRange(o, p.Num, kind, text, "書こう");
            Touch(o, p.Num, kind);
            Shape(o, kind);
            ClearPtrs(o, p.Num, kind);
            if (events != null) Note(StepEventKind.Write, text ?? PathOf(o, p.Num), Show(v, kind), o.Id, p.Num, kind);
            if (kind == 8)
            {
                for (var k = 0; k < 8; k++) o.Data[p.Num + k] = 0;
                if (v.Obj > 0) { if (o.Ptrs == null) o.Ptrs = new Dictionary<int, Val>(); o.Ptrs[p.Num] = v; o.Data[p.Num] = 1; }
            }
            else if (kind == 4)
            {
                var b = BitConverter.GetBytes(v.Num);
                Array.Copy(b, 0, o.Data, p.Num, 4);
            }
            else o.Data[p.Num] = (byte)(sbyte)v.Num;
            for (var k = 0; k < kind; k++) o.Init[p.Num + k] = true;
        }

        private static void ClearPtrs(MemObj o, int off, int size)
        {
            if (o.Ptrs == null || o.Ptrs.Count == 0) return;
            foreach (var key in o.Ptrs.Keys.Where(k => k < off + size && k + 8 > off).ToList()) o.Ptrs.Remove(key);
        }

        /// <summary>記憶の中の場所を、型をたどって a[2].next のような形で書く。</summary>
        private static string PathOf(MemObj o, int off)
        {
            if (o.Kind == MemKind.Heap) return Where(o) + " の " + off + " バイト目";
            var s = o.Name;
            var t = o.Type;
            while (t != null && off >= 0)
            {
                if (t.Kind == TypeKind.Array && t.Elem.Size > 0)
                {
                    s += "[" + off / t.Elem.Size + "]";
                    off %= t.Elem.Size;
                    t = t.Elem;
                }
                else if (t.Kind == TypeKind.Struct)
                {
                    var f = t.Struct.Fields.LastOrDefault(x => x.offset <= off);
                    if (f.type == null) break;
                    s += "." + f.name;
                    off -= f.offset;
                    t = f.type;
                }
                else break;
            }
            return s;
        }

        // ---- 実行 ----

        private void Push(Val v)
        {
            if (sp == stack.Length) Array.Resize(ref stack, stack.Length * 2);
            stack[sp++] = v;
        }

        private Val PopV() => stack[--sp];

        private int PopInt() => stack[--sp].Num;

        private string TextOf(int index) => index >= 0 && index < prog.Texts.Count ? prog.Texts[index] : null;

        private void PushFrame(Function f, Val[] args, bool want)
        {
            if (frames.Count >= limits.MaxDepth)
                throw Fail("関数の呼び出しが深すぎる（" + limits.MaxDepth + " 段）。再帰が終わる条件を確かめる。", CErrorKind.Limit);
            var fr = new Frame { F = f, Want = want, Locals = new int[f.Locals.Count] };
            for (var i = 0; i < f.Locals.Count; i++)
            {
                var lv = f.Locals[i];
                fr.Locals[i] = NewObj(lv.Name, MemKind.Local, lv.Type, lv.Type.Size, lv.Line).Id;
            }
            frames.Add(fr);
            for (var i = 0; i < f.ParamCount; i++)
                Write(new Val { Obj = fr.Locals[i], Num = 0 }, KindOfType(f.Locals[i].Type), args[i], f.Locals[i].Name);
        }

        private static int KindOfType(CType t) => t.Kind == TypeKind.Char ? 1 : t.Kind == TypeKind.Int ? 4 : 8;

        private void PopFrame(Val? value, bool hasValue)
        {
            var fr = frames[frames.Count - 1];
            foreach (var id in fr.Locals)
            {
                if (objects.TryGetValue(id, out var o))
                {
                    Release(o);
                    objects.Remove(id);
                    if (rec) undo.Add(() => objects[o.Id] = o);
                }
            }
            frames.RemoveAt(frames.Count - 1);
            if (frames.Count == 0)
            {
                if (!inMain)
                {
                    if (prog.MainIndex < 0) throw Fail("main 関数が無い。", CErrorKind.Semantic);
                    inMain = true;
                    PushFrame(prog.Functions[prog.MainIndex], new Val[0], true);
                    return;
                }
                ExitCode = value?.Num ?? 0;
                State = RunState.Finished;
                var leaks = objects.Values.Where(o => o.Kind == MemKind.Heap && !o.Freed).ToList();
                if (leaks.Count > 0)
                    Notes.Add("free していない記憶が " + leaks.Count + " 個（合わせて " + leaks.Sum(o => o.Size) + " バイト）ある（" +
                              string.Join("・", leaks.Select(o => o.Line + " 行目").Distinct().Take(5)) + " の malloc）。プログラムが終わると OS が回収するが、長く動くプログラムでは free する。");
                return;
            }
            if (fr.Want && hasValue && value.HasValue) Push(value.Value);
        }

        private void Exec()
        {
            var fr = frames[frames.Count - 1];
            var code = fr.F.Code;
            if (fr.Pc >= code.Count) throw Fail("内部の誤り：関数の終わりを越えた。", CErrorKind.Semantic);
            var ins = code[fr.Pc++];
            curInstr = ins;
            returned = false;
            if (++Steps > limits.MaxSteps)
            {
                Steps--; // 数えるのは実行した命令だけ（上限を超えた命令は実行しない）
                var top = LineCounts.OrderByDescending(kv => kv.Value).Take(3).Select(kv => kv.Key + " 行目（" + kv.Value + " 回）");
                throw Fail("実行した命令の数が上限（" + limits.MaxSteps + "）を超えた。無限ループかもしれない。多く実行した行：" + string.Join("・", top) + "。", CErrorKind.Limit);
            }
            switch (ins.Op)
            {
                case Op.Const: Push(Val.Int(ins.A)); break;
                case Op.Null: Push(Val.NullPtr); break;
                case Op.GAddr: Push(new Val { Obj = globalObj[ins.A], Num = 0 }); break;
                case Op.LAddr: Push(new Val { Obj = fr.Locals[ins.A], Num = 0 }); break;
                case Op.Str: Push(new Val { Obj = stringObj[ins.A], Num = 0 }); break;
                case Op.Load: Push(Read(PopV(), ins.A, TextOf(ins.B))); break;
                case Op.Store:
                {
                    var v = PopV();
                    var p = PopV();
                    Write(p, ins.A, v, TextOf(ins.B));
                    Push(v);
                    break;
                }
                case Op.Copy:
                {
                    var src = PopV();
                    var dst = PopV();
                    var so = Target(src, null, "読もう");
                    CheckRange(so, src.Num, ins.A, null, "読もう");
                    var dobj = Target(dst, null, "書こう");
                    CheckRange(dobj, dst.Num, ins.A, null, "書こう");
                    // struct の代入は、値を入れていないメンバー・すき間（パディング）もそのまま写す（C と同じ。読んだときに止める）
                    var data = new byte[ins.A];
                    var init = new bool[ins.A];
                    Array.Copy(so.Data, src.Num, data, 0, ins.A);
                    Array.Copy(so.Init, src.Num, init, 0, ins.A);
                    var ptrs = so.Ptrs?.Where(kv => kv.Key >= src.Num && kv.Key < src.Num + ins.A).Select(kv => (kv.Key - src.Num, kv.Value)).ToList();
                    Touch(dobj, dst.Num, ins.A);
                    if (events != null) Note(StepEventKind.Write, PathOf(dobj, dst.Num), "（" + PathOf(so, src.Num) + " を写した）", dobj.Id, dst.Num, ins.A);
                    ClearPtrs(dobj, dst.Num, ins.A);
                    Array.Copy(data, 0, dobj.Data, dst.Num, ins.A);
                    Array.Copy(init, 0, dobj.Init, dst.Num, ins.A);
                    if (ptrs != null && ptrs.Count > 0)
                    {
                        if (dobj.Ptrs == null) dobj.Ptrs = new Dictionary<int, Val>();
                        foreach (var (off, v) in ptrs) dobj.Ptrs[dst.Num + off] = v;
                    }
                    Push(dst);
                    break;
                }
                case Op.Zero:
                {
                    var p = stack[sp - 1];
                    var o = Target(p, null, "書こう");
                    CheckRange(o, p.Num, ins.A, null, "書こう");
                    Touch(o, p.Num, ins.A);
                    if (events != null) Note(StepEventKind.Write, PathOf(o, p.Num), null, o.Id, p.Num, ins.A); // 値が null：0 で埋めた
                    ClearPtrs(o, p.Num, ins.A);
                    for (var k = 0; k < ins.A; k++) { o.Data[p.Num + k] = 0; o.Init[p.Num + k] = true; }
                    break;
                }
                case Op.Pop: sp--; break;
                case Op.Dup: Push(stack[sp - 1]); break;
                case Op.Swap: { var t = stack[sp - 1]; stack[sp - 1] = stack[sp - 2]; stack[sp - 2] = t; break; }
                case Op.Add:
                case Op.Sub:
                case Op.Mul:
                case Op.Div:
                case Op.Mod:
                case Op.Shl:
                case Op.Shr:
                {
                    var r = PopInt();
                    var l = PopInt();
                    Push(Val.Int(Arith(ins.Op, l, r)));
                    break;
                }
                case Op.BAnd: { var r = PopInt(); var l = PopInt(); Push(Val.Int(l & r)); break; }
                case Op.BOr: { var r = PopInt(); var l = PopInt(); Push(Val.Int(l | r)); break; }
                case Op.BXor: { var r = PopInt(); var l = PopInt(); Push(Val.Int(l ^ r)); break; }
                case Op.Lt: { var r = PopInt(); var l = PopInt(); Push(Val.Int(l < r ? 1 : 0)); break; }
                case Op.Le: { var r = PopInt(); var l = PopInt(); Push(Val.Int(l <= r ? 1 : 0)); break; }
                case Op.Gt: { var r = PopInt(); var l = PopInt(); Push(Val.Int(l > r ? 1 : 0)); break; }
                case Op.Ge: { var r = PopInt(); var l = PopInt(); Push(Val.Int(l >= r ? 1 : 0)); break; }
                case Op.Eq: { var r = PopInt(); var l = PopInt(); Push(Val.Int(l == r ? 1 : 0)); break; }
                case Op.Ne: { var r = PopInt(); var l = PopInt(); Push(Val.Int(l != r ? 1 : 0)); break; }
                case Op.Neg:
                {
                    var v = PopInt();
                    if (v == int.MinValue) throw Fail("-(" + v + ") は int に入りきらない（あふれ）。");
                    Push(Val.Int(-v));
                    break;
                }
                case Op.BNot: Push(Val.Int(~PopInt())); break;
                case Op.LNot: Push(Val.Int(PopV().IsZero ? 1 : 0)); break;
                case Op.PtrAdd:
                {
                    var n = PopInt();
                    var p = PopV();
                    Push(Offset(p, (long)n * ins.A, TextOf(ins.B)));
                    break;
                }
                case Op.PtrDiff:
                {
                    var q = PopV();
                    var p = PopV();
                    SameObject(p, q, "引き算");
                    Push(Val.Int((p.Num - q.Num) / ins.A));
                    break;
                }
                case Op.PtrCmp:
                {
                    var q = PopV();
                    var p = PopV();
                    SameObject(p, q, "大小の比較");
                    var c = p.Num.CompareTo(q.Num);
                    Push(Val.Int((ins.A == 0 ? c < 0 : ins.A == 1 ? c <= 0 : ins.A == 2 ? c > 0 : c >= 0) ? 1 : 0));
                    break;
                }
                case Op.PtrEq:
                {
                    var q = PopV();
                    var p = PopV();
                    var eq = p.Obj == q.Obj && p.Num == q.Num;
                    Push(Val.Int(eq == (ins.A == 0) ? 1 : 0));
                    break;
                }
                case Op.Field:
                {
                    var p = PopV();
                    var text = TextOf(ins.B);
                    if (p.Obj == 0) throw Fail("NULL ポインタのメンバーを使おうとした" + Of(text) + "。NULL でないか先に確かめる。");
                    var fo = Target(p, text, "使おう");
                    if (fo.Kind == MemKind.Heap && fo.ShapeStruct == null && ins.C >= 0 && ins.C < prog.StructTypes.Count)
                    {
                        if (rec) { var old = fo.ShapeKind; undo.Add(() => { fo.ShapeStruct = null; fo.ShapeKind = old; }); }
                        fo.ShapeStruct = prog.StructTypes[ins.C];
                    }
                    Push(new Val { Obj = p.Obj, Num = p.Num + ins.A });
                    break;
                }
                case Op.TruncChar: Push(Val.Int((sbyte)PopInt())); break;
                case Op.Jmp: fr.Pc = ins.A; break;
                case Op.Jz:
                case Op.Jnz:
                {
                    var cv = PopV();
                    if (events != null && ins.B >= 0) Note(StepEventKind.Cond, TextOf(ins.B), cv.IsZero ? "0（偽）" : (cv.IsPointer ? "NULL でない" : cv.Num.ToString()) + "（真）");
                    if (cv.IsZero == (ins.Op == Op.Jz)) fr.Pc = ins.A;
                    break;
                }
                case Op.IncDec:
                {
                    var p = PopV();
                    var text = TextOf(ins.D);
                    var old = Read(p, ins.B, text);
                    Val nv;
                    if (ins.B == 8) nv = Offset(old, ins.A, text);
                    else if (ins.B == 1) nv = Val.Int((sbyte)(old.Num + ins.A));
                    else
                    {
                        var r = (long)old.Num + ins.A;
                        if (r > int.MaxValue || r < int.MinValue) throw Fail((text ?? "値") + " を " + (ins.A > 0 ? "1 増やす" : "1 減らす") + "と int に入りきらない（あふれ）。");
                        nv = Val.Int((int)r);
                    }
                    Write(p, ins.B, nv, text);
                    Push(ins.C == 1 ? old : nv);
                    break;
                }
                case Op.Call:
                {
                    var args = new Val[ins.B];
                    for (var i = ins.B - 1; i >= 0; i--) args[i] = PopV();
                    var callee = prog.Functions[ins.A];
                    if (events != null) Note(StepEventKind.Call, callee.Name + "(" + string.Join(", ", args.Select((a, i) => Show(a, KindOfType(callee.Locals[i].Type)))) + ")", null);
                    PushFrame(callee, args, ins.C == 1);
                    break;
                }
                case Op.Builtin:
                {
                    var args = new Val[ins.B];
                    for (var i = ins.B - 1; i >= 0; i--) args[i] = PopV();
                    var before = output.Count;
                    var r = CallBuiltin((BuiltinFn)ins.A, args);
                    if (events != null) NoteBuiltin((BuiltinFn)ins.A, args, r, before);
                    if (ins.C == 1) Push(r);
                    break;
                }
                case Op.Ret:
                {
                    var rv = PopV();
                    if (events != null && inMain) Note(StepEventKind.Return, fr.F.Name, Show(rv, KindOfType(fr.F.Returns)));
                    PopFrame(rv, true);
                    returned = true;
                    break;
                }
                case Op.RetVoid:
                    if (events != null && inMain) Note(StepEventKind.Return, fr.F.Name, null);
                    PopFrame(null, false);
                    returned = true;
                    break;
                case Op.FallOff:
                    if (fr.Want) throw Fail("関数 " + fr.F.Name + " が return をせずに終わったのに、呼んだ側がその値を使った（C では値が決まっていない）。");
                    if (events != null && inMain) Note(StepEventKind.Return, fr.F.Name, null);
                    PopFrame(null, false);
                    returned = true;
                    break;
                case Op.Stmt:
                    LineCounts.TryGetValue(ins.Line, out var cnt);
                    LineCounts[ins.Line] = cnt + 1;
                    if (rec)
                    {
                        var line = ins.Line;
                        undo.Add(() => { if (cnt == 0) LineCounts.Remove(line); else LineCounts[line] = cnt; });
                    }
                    break;
                case Op.Decl:
                {
                    if (objects.TryGetValue(fr.Locals[ins.A], out var o))
                    {
                        Touch(o, 0, o.Size);
                        for (var k = 0; k < o.Size; k++) o.Init[k] = false;
                        o.Ptrs = null;
                    }
                    break;
                }
                default: throw Fail("内部の誤り：知らない命令 " + ins.Op + "。", CErrorKind.Semantic);
            }
        }

        private int Arith(Op op, int l, int r)
        {
            switch (op)
            {
                case Op.Add: return Over((long)l + r, l + " + " + r);
                case Op.Sub: return Over((long)l - r, l + " - " + r);
                case Op.Mul: return Over((long)l * r, l + " * " + r);
                case Op.Div:
                    if (r == 0) throw Fail("0 で割った（" + l + " / 0）。");
                    return Over((long)l / r, l + " / " + r);
                case Op.Mod:
                    if (r == 0) throw Fail("0 で割った余りを求めた（" + l + " % 0）。");
                    if (l == int.MinValue && r == -1) throw Fail(l + " % -1 は C では結果が決まらない（あふれ）。");
                    return l % r;
                case Op.Shl:
                    if (r < 0 || r >= 32) throw Fail(l + " << " + r + "：ずらす数は 0〜31 にする。");
                    if (l < 0) throw Fail("負の数 " + l + " の << は C では結果が決まらない。");
                    return Over((long)l << r, l + " << " + r);
                default:
                    if (r < 0 || r >= 32) throw Fail(l + " >> " + r + "：ずらす数は 0〜31 にする。");
                    if (l < 0) throw Fail("負の数 " + l + " の >> はこの実験室では止める（C では処理系によって結果が違う）。");
                    return l >> r;
            }
        }

        private int Over(long v, string expr)
        {
            if (v < int.MinValue || v > int.MaxValue) throw Fail(expr + " = " + v + " は int（−2147483648〜2147483647）に入りきらない（あふれ）。C ではこの後どうなるか決まっていない。");
            return (int)v;
        }

        private Val Offset(Val p, long bytes, string text)
        {
            if (p.Obj == 0) throw Fail("NULL ポインタに数を足し引きした" + Of(text) + "。");
            var o = Target(p, text, "指そう");
            var n = p.Num + bytes;
            if (n < 0 || n > o.Size)
                throw Fail((text != null ? text + "：" : "") + Describe(o) + " の外を指すポインタを作った" + IndexNote(o, (int)Math.Max(int.MinValue, Math.Min(int.MaxValue, n))) + "。");
            return new Val { Obj = p.Obj, Num = (int)n };
        }

        private void SameObject(Val p, Val q, string what)
        {
            if (p.Obj <= 0 || q.Obj <= 0) throw Fail("NULL ポインタの" + what + "は、C では結果が決まらない。");
            if (p.Obj != q.Obj) throw Fail("別々の配列（記憶）を指すポインタどうしの" + what + "は、C では結果が決まらない。");
        }

        // ---- 組み込みの関数 ----

        private void Out(byte b)
        {
            if (output.Count >= limits.MaxOutput) throw Fail("出力が上限（" + limits.MaxOutput + " バイト）を超えた。", CErrorKind.Limit);
            output.Add(b);
        }

        private byte[] CString(Val p, string what)
        {
            var o = Target(p, what, "読もう");
            var list = new List<byte>();
            for (var k = p.Num; ; k++)
            {
                if (k >= o.Size) throw Fail(what + "：文字列の終わり（0）が無いまま " + Describe(o) + " の外まで読もうとした。");
                if (!o.Init[k]) throw Fail(what + "：" + PathOf(o, k) + " は、値を入れる前に読まれた。");
                if (o.Data[k] == 0) return list.ToArray();
                list.Add(o.Data[k]);
            }
        }

        private Val CallBuiltin(BuiltinFn fn, Val[] a)
        {
            switch (fn)
            {
                case BuiltinFn.Printf: return Val.Int(Printf(a));
                case BuiltinFn.Scanf: return Val.Int(Scanf(a));
                case BuiltinFn.Putchar:
                {
                    var c = (byte)a[0].Num;
                    Out(c);
                    return Val.Int(c);
                }
                case BuiltinFn.Strlen: return Val.Int(CString(a[0], "strlen の引数").Length);
                case BuiltinFn.Malloc:
                {
                    var n = a[0].Num;
                    if (n <= 0) throw Fail("malloc(" + n + ")：大きさは 1 以上にする。", n == 0 ? CErrorKind.Unsupported : CErrorKind.Undefined);
                    var o = NewObj("malloc", MemKind.Heap, null, n, curInstr.Line);
                    return new Val { Obj = o.Id, Num = 0 };
                }
                case BuiltinFn.Free:
                {
                    var p = a[0];
                    if (p.Obj == 0) return Val.Int(0);
                    if (!objects.TryGetValue(p.Obj, out var o)) throw Fail("もう無くなったローカル変数を free しようとした。");
                    if (o.Kind != MemKind.Heap) throw Fail(Describe(o) + " は malloc で確保したものではないので free できない。");
                    if (o.Freed) throw Fail("同じ記憶（" + Where(o) + "）を 2 回 free した。");
                    if (p.Num != 0) throw Fail("free には malloc が返した位置（先頭）を渡す（" + p.Num + " バイトずれている）。");
                    if (rec) undo.Add(() => o.Freed = false);
                    o.Freed = true;
                    Release(o);
                    return Val.Int(0);
                }
            }
            throw Fail("内部の誤り：知らない組み込みの関数。", CErrorKind.Semantic);
        }

        private int Printf(Val[] a)
        {
            var fmt = CString(a[0], "printf の書式");
            var argi = 1;
            var start = output.Count;
            for (var i = 0; i < fmt.Length; i++)
            {
                if (fmt[i] != '%') { Out(fmt[i]); continue; }
                i++;
                if (i < fmt.Length && fmt[i] == '%') { Out((byte)'%'); continue; }
                var left = false;
                var zero = false;
                while (i < fmt.Length && (fmt[i] == '-' || fmt[i] == '0')) { if (fmt[i] == '-') left = true; else zero = true; i++; }
                var width = 0;
                while (i < fmt.Length && fmt[i] >= '0' && fmt[i] <= '9') { width = Math.Min(1000, width * 10 + (fmt[i] - '0')); i++; }
                if (i >= fmt.Length) throw Fail("printf の書式の最後の % の後に文字が無い。");
                var conv = (char)fmt[i];
                if (argi >= a.Length) throw Fail("printf の書式の % の数より、渡した値が少ない。");
                var v = a[argi++];
                byte[] body;
                switch (conv)
                {
                    case 'd':
                        if (v.IsPointer) throw Fail("printf の %d にポインタを渡した。");
                        body = Encoding.ASCII.GetBytes(v.Num.ToString());
                        break;
                    case 'c':
                        if (v.IsPointer) throw Fail("printf の %c にポインタを渡した。");
                        body = new[] { (byte)v.Num };
                        zero = false;
                        break;
                    case 's':
                        if (!v.IsPointer) throw Fail("printf の %s に数を渡した（文字列を渡す）。");
                        body = CString(v, "printf の %s");
                        zero = false;
                        break;
                    default: throw Fail("printf の書式 %" + conv + " は対応していない。", CErrorKind.Unsupported);
                }
                var pad = Math.Max(0, width - body.Length);
                if (!left && zero && conv == 'd')
                {
                    var neg = body.Length > 0 && body[0] == '-';
                    if (neg) { Out((byte)'-'); body = body.Skip(1).ToArray(); }
                    for (var k = 0; k < pad; k++) Out((byte)'0');
                }
                else if (!left) for (var k = 0; k < pad; k++) Out((byte)' ');
                foreach (var b in body) Out(b);
                if (left) for (var k = 0; k < pad; k++) Out((byte)' ');
            }
            if (argi != a.Length) throw Fail("printf に、書式の % の数より多い値を渡した。");
            return output.Count - start;
        }

        private int Scanf(Val[] a)
        {
            if (!hasInput) throw Fail("この画面には入力の欄が無いので、scanf は使えない（値はコードの中に書く）。", CErrorKind.Unsupported);
            var fmt = CString(a[0], "scanf の書式");
            var argi = 1;
            var done = 0;
            for (var i = 0; i < fmt.Length; i++)
            {
                var c = fmt[i];
                if (c == ' ' || c == '\t' || c == '\n')
                {
                    while (inPos < input.Length && char.IsWhiteSpace(input[inPos])) inPos++;
                    continue;
                }
                if (c == '%' && i + 1 < fmt.Length && fmt[i + 1] == 'd')
                {
                    i++;
                    while (inPos < input.Length && char.IsWhiteSpace(input[inPos])) inPos++;
                    if (inPos >= input.Length) return done == 0 ? -1 : done;
                    var s = inPos;
                    if (input[inPos] == '-' || input[inPos] == '+') inPos++;
                    var ds = inPos;
                    while (inPos < input.Length && input[inPos] >= '0' && input[inPos] <= '9') inPos++;
                    if (inPos == ds) { inPos = s; return done; }
                    if (!long.TryParse(input.Substring(s, inPos - s), out var v) || v < int.MinValue || v > int.MaxValue)
                        throw Fail("scanf で読んだ数 " + input.Substring(s, inPos - s) + " が int に入りきらない。");
                    Write(a[argi++], 4, Val.Int((int)v), "scanf の " + (argi - 1) + " つ目の %d");
                    done++;
                    continue;
                }
                if (c == '%') throw Fail("scanf の書式は %d だけ対応している。", CErrorKind.Unsupported);
                if (inPos < input.Length && input[inPos] == c) { inPos++; continue; }
                return inPos >= input.Length && done == 0 ? -1 : done;
            }
            return done;
        }
    }
}
