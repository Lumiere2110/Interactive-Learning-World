using System;
using System.Collections.Generic;
using System.Linq;

namespace ILW.Algo.Core
{
    /// <summary>
    /// 再帰の教材（第 6 段階）。操作の並びの形で、1 つの操作（fact n・fib n）が関数を 1 回呼ぶ。
    /// 呼び出しは Call（名前が関数、A が引数）と Leave（Result が戻り値）で記録し、表示は記録から呼び出しの木を作る（<see cref="CallTree"/>）。
    /// </summary>
    public interface IRecursionAlgorithm : IStructureAlgorithm
    {
        /// <summary>この書き方で呼ぶ操作の種類の番号。</summary>
        int RunCode(string variantId);

        /// <summary>引数 n の上限（下限は 0）。表示と記録の長さで決めた。</summary>
        int MaxArg(string variantId);

        /// <summary>関数の名前（fact・fib）。</summary>
        string Function(string variantId);
    }

    /// <summary>呼び出しの木の 1 つの呼び出し。</summary>
    public sealed class CallNode
    {
        public int Id;
        /// <summary>呼んだ側の呼び出し（一番外は −1）。</summary>
        public int Parent;
        public string Function;
        public int Arg;
        public int Depth;
        /// <summary>戻り値（まだ戻っていなければ null）。</summary>
        public int? Result;
        /// <summary>親から何番目に呼ばれたか（0 から）。</summary>
        public int ChildIndex;
        public readonly List<int> Children = new List<int>();
    }

    /// <summary>記録の Call・Leave から、処理 k の時点までの呼び出しの木を作る（表示・テスト・問題で共通）。</summary>
    public static class CallTree
    {
        public static List<CallNode> Build(Trace t, int k)
        {
            var nodes = new List<CallNode>();
            var stack = new Stack<int>();
            for (var j = 0; j < Math.Min(k, t.Length); j++)
            {
                var e = t.Events[j];
                if (e.Kind == EventKind.Call)
                {
                    var parent = stack.Count > 0 ? stack.Peek() : -1;
                    var node = new CallNode
                    {
                        Id = nodes.Count, Parent = parent, Function = e.Name, Arg = e.A, Depth = stack.Count,
                        ChildIndex = parent < 0 ? 0 : nodes[parent].Children.Count,
                    };
                    if (parent >= 0) nodes[parent].Children.Add(node.Id);
                    nodes.Add(node);
                    stack.Push(node.Id);
                }
                else if (e.Kind == EventKind.Leave)
                {
                    if (stack.Count == 0) throw new InvalidOperationException("呼び出していないのに戻った（処理 " + j + "）。");
                    nodes[stack.Pop()].Result = e.Result;
                }
            }
            return nodes;
        }

        /// <summary>今動いている呼び出し（一番深い、まだ戻っていない呼び出し。無ければ −1）。</summary>
        public static int Active(IReadOnlyList<CallNode> nodes)
        {
            for (var i = nodes.Count - 1; i >= 0; i--)
                if (nodes[i].Result == null) return i;
            return -1;
        }
    }

    /// <summary>
    /// 文字列の探索の教材（第 6 段階：素朴な方法と KMP 法）。操作 1 = text c（文字列 T の後ろに 1 文字）、2 = pattern c（パターン P の後ろに 1 文字）、3 = search。
    /// 文字は a・b・c で、操作と記録には文字の番号（a = 97。C の char と同じ）を入れる。
    /// </summary>
    public interface IStringSearchAlgorithm : IStructureAlgorithm
    {
        int RunCode(string variantId);

        /// <summary>この書き方が失敗関数 fail を作るか（KMP 法）。</summary>
        bool UsesFail(string variantId);

        /// <summary>画面の読み方（文字列・パターン・今のずれ・fail・見つかった位置）。</summary>
        StringView View(ArrayState state, string variantId);

