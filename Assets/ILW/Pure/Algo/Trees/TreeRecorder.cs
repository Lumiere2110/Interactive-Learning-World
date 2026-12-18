using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ILW.Algo.Core;
using static ILW.Algo.Core.AlgoArgs;

namespace ILW.Algo.Trees
{
    /// <summary>
    /// 木の教材の記録を作る手伝い：操作ごとに Pass（始まり）と Return（返す値）を付け、
    /// 状態（値・空のノード・left・right・名前の付いた位置・呼び出しの積み重ね・並び）を追う。
    /// 処理の順番と行の印は、表示する C のコードと一対一（gcc で実行して一致をテストしている）。
    /// </summary>
    internal sealed class TreeRecorder
    {
        public readonly List<AlgoEvent> Events = new List<AlgoEvent>();
        public readonly int[] Values;
        public readonly bool[] Used;
        public readonly int[] Left;
        public readonly int[] Right;
        public readonly Dictionary<string, int> Ptr = new Dictionary<string, int>();
        public readonly Dictionary<string, List<int>> Lists = new Dictionary<string, List<int>>();
        public int Depth;

        public TreeRecorder(int capacity, bool linked)
        {
            Values = new int[capacity];
            Used = new bool[capacity];
            Left = linked ? Enumerable.Repeat(-1, capacity).ToArray() : null;
            Right = linked ? Enumerable.Repeat(-1, capacity).ToArray() : null;
        }

        public static string S(int v) => v.ToString(CultureInfo.InvariantCulture);

        /// <summary>ノード n を文字で（NULL は「NULL」）。</summary>
        public string NodeText(int n) => n < 0 ? "NULL" : S(Values[n]) + " のノード";

        public void Add(AlgoEvent e) => Events.Add(e);

        public void Op(int k, string opText) =>
            Events.Add(new AlgoEvent(EventKind.Pass, k, textKey: "op", textArgs: T("k", S(k + 1), "op", opText)));

        public void Write(int cell, int value, string line, IReadOnlyDictionary<string, int> vars, string key, IReadOnlyDictionary<string, string> args, int from = -1)
        {
            Events.Add(new AlgoEvent(EventKind.Write, cell, from, value, line, vars, key, args));
            Values[cell] = value;
            Used[cell] = true;
        }

        public void Erase(int cell, string line, IReadOnlyDictionary<string, int> vars, string key, IReadOnlyDictionary<string, string> args)
        {
            Events.Add(new AlgoEvent(EventKind.Erase, cell, lineId: line, vars: vars, textKey: key, textArgs: args));
            Used[cell] = false;
            if (Left != null) { Left[cell] = -1; Right[cell] = -1; }
        }

        public void Swap(int a, int b, string line, IReadOnlyDictionary<string, int> vars, string key, IReadOnlyDictionary<string, string> args)
        {
            Events.Add(new AlgoEvent(EventKind.Swap, a, b, 0, line, vars, key, args));
            (Values[a], Values[b]) = (Values[b], Values[a]);
        }

        /// <summary>ノード node の left か right を to にする。</summary>
        public void Link(int node, bool left, int to, string line, IReadOnlyDictionary<string, int> vars, string key, IReadOnlyDictionary<string, string> args)
        {
            Events.Add(new AlgoEvent(EventKind.Link, node, to, lineId: line, vars: vars, textKey: key, textArgs: args, name: left ? "left" : "right"));
            (left ? Left : Right)[node] = to;
        }

        public void Point(string name, int at, string line, IReadOnlyDictionary<string, int> vars, string key, IReadOnlyDictionary<string, string> args)
        {
            Events.Add(new AlgoEvent(EventKind.Point, at, lineId: line, vars: vars, textKey: key, textArgs: args, name: name));
            Ptr[name] = at;
        }

        public void Step(string line, IReadOnlyDictionary<string, int> vars, string key, IReadOnlyDictionary<string, string> args) =>
            Events.Add(new AlgoEvent(EventKind.Step, lineId: line, vars: vars, textKey: key, textArgs: args));

        public void Compare(int node, int x, string line, IReadOnlyDictionary<string, int> vars, string key, IReadOnlyDictionary<string, string> args) =>
            Events.Add(new AlgoEvent(EventKind.Compare, node, -1, System.Math.Sign(Values[node].CompareTo(x)), line, vars, key, args));

        public void Call(string function, int node, string line, IReadOnlyDictionary<string, int> vars, string key, IReadOnlyDictionary<string, string> args)
        {
            Events.Add(new AlgoEvent(EventKind.Call, node, lineId: line, vars: vars, textKey: key, textArgs: args, name: function));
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

        public List<int> ListOf(string name)
        {
            if (!Lists.TryGetValue(name, out var l)) Lists[name] = l = new List<int>();
            return l;
        }

        public void Return(int value, string opText) =>
            Events.Add(new AlgoEvent(EventKind.Return, result: value, textKey: "ret", textArgs: T("op", opText, "r", S(value))));

        public Trace Build(ArrayState initial)
        {
            if (Depth != 0) throw new System.InvalidOperationException("呼び出しと戻りの数が合わない（エンジンの誤り）。");
            return new Trace(initial, Events);
        }

        /// <summary>空いているノードのうち、いちばん小さい番号（malloc の代わり：どこに作られるかは決まっていない）。</summary>
        public int FreeSlot()
        {
            for (var k = 0; k < Used.Length; k++) if (!Used[k]) return k;
            throw new System.InvalidOperationException("ノードを置ける数（" + Used.Length + " 個）を超えた。");
        }
    }
}
