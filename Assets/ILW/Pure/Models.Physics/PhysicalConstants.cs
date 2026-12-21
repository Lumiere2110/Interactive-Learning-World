using System;

namespace ILW.Models.Physics
{
    /// <summary>
    /// 物理定数（SI 単位）。値は CODATA 2022 の推奨値（docs/EM_BUILDING_DESIGN.md Q8）。
    /// クーロン定数 k は ε₀ から計算する（教科書では 9.0×10^9 N·m²/C² と丸めることが多い）。
    /// </summary>
    public static class PhysicalConstants
    {
        /// <summary>真空の誘電率 ε₀ [F/m]（CODATA 2022：8.8541878188(14)×10^-12）。</summary>
        public const double VacuumPermittivity = 8.8541878188e-12;

        /// <summary>電気素量 e [C]（2019 年の SI で定義された正確な値）。</summary>
        public const double ElementaryCharge = 1.602176634e-19;

        /// <summary>クーロン定数 k = 1 / (4π ε₀) [N·m²/C²]（≈ 8.9875517862×10^9）。</summary>
        public static readonly double Coulomb = 1.0 / (4.0 * System.Math.PI * VacuumPermittivity);

        /// <summary>空気の比誘電率（0 ℃・1 気圧の乾いた空気でおよそ 1.0006）。この研究棟の計算は真空として扱い、理想化との違いの説明にだけ使う。</summary>
        public const double AirRelativePermittivity = 1.0006;

        /// <summary>単位の換算。</summary>
        public const double NanoCoulomb = 1e-9;
        public const double Centimeter = 1e-2;
    }
}