        /// <summary>文字列とパターンを文字で（問題の文に使う）。例「文字列 T = "abcab"、パターン P = "ab"」。</summary>
        string StringsText(ArrayState state);
    }

    /// <summary>文字列の装置に出すもの。</summary>
    public sealed class StringView
    {
        public string Text = "";
        public string Pattern = "";
        /// <summary>パターンを当てている位置（P[0] が T の何文字目に来るか。当てていなければ −1）。</summary>
        public int Shift = -1;
        /// <summary>パターンの今の位置 j（当てているとき。−1 は無し）。</summary>
        public int J = -1;
        /// <summary>失敗関数（作っている途中なら作った所まで。素朴な方法では null）。</summary>
        public List<int> Fail;
        /// <summary>fail を作っている所（P[j] と P[k]。作っていなければ −1）。</summary>
        public int FailJ = -1, FailK = -1;
        public List<int> Found = new List<int>();
    }

    /// <summary>操作実験で作る文字列とパターン（操作の並びとの変換）。</summary>
    public sealed class StringSpec
    {
        public const int MaxText = 16;
        public const int MaxPattern = 6;
        public const string Alphabet = "abc";

        public string Text = "";
        public string Pattern = "";

        public StringSpec Copy() => new StringSpec { Text = Text, Pattern = Pattern };

        public int[] ToOps(IStringSearchAlgorithm g, string variantId)
        {
            var ops = Text.Select(c => StructureOps.Encode(1, c)).Concat(Pattern.Select(c => StructureOps.Encode(2, c))).ToList();
            ops.Add(StructureOps.Encode(g.RunCode(variantId)));
            return ops.ToArray();
        }

        /// <summary>操作の並びから（text・pattern の文字を順につなぐ。search より後の操作は使わない）。</summary>
        public static StringSpec FromOps(IStringSearchAlgorithm g, IReadOnlyList<int> ops)
        {
            var s = new StringSpec();
            foreach (var op in ops)
            {
                var (code, a, _) = StructureOps.Decode(op);
                if (code == 1) s.Text += (char)a;
                else if (code == 2) s.Pattern += (char)a;
                else break;
            }
            return s;
        }
    }
}

namespace ILW.Algo.Core
{
    /// <summary>
    /// 表で見せる応用の教材（第 6 段階②：貪欲法・動的計画法・バックトラッキング）。操作の並びの形で、最後の操作（pay・schedule・pack・queens）が答えを求めて返す。
    /// 書き方ごとに使う操作が違ってよい（硬貨と区間、硬貨とナップサック）。表示は、エンジンが状態と今の処理から作る表（<see cref="GridView"/>）。
    /// </summary>
    public interface IGridAlgorithm : IStructureAlgorithm
    {
        /// <summary>この書き方の、答えを求める操作の種類の番号。</summary>
        int RunCode(string variantId);

        /// <summary>この書き方で使う操作の種類の番号（ほかの書き方の操作は使えない）。</summary>
        IReadOnlyList<int> OpCodes(string variantId);

        /// <summary>装置に出す表（状態と、今の処理。処理の前なら null）。</summary>
        GridView View(ArrayState state, AlgoEvent current, string variantId);

        /// <summary>問題の文（例「硬貨 {1, 3, 4} で 6 を払う」）。</summary>
        string ProblemText(IReadOnlyList<int> ops, string variantId);

        /// <summary>具体例に添える文（硬貨の両替なら最少の枚数とくらべる。無ければ空）。</summary>
        string ExampleNote(IReadOnlyList<int> ops, string variantId);

        /// <summary>操作実験で変える値（数の欄 count より後ろの品物は出さない）。</summary>
        IReadOnlyList<GridParam> Params(string variantId);

        /// <summary>操作の並びから値へ（Params と同じ並び）。</summary>
        int[] ParamsOf(IReadOnlyList<int> ops, string variantId);

        /// <summary>値から操作の並びへ（最後が答えを求める操作）。</summary>
        int[] OpsOf(IReadOnlyList<int> values, string variantId);
    }

