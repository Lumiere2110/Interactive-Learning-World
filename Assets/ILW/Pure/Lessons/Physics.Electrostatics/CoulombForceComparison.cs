using System;
using System.Globalization;

namespace ILW.Lessons.Physics.Electrostatics
{
    /// <summary>
    /// 授業用の基準と現在の力の倍率。対数矢印の長さを倍率と誤解させないため、
    /// 既存の計算結果の大きさを直接比較する。クーロンの法則の再実装はしない。
    /// </summary>
    public sealed class CoulombForceComparison
    {
        public CoulombForceComparison(CoulombResult reference, CoulombResult current)
        {
            Reference = reference ?? throw new ArgumentNullException(nameof(reference));
            Current = current ?? throw new ArgumentNullException(nameof(current));
            Ratio = reference.Magnitude == 0 ? (double?)null : current.Magnitude / reference.Magnitude;
        }

        public CoulombResult Reference { get; }
        public CoulombResult Current { get; }
        /// <summary>現在の力の大きさ ÷ 基準の力の大きさ。基準が0なら定義しない。</summary>
        public double? Ratio { get; }

        public string RatioText
        {
            get
            {
                if (!Ratio.HasValue) return "基準の力が0 Nのため倍率は定義できません";
                if (Ratio.Value == 0) return "0倍";
                // 既存予測教材の分数選択肢に一致するなら同じ表記を用いる。
                var matched = CoulombPrediction.MatchRatio(Ratio.Value);
                if (matched != null) return matched + "倍";
                // 未知の分数を近似値から推測しない。計算値の丸めは明示する。
                return "約" + Ratio.Value.ToString("G8", CultureInfo.InvariantCulture) + "倍";
            }
        }
    }
}
