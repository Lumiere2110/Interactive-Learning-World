using System.Collections.Generic;

namespace ILW.Algo.Core
{
    /// <summary>
    /// 配列を扱うアルゴリズムの共通の形（Phase 4 共通化）。教材画面・3D 装置・説明の文・問題・C の検証は、
    /// この形だけを使うので、アルゴリズムを足しても共通部分を書き換えなくてよい。
    /// </summary>
    public interface IArrayAlgorithm
    {
        /// <summary>教材の ID（例 info.sort.bubble）。教材データの id と同じ。</summary>
        string Id { get; }

        /// <summary>書き方（変種）の ID。教材データの variants の id と同じで、一対一。</summary>
        IReadOnlyList<string> VariantIds { get; }

        /// <summary>
        /// 説明の文の鍵と、それに差し込む値の名前（エンジンの出す処理の TextKey・TextArgs と同じ）。
        /// 教材データの texts にすべてあることを読み込みで調べる。「start」（始める前）は共通で、ここに含める。
        /// </summary>
        IReadOnlyDictionary<string, IReadOnlyCollection<string>> TextKeys { get; }

        /// <summary>名前の付いた位置（例 min）。教材データの texts に「pointer_名前」（画面に出す名前）が要る。</summary>
        IReadOnlyList<string> PointerNames { get; }

        /// <summary>
        /// 比較の結果として起きる処理の種類（バブルソートなら入れ替え、選択ソートなら最小の候補の更新）。
        /// 「次の処理の予測」の問題で、比較の直後にこの処理が来るかを問う。
        /// </summary>
        EventKind CompareConsequence { get; }

        /// <summary>記録を作る。入力は変えない。</summary>
        Trace Run(IReadOnlyList<int> input, string variantId);

        /// <summary>記録せずに回数だけ数える（大きな入力用。Run と同じ回数・結果になることをテストで確かめる）。</summary>
        (int comparisons, int swaps, int[] sorted) Count(IReadOnlyList<int> input, string variantId);
    }
}
