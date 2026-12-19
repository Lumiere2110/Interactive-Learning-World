using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace ILW.CLang
{
    public enum StepEventKind { Read, Write, Cond, Call, Return, Output, Malloc, Free, Stop }

    /// <summary>1 歩の間に起きたこと 1 つ（説明の文に使う）。値は起きたときの文字で持つ。</summary>
    public sealed class StepEvent
    {
        public StepEventKind Kind;
        public string Text;
        public string Value;
        public int Obj;
        public int Off;
        public int Size;
    }

    public enum StepMode
    {
        /// <summary>1 歩：次の文まで（関数の中にも入る）。関数から戻ったところでも止まる。</summary>
        Into,
        /// <summary>1 行：次の文まで。ただし呼んだ関数の中では止まらない。</summary>
        Over,
    }

    /// <summary>
    /// 1 歩ずつの実行と、戻る（設計書 6 章・8 章の 4）。
    /// 戻る方法は設計書のとおり「何を変えたか（前の値つき）」の列：記憶のバイト・記憶の作成と解放・行の回数などを
    /// 変える前に、元に戻す処理を <see cref="undo"/> に積む。歩の始めには、小さな状態（呼び出しの位置・計算の途中の値・数）を持つ。
    /// 歩の区切り：次に実行する命令が文の始め（Stmt）のとき、または関数から戻った直後。
    /// </summary>
    public sealed partial class Machine
    {
        private bool rec;
        private readonly List<Action> undo = new List<Action>();
        private List<StepEvent> events;
        private bool returned;

        private sealed class StepRecord
        {
            public int UndoStart;
            public Frame[] Frames;
            public int[] Pcs;
            public Val[] Stack;
            public long Steps;
            public bool InMain;
            public int InPos;
            public int OutCount;
            public int NextId;
            public long MemUsed;
            public RunState State;
            public CDiagnostic Error;
            public int ExitCode;
            public int NotesCount;
            public Instr Cur;
            public bool Returned;
            public int Depth;
            public List<StepEvent> Events = new List<StepEvent>();
            public int DroppedEvents;
        }

        /// <summary>1 歩の説明に持つ出来事の数の上限（ループの多い歩でも記録が大きくならないように）。</summary>
        public const int MaxEventsPerStep = 40;

        private readonly List<StepRecord> history = new List<StepRecord>();
        /// <summary>操作（1 歩・1 行）ごとの、最初の記録の番号。戻るは 1 操作ずつ。</summary>
        private readonly List<int> groups = new List<int>();
        private bool midStep;
        private int overDepth;
        private int executedInRecord;

        /// <summary>1 歩ずつ見ている（StartDebug の後）。</summary>
        public bool Debugging { get; private set; }
        /// <summary>記録の数が上限に達して、記録をやめた（この後は戻れない）。</summary>
        public bool HistoryFull { get; private set; }
        /// <summary>記録している歩の数。</summary>
        public int HistoryCount => history.Count;
        /// <summary>戻れる操作の数。</summary>
        public int BackCount => HistoryFull ? 0 : groups.Count;
        /// <summary>1 歩・1 行の途中（呼んだ関数の中を実行中など。次のフレームで続ける）。</summary>
        public bool MidStep => midStep;

        /// <summary>止まっている所の行（次に実行する文の行。関数から戻った直後なら、呼んだ式の行）。</summary>
        public int PausedLine
        {
            get
            {
                if (frames.Count == 0) return curInstr.Line;
                var fr = frames[frames.Count - 1];
                if (fr.Pc < fr.F.Code.Count && fr.F.Code[fr.Pc].Op == Op.Stmt && !returned) return fr.F.Code[fr.Pc].Line;
                return fr.Pc > 0 ? fr.F.Code[fr.Pc - 1].Line : curInstr.Line;
            }
        }

        /// <summary>今、関数から戻った直後で止まっている。</summary>
        public bool JustReturned => returned;

        private bool AtBoundary
        {
            get
            {
                if (State != RunState.Running || frames.Count == 0 || !inMain) return false;
                if (returned) return true;
                var fr = frames[frames.Count - 1];
                return fr.Pc < fr.F.Code.Count && fr.F.Code[fr.Pc].Op == Op.Stmt;
            }
        }

        /// <summary>
        /// 1 歩ずつ見る準備：グローバル変数の初期化を済ませ、main の最初の文の前で止める（ここまでは記録しない）。
        /// </summary>
        public void StartDebug()
        {
            if (Debugging) return;
            Debugging = true;
            try
            {
                while (State == RunState.Running && !(inMain && AtBoundary)) Exec();
            }
            catch (StopRun s) { Stop(s.D); }
            returned = false;
        }

        /// <summary>
        /// 1 歩（または 1 行）進める。命令を最大 budget 個実行し、歩が終わったら（区切りに着いた・終わった・止まった）true。
        /// false なら歩の途中（呼んだ関数の中など）なので、次のフレームでもう一度呼ぶ。
        /// </summary>
        public bool Advance(StepMode mode, long budget)
        {
            if (!Debugging) throw new InvalidOperationException("StartDebug の後に使う。");
            if (State != RunState.Running) { midStep = false; return true; }
            if (!midStep)
            {
                midStep = true;
                overDepth = mode == StepMode.Over ? frames.Count : int.MaxValue;
                if (!HistoryFull) groups.Add(history.Count);
                BeginRecord();
            }
            try
            {
                while (budget-- > 0)
                {
                    if (State != RunState.Running) break;
                    if (executedInRecord > 0 && AtBoundary)
                    {
                        if (Reached) break;
                        BeginRecord(); // 1 行で関数の中を通るときも、中の歩を 1 つずつ記録する（戻るときに正確に戻すため）
                    }
                    Exec();
                    executedInRecord++;
                }
            }
            catch (StopRun s)
            {
                Stop(s.D);
                if (events != null) Note(StepEventKind.Stop, s.D.Message, null);
            }
            if (State == RunState.Running && !(executedInRecord > 0 && AtBoundary && Reached)) return false;
            midStep = false;
            events = null;
            return true;
        }

        /// <summary>
        /// 区切りで止まるか。1 歩はどの区切りでも止まる。1 行は、同じ深さの次の文か、今の関数から戻ったところで止まる
        /// （呼んだ関数から同じ行へ戻ってきたところでは止まらない）。
        /// </summary>
        private bool Reached => frames.Count < overDepth || (frames.Count == overDepth && !returned);

        /// <summary>記録をやめて、最後まで（または止まるまで）少しずつ実行する。記録の上限を超えたときに使う。</summary>
        public RunState RunFree(long budget)
        {
            rec = false;
            events = null;
            midStep = false;
            return Run(budget);
        }

        private void BeginRecord()
        {
            executedInRecord = 0;
            if (HistoryFull || history.Count >= limits.MaxHistory)
            {
                if (!HistoryFull) { HistoryFull = true; groups.Clear(); }
                rec = false;
                events = null;
                return;
            }
            rec = true;
            var r = new StepRecord
            {
                UndoStart = undo.Count,
                Frames = frames.ToArray(),
                Pcs = frames.Select(f => f.Pc).ToArray(),
                Stack = stack.Take(sp).ToArray(),
                Steps = Steps,
                InMain = inMain,
                InPos = inPos,
                OutCount = output.Count,
                NextId = nextId,
                MemUsed = memUsed,
                State = State,
                Error = Error,
                ExitCode = ExitCode,
                NotesCount = Notes.Count,
                Cur = curInstr,
                Returned = returned,
                Depth = frames.Count,
            };
            history.Add(r);
            events = r.Events;
        }

        /// <summary>1 操作（1 歩・1 行）戻る。戻れなければ false。</summary>
        public bool Back()
        {
            if (!Debugging || midStep || BackCount == 0) return false;
            var start = groups[groups.Count - 1];
            groups.RemoveAt(groups.Count - 1);
            while (history.Count > start) UndoLast();
            events = null;
            rec = false;
            return true;
        }

        /// <summary>最初（main の最初の文の前）へ戻る。</summary>
        public bool ToStart()
        {
            if (BackCount == 0 || midStep) return false;
            while (Back()) { }
            return true;
        }

        private void UndoLast()
        {
            var r = history[history.Count - 1];
            history.RemoveAt(history.Count - 1);
            for (var i = undo.Count - 1; i >= r.UndoStart; i--) undo[i]();
            undo.RemoveRange(r.UndoStart, undo.Count - r.UndoStart);
            frames.Clear();
            frames.AddRange(r.Frames);
            for (var i = 0; i < r.Frames.Length; i++) r.Frames[i].Pc = r.Pcs[i];
            if (stack.Length < r.Stack.Length) stack = new Val[Math.Max(256, r.Stack.Length * 2)];
            Array.Copy(r.Stack, stack, r.Stack.Length);
            sp = r.Stack.Length;
            Steps = r.Steps;
            inMain = r.InMain;
            inPos = r.InPos;
            output.RemoveRange(r.OutCount, output.Count - r.OutCount);
            nextId = r.NextId;
            memUsed = r.MemUsed;
            State = r.State;
            Error = r.Error;
            ExitCode = r.ExitCode;
            Notes.RemoveRange(r.NotesCount, Notes.Count - r.NotesCount);
            curInstr = r.Cur;
            returned = r.Returned;
        }

        // ---- 変えたことの記録（Machine.cs から呼ぶ）----

        /// <summary>記憶の off から len バイトを変える前に、元の値を積む。</summary>
        private void Touch(MemObj o, int off, int len)
        {
            if (!rec) return;
            var data = new byte[len];
            var init = new bool[len];
            Array.Copy(o.Data, off, data, 0, len);
            Array.Copy(o.Init, off, init, 0, len);
            var lo = off - 7;
            var hi = off + len;
            var wasNull = o.Ptrs == null;
            var saved = o.Ptrs?.Where(kv => kv.Key >= lo && kv.Key < hi).ToList();
            undo.Add(() =>
            {
                Array.Copy(data, 0, o.Data, off, len);
                Array.Copy(init, 0, o.Init, off, len);
                if (o.Ptrs != null) foreach (var k in o.Ptrs.Keys.Where(k => k >= lo && k < hi).ToList()) o.Ptrs.Remove(k);
                if (saved != null && saved.Count > 0)
                {
                    if (o.Ptrs == null) o.Ptrs = new Dictionary<int, Val>();
                    foreach (var kv in saved) o.Ptrs[kv.Key] = kv.Value;
                }
                else if (wasNull && o.Ptrs != null && o.Ptrs.Count == 0) o.Ptrs = null;
            });
        }

        /// <summary>malloc した記憶を、はじめて読み書きした大きさを覚える（記憶の図に出すため）。</summary>
        private void Shape(MemObj o, int kind)
        {
            if (o.Kind != MemKind.Heap || o.ShapeKind != 0 || o.ShapeStruct != null) return;
            if (rec) undo.Add(() => o.ShapeKind = 0);
            o.ShapeKind = kind;
        }

        private void Note(StepEventKind kind, string text, string value, int obj = 0, int off = 0, int size = 0)
        {
            var r = history.Count > 0 ? history[history.Count - 1] : null;
            if (events.Count >= MaxEventsPerStep) { if (r != null && ReferenceEquals(r.Events, events)) r.DroppedEvents++; return; }
            events.Add(new StepEvent { Kind = kind, Text = text, Value = value, Obj = obj, Off = off, Size = size });
        }

        private void NoteBuiltin(BuiltinFn fn, Val[] a, Val r, int before)
        {
            switch (fn)
            {
                case BuiltinFn.Printf:
                case BuiltinFn.Putchar:
                    Note(StepEventKind.Output, fn == BuiltinFn.Printf ? "printf" : "putchar",
                        Encoding.UTF8.GetString(output.GetRange(before, output.Count - before).ToArray()));
                    break;
                case BuiltinFn.Malloc:
                    Note(StepEventKind.Malloc, "malloc(" + a[0].Num + ")", Show(r, 8), r.Obj, 0, a[0].Num);
                    break;
                case BuiltinFn.Free:
                    Note(StepEventKind.Free, "free", a[0].Obj == 0 ? "NULL（何もしない）" : "#" + a[0].Obj);
                    break;
                case BuiltinFn.Strlen:
                    Note(StepEventKind.Call, "strlen", r.Num.ToString(CultureInfo.InvariantCulture));
                    break;
                case BuiltinFn.Scanf:
                    Note(StepEventKind.Call, "scanf", r.Num.ToString(CultureInfo.InvariantCulture));
                    break;
            }
        }

        /// <summary>値を画面の文字にする（kind：1 char・4 int・8 ポインタ）。</summary>
        public string Show(Val v, int kind)
        {
            if (kind == 8 || v.IsPointer) return ShowPointer(v);
            if (kind == 1) return ShowChar(v.Num);
            return v.Num.ToString(CultureInfo.InvariantCulture);
        }

        private static string ShowChar(int c)
        {
            if (c >= 0x20 && c < 0x7F) return "'" + (char)c + "'";
            if (c == '\n') return "'\\n'";
            if (c == 0) return "'\\0'";
            return c.ToString(CultureInfo.InvariantCulture);
        }

        private string ShowPointer(Val v)
        {
            if (v.Obj <= 0) return "NULL";
            if (!objects.TryGetValue(v.Obj, out var o)) return "→（無くなったローカル変数）";
            if (o.Freed) return "→（free した記憶）";
            if (o.Kind == MemKind.String) return "→ 文字列 \"" + Escape(o.Data, v.Num) + "\"";
            if (o.Kind == MemKind.Heap) return "→ #" + o.Id + HeapPath(o, v.Num);
            return "→ " + (v.Num < o.Size ? PathOf(o, v.Num) : o.Name + " の終わり");
        }

        private static string HeapPath(MemObj o, int off)
        {
            if (off == 0) return "";
            if (off >= o.Size) return " の終わり";
            var es = o.ShapeStruct?.Size ?? o.ShapeKind;
            if (es > 0 && off % es == 0) return "[" + off / es + "]";
            return " の " + off + " バイト目";
        }

        private static string Escape(byte[] data, int from)
        {
            var sb = new StringBuilder();
            for (var k = from; k < data.Length && data[k] != 0 && sb.Length < 24; k++) sb.Append(data[k] == '\n' ? "\\n" : ((char)data[k]).ToString());
            return sb.ToString();
        }

        // ---- 説明の文 ----

        /// <summary>最後の操作（1 歩・1 行）で起きたことの説明（戻った後は、その前の操作の説明）。</summary>
        public IReadOnlyList<string> LastStepText()
        {
            if (groups.Count == 0 || history.Count == 0) return new string[0];
            var start = groups[groups.Count - 1];
            var recs = history.Skip(start).ToList();
            var baseDepth = recs[0].Depth;
            var lines = new List<string>();
            if (recs.Count > 1) lines.Add("（呼んだ関数の中を " + (recs.Count - 1) + " 歩進めた）");
            foreach (var r in recs)
            {
                if (r.Depth > baseDepth) continue;
                lines.AddRange(Describe(r.Events));
                if (r.DroppedEvents > 0) lines.Add("（ほかに " + r.DroppedEvents + " 件の処理）");
            }
            return lines;
        }

        /// <summary>最後の操作で書き換えた場所（記憶の番号・先頭からのバイト・大きさ）。記憶の図で光らせる。</summary>
        public IReadOnlyList<(int obj, int off, int size)> LastWrites()
        {
            if (groups.Count == 0) return new (int, int, int)[0];
            return history.Skip(groups[groups.Count - 1]).SelectMany(r => r.Events)
                .Where(e => (e.Kind == StepEventKind.Write || e.Kind == StepEventKind.Malloc) && e.Obj > 0)
                .Select(e => (e.Obj, e.Off, e.Size)).ToList();
        }

        public static IEnumerable<string> Describe(IReadOnlyList<StepEvent> list)
        {
            var reads = new List<string>();
            foreach (var e in list)
            {
                if (e.Kind == StepEventKind.Read)
                {
                    var s = e.Text + " = " + e.Value;
                    if (!reads.Contains(s)) reads.Add(s);
                    continue;
                }
                if (reads.Count > 0) { yield return "読んだ値：" + string.Join("、", reads); reads.Clear(); }
                switch (e.Kind)
                {
                    case StepEventKind.Write: yield return e.Value == null ? e.Text + " から後ろ " + e.Size + " バイトを 0 で埋めた（初期化子に書いていない残り）" : e.Text + " に " + e.Value + " を入れた"; break;
                    case StepEventKind.Cond: yield return "条件 " + e.Text + " の値は " + e.Value; break;
                    case StepEventKind.Call: yield return e.Value == null ? e.Text + " を呼んだ" : e.Text + " を呼んだ（結果 " + e.Value + "）"; break;
                    case StepEventKind.Return: yield return e.Value == null ? e.Text + " から戻った" : e.Text + " が " + e.Value + " を返した"; break;
                    case StepEventKind.Output: yield return e.Text + " で「" + e.Value.Replace("\n", "\\n") + "」を出力した"; break;
                    case StepEventKind.Malloc: yield return e.Text + " で記憶 #" + e.Obj + " を確保した"; break;
                    case StepEventKind.Free: yield return "free で " + e.Value + " を解放した"; break;
                    case StepEventKind.Stop: yield return "止まった：" + e.Text; break;
                }
            }
            if (reads.Count > 0) yield return "読んだ値：" + string.Join("、", reads);
        }

        // ---- 状態を文字にする（テスト用：戻った状態と、実行し直した状態が同じかを比べる）----

        public string DumpState()
        {
            var sb = new StringBuilder();
            sb.Append("state ").Append(State).Append(" err ").Append(Error?.ToString() ?? "-").Append(" exit ").Append(ExitCode)
              .Append(" steps ").Append(Steps).Append(" main ").Append(inMain).Append(" in ").Append(inPos)
              .Append(" next ").Append(nextId).Append(" mem ").Append(memUsed).Append(" ret ").Append(returned).Append('\n');
            foreach (var f in frames) sb.Append("frame ").Append(f.F.Name).Append(' ').Append(f.Pc).Append(' ').Append(string.Join(",", f.Locals)).Append('\n');
            sb.Append("stack ").Append(string.Join(",", stack.Take(sp).Select(v => v.ToString()))).Append('\n');
            foreach (var o in objects.Values.OrderBy(o => o.Id))
            {
                sb.Append("obj ").Append(o.Id).Append(' ').Append(o.Kind).Append(' ').Append(o.Freed).Append(' ').Append(o.ShapeKind).Append(' ').Append(o.ShapeStruct?.ToString() ?? "-").Append(' ');
                if (o.Data == null) sb.Append("released");
                else
                {
                    for (var k = 0; k < o.Size; k++) sb.Append(o.Init[k] ? o.Data[k].ToString("x2") : "??");
                    if (o.Ptrs != null) foreach (var kv in o.Ptrs.OrderBy(kv => kv.Key)) sb.Append(' ').Append(kv.Key).Append('=').Append(kv.Value);
                }
                sb.Append('\n');
            }
            sb.Append("out ").Append(Convert.ToBase64String(output.ToArray())).Append('\n');
            sb.Append("notes ").Append(string.Join("|", Notes)).Append('\n');
            sb.Append("lines ").Append(string.Join(",", LineCounts.OrderBy(kv => kv.Key).Select(kv => kv.Key + ":" + kv.Value))).Append('\n');
            return sb.ToString();
        }
    }
}
