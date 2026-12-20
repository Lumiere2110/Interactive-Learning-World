using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ILW.CLang
{
    /// <summary>記憶の図のマス 1 つ（int・char・ポインタ 1 つ分）。</summary>
    public sealed class MemCellView
    {
        public string Label;
        public string Value;
        /// <summary>まだ値を入れていない（「？」）。</summary>
        public bool Unset;
        public int Obj;
        public int Off;
        public int Size;
        /// <summary>ポインタなら指している記憶の番号（0 は指していない・NULL）と、先頭からのバイト。</summary>
        public int TargetObj;
        public int TargetOff;
    }

    /// <summary>変数 1 つ・malloc 1 回分の箱。Rows は 1 行（ふつうの変数・1 次元配列）か、要素ごとの行（2 次元配列・struct の配列）。</summary>
    public sealed class MemBoxView
    {
        public int Obj;
        public string Title;
        public string TypeText;
        public MemKind Kind;
        public List<string> RowLabels = new List<string>();
        public List<List<MemCellView>> Rows = new List<List<MemCellView>>();
        /// <summary>出しきれなかったときの説明（無ければ null）。</summary>
        public string Note;
    }

    public sealed class FrameView
    {
        public string Function;
        public int Line;
        public List<MemBoxView> Vars = new List<MemBoxView>();
    }

    public sealed class MemoryView
    {
        /// <summary>一度も読み書きしていない箱（malloc した直後など）を 1 つのマスで見せるときの文。</summary>
        public const string UnsetBoxText = "まだ読み書きしていない";

        /// <summary>呼び出しの積み重ね（今の関数が先頭）。</summary>
        public List<FrameView> Frames = new List<FrameView>();
        /// <summary>出していない下の呼び出しの数。</summary>
        public int HiddenFrames;
        public List<MemBoxView> Globals = new List<MemBoxView>();
        public List<MemBoxView> Heap = new List<MemBoxView>();
        public int FreedCount;

        public IEnumerable<MemBoxView> AllBoxes => Frames.SelectMany(f => f.Vars).Concat(Globals).Concat(Heap);
    }

    public sealed partial class Machine
    {
        /// <summary>出す呼び出しの数・1 行のマスの数・行の数の上限（出しきれないときは箱に書く）。</summary>
        public const int ViewFrames = 6, ViewCells = 32, ViewRows = 12;

        /// <summary>今の記憶の図（設計書 6 章の中央）。値を入れていない所は「？」。</summary>
        public MemoryView Snapshot()
        {
            var v = new MemoryView();
            if (!inMain) return v;
            for (var i = frames.Count - 1; i >= 0; i--)
            {
                if (v.Frames.Count >= ViewFrames) { v.HiddenFrames = i + 1; break; }
                var fr = frames[i];
                var fv = new FrameView
                {
                    Function = fr.F.Name,
                    Line = i == frames.Count - 1 ? PausedLine : (fr.Pc > 0 ? fr.F.Code[fr.Pc - 1].Line : fr.F.Line),
                };
                for (var k = 0; k < fr.Locals.Length; k++)
                    if (objects.TryGetValue(fr.Locals[k], out var o) && o.Data != null)
                        fv.Vars.Add(Box(o, fr.F.Locals[k].Type, fr.F.Locals[k].Name));
                v.Frames.Add(fv);
            }
            for (var g = 0; g < prog.Globals.Count; g++)
                if (objects.TryGetValue(globalObj[g], out var o) && o.Data != null)
                    v.Globals.Add(Box(o, prog.Globals[g].Type, prog.Globals[g].Name));
            foreach (var o in objects.Values.Where(x => x.Kind == MemKind.Heap).OrderBy(x => x.Id))
            {
                if (o.Freed) { v.FreedCount++; continue; }
                v.Heap.Add(HeapBox(o));
            }
            return v;
        }

        private MemBoxView Box(MemObj o, CType t, string name)
        {
            var b = new MemBoxView { Obj = o.Id, Title = name, TypeText = t.ToString(), Kind = o.Kind };
            if (t.Kind == TypeKind.Array && (t.Elem.Kind == TypeKind.Array || t.Elem.Kind == TypeKind.Struct))
                Rows(b, o, t.Elem, t.Length, 0, "");
            else
            {
                var cells = new List<MemCellView>();
                Leaves(o, t, 0, "", cells);
                Cap(b, cells);
                b.Rows.Add(cells);
                b.RowLabels.Add("");
            }
            return b;
        }

        private MemBoxView HeapBox(MemObj o)
        {
            var b = new MemBoxView { Obj = o.Id, Title = "#" + o.Id, Kind = MemKind.Heap };
            if (o.ShapeStruct != null && o.ShapeStruct.Size > 0 && o.Size % o.ShapeStruct.Size == 0)
            {
                var n = o.Size / o.ShapeStruct.Size;
                b.TypeText = o.Line + " 行目の malloc（" + o.ShapeStruct + (n > 1 ? " × " + n : "") + " として使用）";
                if (n == 1)
                {
                    var cells = new List<MemCellView>();
                    Leaves(o, o.ShapeStruct, 0, "", cells);
                    Cap(b, cells);
                    b.Rows.Add(cells);
                    b.RowLabels.Add("");
                }
                else Rows(b, o, o.ShapeStruct, n, 0, "");
                return b;
            }
            if (o.ShapeKind > 0 && o.Size % o.ShapeKind == 0)
            {
                var t = o.ShapeKind == 1 ? CType.Char : o.ShapeKind == 4 ? CType.Int : CType.VoidPtr;
                var n = o.Size / o.ShapeKind;
                b.TypeText = o.Line + " 行目の malloc（" + t + (n > 1 ? " × " + n : "") + " として使用）";
                var cells = new List<MemCellView>();
                Leaves(o, n > 1 ? CType.ArrayOf(t, n) : t, 0, "", cells);
                Cap(b, cells);
                b.Rows.Add(cells);
                b.RowLabels.Add("");
                return b;
            }
            b.TypeText = o.Line + " 行目の malloc（" + o.Size + " バイト）";
            b.Rows.Add(new List<MemCellView> { new MemCellView { Label = "", Value = MemoryView.UnsetBoxText, Unset = true, Obj = o.Id, Off = 0, Size = o.Size } });
            b.RowLabels.Add("");
            return b;
        }

        private void Rows(MemBoxView b, MemObj o, CType elem, int count, int baseOff, string path)
        {
            var shown = System.Math.Min(count, ViewRows);
            for (var r = 0; r < shown; r++)
            {
                var cells = new List<MemCellView>();
                Leaves(o, elem, baseOff + r * elem.Size, "", cells);
                Cap(b, cells);
                b.Rows.Add(cells);
                b.RowLabels.Add(path + "[" + r + "]");
            }
            if (count > shown) b.Note = (b.Note == null ? "" : b.Note + " ") + "ほかに " + (count - shown) + " 行（表示を省略）";
        }

        private void Cap(MemBoxView b, List<MemCellView> cells)
        {
            if (cells.Count <= ViewCells) return;
            var more = cells.Count - ViewCells;
            cells.RemoveRange(ViewCells, more);
            if (b.Note == null || !b.Note.Contains("マス")) b.Note = (b.Note == null ? "" : b.Note + " ") + "1 行のマスは " + ViewCells + " 個まで表示（ほかは省略）";
        }

        /// <summary>型をたどって、int・char・ポインタのマスに分ける。</summary>
        private void Leaves(MemObj o, CType t, int off, string path, List<MemCellView> cells)
        {
            if (cells.Count > ViewCells) return;
            switch (t.Kind)
            {
                case TypeKind.Array:
                    for (var i = 0; i < t.Length && cells.Count <= ViewCells; i++) Leaves(o, t.Elem, off + i * t.Elem.Size, path + "[" + i + "]", cells);
                    return;
                case TypeKind.Struct:
                    foreach (var f in t.Struct.Fields) Leaves(o, f.type, off + f.offset, path.Length == 0 ? f.name : path + "." + f.name, cells);
                    return;
                default:
                    cells.Add(Cell(o, t, off, path));
                    return;
            }
        }

        private MemCellView Cell(MemObj o, CType t, int off, string label)
        {
            var kind = t.Kind == TypeKind.Char ? 1 : t.Kind == TypeKind.Int ? 4 : 8;
            var c = new MemCellView { Label = label, Obj = o.Id, Off = off, Size = kind };
            if (off + kind > o.Size) { c.Value = "？"; c.Unset = true; return c; }
            for (var k = 0; k < kind; k++)
                if (!o.Init[off + k]) { c.Value = "？"; c.Unset = true; return c; }
            if (kind == 8)
            {
                if (o.Ptrs != null && o.Ptrs.TryGetValue(off, out var p))
                {
                    c.Value = ShowPointer(p);
                    if (objects.TryGetValue(p.Obj, out var to) && !to.Freed && to.Kind != MemKind.String) { c.TargetObj = p.Obj; c.TargetOff = p.Num; }
                }
                else
                {
                    var zero = true;
                    for (var k = 0; k < 8; k++) if (o.Data[off + k] != 0) zero = false;
                    c.Value = zero ? "NULL" : "？";
                    c.Unset = !zero;
                }
                return c;
            }
            if (kind == 4) { c.Value = System.BitConverter.ToInt32(o.Data, off).ToString(CultureInfo.InvariantCulture); return c; }
            c.Value = ShowChar((sbyte)o.Data[off]);
            return c;
        }
    }
}