    /// <summary>
    /// 地図で見せる教材（第 6 段階③：A* 探索）。表の装置に地図を出し、操作実験ではマスを押して壁・スタート・ゴールを置く（値の欄は使わない）。
    /// </summary>
    public interface IMapAlgorithm : IGridAlgorithm
    {
        int MapWidth { get; }
        int MapHeight { get; }

        /// <summary>操作の並びから地図へ（最初はスタートが左上、ゴールが右下）。</summary>
        MapSpec MapOf(IReadOnlyList<int> ops);

        /// <summary>地図から操作の並びへ（start・goal・壁を上の行の左から・search）。</summary>
        int[] OpsOfMap(MapSpec map, string variantId);

        /// <summary>調べたマスの数（最後の search の後）。search が無ければ −1。</summary>
        int Examined(IReadOnlyList<int> ops, string variantId);
    }

    /// <summary>地図：壁（Walls[x, y]）とスタート・ゴール。</summary>
    public sealed class MapSpec
    {
        public int Width, Height;
        public bool[,] Walls;
        public int Sx, Sy, Gx, Gy;

        public static MapSpec Empty(int width, int height) => new MapSpec { Width = width, Height = height, Walls = new bool[width, height] };

        public int WallCount
        {
            get
            {
                var n = 0;
                foreach (var w in Walls) if (w) n++;
                return n;
            }
        }

        public MapSpec Clone() => new MapSpec { Width = Width, Height = Height, Walls = (bool[,])Walls.Clone(), Sx = Sx, Sy = Sy, Gx = Gx, Gy = Gy };
    }

    /// <summary>操作実験の値の欄。同じ Row の欄は 1 行に並べる。Item が数の欄（Name = "count"）の値以上なら出さない。</summary>
    public sealed class GridParam
    {
        public string Row;
        public string Name;
        public int Min, Max;
        public int Item = -1;

        public GridParam(string row, string name, int min, int max, int item = -1)
        {
            Row = row; Name = name; Min = min; Max = max; Item = item;
        }
    }

    /// <summary>表のマスの役割（色）。</summary>
    public enum GridRole
    {
        /// <summary>まだ使っていない（空の台）。</summary>
        Empty,
        Normal,
        /// <summary>今比べている・調べている（黄色）。</summary>
        Compared,
        /// <summary>今書いた（橙色）。</summary>
        Written,
        /// <summary>選んだ・置いた（緑）。</summary>
        Chosen,
        /// <summary>今の候補・今のマス（紫）。</summary>
        Pointed,
        /// <summary>もう使えない（暗い）。</summary>
        Dim,
    }

    /// <summary>表の装置に出すもの。</summary>
    public sealed class GridView
    {
        public int Rows, Cols;
        public string[,] Cells;
        public GridRole[,] Roles;
        public string[] RowLabels;
        public string[] ColLabels;
        /// <summary>マスの文字を大きく出すか（クイーンの Q など）。</summary>
        public bool BigText;
        /// <summary>表の下の行。</summary>
        public List<string> Lines = new List<string>();

        public static GridView Make(int rows, int cols)
        {
            var g = new GridView { Rows = rows, Cols = cols, Cells = new string[rows, cols], Roles = new GridRole[rows, cols], RowLabels = new string[rows], ColLabels = new string[cols] };
            for (var r = 0; r < rows; r++) { g.RowLabels[r] = ""; for (var c = 0; c < cols; c++) g.Cells[r, c] = ""; }
            for (var c = 0; c < cols; c++) g.ColLabels[c] = "";
            return g;
        }

        public void Put(int r, int c, string text, GridRole role)
        {
            if (r < 0 || r >= Rows || c < 0 || c >= Cols) return;
            Cells[r, c] = text;
            Roles[r, c] = role;
        }

        public void Mark(int r, int c, GridRole role)
        {
            if (r < 0 || r >= Rows || c < 0 || c >= Cols) return;
            Roles[r, c] = role;
        }
    }
}
