using System.Collections.Generic;
using System.Linq;

namespace ILW.CLang
{
    public enum TypeKind { Void, Char, Int, Pointer, Array, Struct, Function }

    /// <summary>構造体の中身：名前・並び（名前・型・先頭からのバイト数）。大きさと揃え方は gcc（x86-64）と同じ。</summary>
    public sealed class StructInfo
    {
        public StructInfo(string tag) { Tag = tag; }
        public string Tag { get; }
        public List<(string name, CType type, int offset)> Fields { get; } = new List<(string, CType, int)>();
        public bool Complete { get; private set; }
        public int Size { get; private set; }
        public int Align { get; private set; } = 1;

        public void Finish()
        {
            var off = 0;
            var align = 1;
            for (var i = 0; i < Fields.Count; i++)
            {
                var (n, t, _) = Fields[i];
                off = (off + t.Align - 1) / t.Align * t.Align;
                Fields[i] = (n, t, off);
                off += t.Size;
                if (t.Align > align) align = t.Align;
            }
            Size = (off + align - 1) / align * align;
            Align = align;
            Complete = true;
        }

        public (string name, CType type, int offset)? Field(string name)
        {
            foreach (var f in Fields) if (f.name == name) return f;
            return null;
        }
    }

    /// <summary>型（不変）。int は 4 バイト、char は 1 バイト（符号つき）、ポインタは 8 バイト（gcc の x86-64 と同じ）。</summary>
    public sealed class CType
    {
        public static readonly CType Void = new CType(TypeKind.Void);
        public static readonly CType Char = new CType(TypeKind.Char);
        public static readonly CType Int = new CType(TypeKind.Int);
        public static readonly CType VoidPtr = PointerTo(Void);
        public static readonly CType CharPtr = PointerTo(Char);

        private CType(TypeKind kind) { Kind = kind; }

        public TypeKind Kind { get; private set; }
        /// <summary>ポインタの指す先・配列の要素・関数の返す型。</summary>
        public CType Elem { get; private set; }
        /// <summary>配列の要素の数（大きさを書かない配列は −1）。</summary>
        public int Length { get; private set; }
        public StructInfo Struct { get; private set; }
        public IReadOnlyList<CType> Params { get; private set; }

        public static CType PointerTo(CType t) => new CType(TypeKind.Pointer) { Elem = t };
        public static CType ArrayOf(CType t, int n) => new CType(TypeKind.Array) { Elem = t, Length = n };
        public static CType StructOf(StructInfo s) => new CType(TypeKind.Struct) { Struct = s };
        public static CType FunctionOf(CType ret, IEnumerable<CType> ps) => new CType(TypeKind.Function) { Elem = ret, Params = ps.ToList() };

        public int Size
        {
            get
            {
                switch (Kind)
                {
                    case TypeKind.Char: return 1;
                    case TypeKind.Int: return 4;
                    case TypeKind.Pointer: return 8;
                    case TypeKind.Array: return Length < 0 ? 0 : Elem.Size * Length;
                    case TypeKind.Struct: return Struct.Size;
                    default: return 1;
                }
            }
        }

        public int Align => Kind == TypeKind.Array ? Elem.Align : Kind == TypeKind.Struct ? Struct.Align : Size;

        public bool IsInteger => Kind == TypeKind.Int || Kind == TypeKind.Char;
        public bool IsPointer => Kind == TypeKind.Pointer;
        public bool IsScalar => IsInteger || IsPointer;
        public bool IsVoid => Kind == TypeKind.Void;
        public bool IsComplete => Kind == TypeKind.Struct ? Struct.Complete : Kind == TypeKind.Array ? Length >= 0 && Elem.IsComplete : Kind != TypeKind.Void && Kind != TypeKind.Function;

        public bool SameAs(CType o)
        {
            if (ReferenceEquals(this, o)) return true;
            if (o == null || Kind != o.Kind) return false;
            switch (Kind)
            {
                case TypeKind.Pointer: return Elem.SameAs(o.Elem);
                case TypeKind.Array: return Length == o.Length && Elem.SameAs(o.Elem);
                case TypeKind.Struct: return ReferenceEquals(Struct, o.Struct);
                case TypeKind.Function:
                    return Elem.SameAs(o.Elem) && Params.Count == o.Params.Count && Params.Zip(o.Params, (a, b) => a.SameAs(b)).All(x => x);
                default: return true;
            }
        }

        /// <summary>配列は先頭の要素へのポインタに（式の中で使うとき）。</summary>
        public CType Decay() => Kind == TypeKind.Array ? PointerTo(Elem) : this;

        public override string ToString() => Describe("");

        private string Describe(string inner)
        {
            switch (Kind)
            {
                case TypeKind.Void: return "void" + Sp(inner);
                case TypeKind.Char: return "char" + Sp(inner);
                case TypeKind.Int: return "int" + Sp(inner);
                case TypeKind.Struct: return "struct " + Struct.Tag + Sp(inner);
                case TypeKind.Pointer:
                    return Elem.Kind == TypeKind.Array || Elem.Kind == TypeKind.Function ? Elem.Describe("(*" + inner + ")") : Elem.Describe("*" + inner);
                case TypeKind.Array: return Elem.Describe(inner + "[" + (Length < 0 ? "" : Length.ToString()) + "]");
                default: return Elem.Describe(inner + "(" + string.Join(", ", Params.Select(p => p.ToString())) + ")");
            }
        }

        private static string Sp(string inner) => inner.Length == 0 ? "" : inner.StartsWith("[") || inner.StartsWith("(") && !inner.StartsWith("(*") ? inner : " " + inner;
    }
}
