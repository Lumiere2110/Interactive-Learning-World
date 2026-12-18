using System.Collections.Generic;
using System.Linq;

namespace ILW.Algo.Core
{
    /// <summary>
    /// 配列を扱うアルゴリズム（並べ替え・探索・配列を使う小さなプログラム）の共通の形（Phase 4 共通化、Phase 5 で拡張）。
    /// 教材画面・3D 装置・説明の文・問題・C の検証は、この形だけを使うので、アルゴリズムを足しても共通部分を書き換えなくてよい。
    /// </summary>
    public interface IArrayAlgorithm
    {
        /// <summary>教材の ID（例 info.sort.bubble）。教材データの id と同じ。</summary>
        string Id { get; }

        /// <summary>書き方（変種）の ID。教材データの variants の id と同じで、一対一。</summary>
        IReadOnlyList<string> VariantIds { get; }

        /// <summary>
        /// 説明の文の鍵と、それに差し込む値の名前（エンジンの出す処理の TextKey・TextArgs と同じ）。
        /// 教材データの texts にすべてあることを読み込みで調べる。「start」（始める前）もここに含める。
        /// </summary>
        IReadOnlyDictionary<string, IReadOnlyCollection<string>> TextKeys { get; }

        /// <summary>名前の付いた位置（例 min）。教材データの texts に「pointer_名前」が要る。</summary>
        IReadOnlyList<string> PointerNames { get; }

        /// <summary>
        /// 条件を調べる処理の結果の、説明の文の鍵の組（「成り立つ」「成り立たない」）。例：バブルソートの比較は入れ替える／入れ替えない。
        /// 「次の処理の予測」の問題は、これらの鍵の処理を選んで、結果がどちらになるかを問う。すべての文が同じ値の名前を持つこと。
        /// </summary>
        IReadOnlyList<(string yes, string no)> Outcomes { get; }

        /// <summary>探す値（x）を使うか（探索）。</summary>
        bool UsesTarget { get; }

        /// <summary>入力が小さい順に並んでいることが前提か（二分探索）。前提を満たさない入力は受け付けない。</summary>
        bool NeedsSortedInput { get; }

        /// <summary>値を返すか（返す値は記録の最後の End の処理の Result）。</summary>
        bool ReturnsValue { get; }

        /// <summary>処理が「範囲」（探す範囲など）を持つか。持つなら教材データの texts に range_label（値 lo・hi）が要る。</summary>
        bool UsesRange { get; }

        /// <summary>記録を作る。入力は変えない。target は探す値（使わないアルゴリズムでは無視）。</summary>
        Trace Run(IReadOnlyList<int> input, string variantId, int target = 0);

        /// <summary>記録せずに回数だけ数える（大きな入力用。Run と同じ回数・結果になることをテストで確かめる）。</summary>
        (int comparisons, int swaps, int[] sorted) Count(IReadOnlyList<int> input, string variantId, int target = 0);

        /// <summary>
        /// 「返す値の予測」の問題の、よくある間違いの答え（値・理由の文の鍵・文に差し込む値）。値を返さないアルゴリズムでは空。
        /// 理由の文は教材データ、値はエンジンが記録から計算する。
        /// </summary>
        IReadOnlyList<(int value, string textKey, IReadOnlyDictionary<string, string> args)> WrongReturns(Trace trace, int target);
    }

    public static class TraceExtensions
    {
        /// <summary>
        /// 各パス（Pass の処理から次の Pass の直前まで）が終わった時点の状態の位置（再生の位置 k）。最後のパスの終わりは記録の終わり。
        /// 「パス」はアルゴリズムごとの区切り（バブルソートのパス、クイックソートの分割など）。
        /// </summary>
        public static IReadOnlyList<int> PassEnds(this Trace t)
        {
            var starts = new List<int>();
            for (var k = 0; k < t.Length; k++) if (t.Events[k].Kind == EventKind.Pass) starts.Add(k);
            var ends = new List<int>();
            for (var m = 0; m < starts.Count; m++) ends.Add(m + 1 < starts.Count ? starts[m + 1] : t.Length);
            return ends;
        }

        /// <summary>返す値（記録の最後の End の処理の Result。無ければ null）。</summary>
        public static int? ReturnValue(this Trace t)
        {
            var end = t.Events.LastOrDefault(e => e.Kind == EventKind.End);
            return end?.Result;
        }
    }

    /// <summary>並べ替えのアルゴリズムの、探索・戻り値に関する決まった答え（何も使わない）。</summary>
    public abstract class SortAlgorithmBase
    {
        public bool UsesTarget => false;
        public bool NeedsSortedInput => false;
        public bool ReturnsValue => false;
        public bool UsesRange => false;

        public IReadOnlyList<(int value, string textKey, IReadOnlyDictionary<string, string> args)> WrongReturns(Trace trace, int target) =>
            new (int, string, IReadOnlyDictionary<string, string>)[0];
    }
}
