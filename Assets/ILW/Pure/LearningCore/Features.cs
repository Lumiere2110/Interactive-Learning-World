using System;
using System.Collections.Generic;

namespace ILW.Learning.Core
{
    /// <summary>
    /// 現在の状態に応じた解説を返す教材（設計書 §2.2 IExplainable）。
    /// 解説は「いまの関係でなぜそうなるか」の文。定義・数式は教材データの用語・数式を表示側が添える。
    /// </summary>
    public interface IExplainable
    {
        /// <summary>現在の状態の解説（キーで引ける）。</summary>
        IReadOnlyList<Explanation> Explain();
    }

    /// <summary>解説1つ。Key は表示側が「どの解説を出すか」を選ぶための名前（例：property.Symmetric）。</summary>
    public sealed class Explanation
    {
        public Explanation(string key, string title, string body)
        {
            Key = key ?? throw new ArgumentNullException(nameof(key));
            Title = title ?? throw new ArgumentNullException(nameof(title));
            Body = body ?? throw new ArgumentNullException(nameof(body));
        }

        public string Key { get; }
        public string Title { get; }
        public string Body { get; }
        public override string ToString() => Title + "：" + Body;
    }

    /// <summary>
    /// 保存しておいた状態（スナップショットのパラメータ）から元に戻せる教材。
    /// 全部戻せるときだけ戻し、1つでもおかしければ何も変えずに理由付きで拒否する（中途半端に戻さない）。
    /// </summary>
    public interface IRestorable
    {
        ParameterChangeResult Restore(IReadOnlyDictionary<string, ParameterValue> saved);
    }
}
