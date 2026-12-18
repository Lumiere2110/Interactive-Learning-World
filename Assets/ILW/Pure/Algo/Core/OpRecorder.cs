using System.Collections.Generic;
using System.Globalization;
using static ILW.Algo.Core.AlgoArgs;

namespace ILW.Algo.Core
{
    /// <summary>
    /// 操作の並びの形（グラフ・再帰・文字列の探索）の記録を作る手伝い：操作ごとに Pass（始まり）と Return（返す値）を付け、名前の付いた配列（adj・d・fail など）と
    /// 名前の付いた位置（n・u など）・呼び出しの積み重ねを追う。配列の中身はここが持つものだけ（エンジンが別に持たない）なので、記録と食い違わない。
    /// 処理の順番と行の印は、表示する C のコードと一対一（gcc で実行して一致をテストしている）。第 5 段階のグラフの記録から共通部品にした。
    /// </summary>
    public class OpRecorder
    {
        public readonly List<AlgoEvent> Events = new List<AlgoEvent>();
        public readonly Dictionary<string, int> Ptr = new Dictionary<string, int>();
        private readonly Dictionary<string, List<int>> lists = new Dictionary<string, List<int>>();
        public int Depth;

        public static string S(int v) => v.ToString(CultureInfo.InvariantCulture);

        /// <summary>配列 name の位置 i（まだ書いていなければ 0。C の大域変数の最初の値と同じ）。</summary>
        public int Get(string name, int i) => lists.TryGetValue(name, out var l) && i < l.Count ? l[i] : 0;

        public List<int> ListOf(string name)
        {
            if (!lists.TryGetValue(name, out var l)) lists[name] = l = new List<int>();
            return l;
        }

        private void Put(string name, int i, int value)
        {
            var l = ListOf(name);
            while (l.Count <= i) l.Add(0);
            l[i] = value;
        }

        public void Op(int k, string opText) =>
            Events.Add(new AlgoEvent(EventKind.Pass, k, textKey: "op", textArgs: T("k", S(k + 1), "op", opText)));

        public void Return(int value, string opText) =>
            Events.Add(new AlgoEvent(EventKind.Return, result: value, textKey: "ret", textArgs: T("op", opText, "r", S(value))));

        public void Set(string name, int i, int value, string line, IReadOnlyDictionary<string, int> vars, string key, IReadOnlyDictionary<string, string> args)
        {
            Events.Add(new AlgoEvent(EventKind.Assign, i, -1, value, line, vars, key, args, name));
            Put(name, i, value);
        }

        /// <summary>位置 0〜count−1 を start ＋ step × 位置 にする。</summary>
        public void Fill(string name, int count, int start, int step, string line, IReadOnlyDictionary<string, int> vars, string key, IReadOnlyDictionary<string, string> args)
        {
            Events.Add(new AlgoEvent(EventKind.Fill, count, step, start, line, vars, key, args, name));
            for (var i = 0; i < count; i++) Put(name, i, start + step * i);
        }

        /// <summary>size 個ずつの組 a と b を入れ替える。</summary>
        public void SwapItems(string name, int a, int b, int size, string line, IReadOnlyDictionary<string, int> vars, string key, IReadOnlyDictionary<string, string> args)
        {
            Events.Add(new AlgoEvent(EventKind.SwapItems, a, b, size, line, vars, key, args, name));
            for (var k = 0; k < size; k++)
            {
                int x = Get(name, a * size + k), y = Get(name, b * size + k);
                Put(name, a * size + k, y);
                Put(name, b * size + k, x);
            }
        }

        public void Point(string name, int at, string line, IReadOnlyDictionary<string, int> vars, string key, IReadOnlyDictionary<string, string> args)
        {
            Events.Add(new AlgoEvent(EventKind.Point, at, lineId: line, vars: vars, textKey: key, textArgs: args, name: name));
            Ptr[name] = at;
        }

        public void Step(string line, IReadOnlyDictionary<string, int> vars, string key, IReadOnlyDictionary<string, string> args) =>
            Events.Add(new AlgoEvent(EventKind.Step, lineId: line, vars: vars, textKey: key, textArgs: args));

        /// <summary>頂点 a と b について条件を調べた（Result：成り立てば 1、成り立たなければ 0。比較の回数に数える）。</summary>
        public void Compare(int a, int b, bool yes, string line, IReadOnlyDictionary<string, int> vars, string key, IReadOnlyDictionary<string, string> args) =>
            Events.Add(new AlgoEvent(EventKind.Compare, a, b, yes ? 1 : 0, line, vars, key, args));

        public void Call(string function, int vertex, string line, IReadOnlyDictionary<string, int> vars, string key, IReadOnlyDictionary<string, string> args)
        {
            Events.Add(new AlgoEvent(EventKind.Call, vertex, lineId: line, vars: vars, textKey: key, textArgs: args, name: function));
            Depth++;
        }

        public void Leave(int value, string line, IReadOnlyDictionary<string, int> vars, string key, IReadOnlyDictionary<string, string> args)
        {
            Events.Add(new AlgoEvent(EventKind.Leave, result: value, lineId: line, vars: vars, textKey: key, textArgs: args));
            Depth--;
        }

        public void Push(string list, int item, string line, IReadOnlyDictionary<string, int> vars, string key, IReadOnlyDictionary<string, string> args)
        {
            Events.Add(new AlgoEvent(EventKind.Push, item, lineId: line, vars: vars, textKey: key, textArgs: args, name: list));
            ListOf(list).Add(item);
        }

        public void Pop(string list, string line, IReadOnlyDictionary<string, int> vars, string key, IReadOnlyDictionary<string, string> args)
        {
            Events.Add(new AlgoEvent(EventKind.Pop, lineId: line, vars: vars, textKey: key, textArgs: args, name: list));
            var l = ListOf(list);
            l.RemoveAt(l.Count - 1);
        }

        public void Shift(string list, string line, IReadOnlyDictionary<string, int> vars, string key, IReadOnlyDictionary<string, string> args)
        {
            Events.Add(new AlgoEvent(EventKind.Shift, lineId: line, vars: vars, textKey: key, textArgs: args, name: list));
            ListOf(list).RemoveAt(0);
        }

        public void Clear(string list, string line, IReadOnlyDictionary<string, int> vars, string key, IReadOnlyDictionary<string, string> args)
        {
            Events.Add(new AlgoEvent(EventKind.Clear, lineId: line, vars: vars, textKey: key, textArgs: args, name: list));
            ListOf(list).Clear();
        }

        public Trace Build(ArrayState initial)
        {
            if (Depth != 0) throw new System.InvalidOperationException("呼び出しと戻りの数が合わない（エンジンの誤り）。");
            return new Trace(initial, Events);
        }
    }
}
