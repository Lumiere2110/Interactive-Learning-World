using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Algo.Core;

namespace ILW.Algo.Sorting
{
    /// <summary>
    /// バブルソートの既存記録に、初期配列の位置IDを対応付ける。
    /// 交換されたIDのみを移動させ、比較・交換の判断や値の並べ替えを再実装しない。
    /// 位置0は初期、位置kはkイベント適用後（TracePlayerと同じ）。
    /// </summary>
    public sealed class BubbleOriginTrace
    {
        private readonly IReadOnlyList<int>[] origins;
        public BubbleOriginTrace(Trace trace)
        {
            Trace = trace ?? throw new ArgumentNullException(nameof(trace));
            var current = Enumerable.Range(0, trace.Initial.Count).ToArray();
            origins = new IReadOnlyList<int>[trace.Length + 1];
            origins[0] = Array.AsReadOnly(current);
            for (int position = 1; position <= trace.Length; position++)
            {
                var e = trace.EventAt(position);
                switch (e.Kind)
                {
                    case EventKind.Swap:
                        current = (int[])current.Clone();
                        (current[e.A], current[e.B]) = (current[e.B], current[e.A]);
                        origins[position] = Array.AsReadOnly(current);
                        break;
                    case EventKind.Pass: case EventKind.Compare: case EventKind.Fix: case EventKind.CheckSwapped: case EventKind.Done:
                        origins[position] = origins[position - 1];
                        break;
                    default:
                        throw new ArgumentException("バブルソート以外の処理を含む記録は扱わない。", nameof(trace));
                }
            }
        }

        public Trace Trace { get; }
        public IReadOnlyList<int> OriginsAt(int position)
        {
            if (position < 0 || position > Trace.Length) throw new ArgumentOutOfRangeException(nameof(position));
            return origins[position];
        }

        /// <summary>値と元の要素IDを位置単位で読み出す（例：同値2の元位置0と2）。</summary>
        public IReadOnlyList<(int value, int origin)> ElementsAt(int position)
        {
            var ids = OriginsAt(position);
            var state = Trace.StateAt(position);
            return ids.Select((id, index) => (value: state[index], origin: id)).ToList().AsReadOnly();
        }

        /// <summary>現在位置の同値要素が初期順序を保っていることを記録から確認する。</summary>
        public bool PreservesEqualOrderAt(int position)
        {
            var last = new Dictionary<int, int>();
            foreach (var e in ElementsAt(position))
            {
                if (last.TryGetValue(e.value, out var prior) && prior > e.origin) return false;
                last[e.value] = e.origin;
            }
            return true;
        }
    }
}
