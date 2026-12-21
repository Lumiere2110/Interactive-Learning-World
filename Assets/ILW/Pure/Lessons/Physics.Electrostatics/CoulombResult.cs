using System;
using ILW.Models.Physics;
using ILW.Models.Physics.Electrostatics;
using ES = ILW.Models.Physics.Electrostatics.Electrostatics;

namespace ILW.Lessons.Physics.Electrostatics
{
    /// <summary>2 つの電荷の間にはたらく力の種類。</summary>
    public enum Interaction
    {
        /// <summary>同じ符号：しりぞけ合う。</summary>
        Repel,
        /// <summary>違う符号：引き合う。</summary>
        Attract,
        /// <summary>どちらかが 0：力ははたらかない。</summary>
        None,
    }

    /// <summary>
    /// 実験 1 の設定（盤の上の 2 つの電荷）。電荷は nC、距離は cm の整数で持ち（操作のきざみ）、計算は SI 単位で行う。
    /// q1 は盤の中央から左（−x）へ r/2、q2 は右（+x）へ r/2 に置く。
    /// </summary>
    public readonly struct CoulombSetting : IEquatable<CoulombSetting>
    {
        public const int MinCharge = -10, MaxCharge = 10, MinDistance = 1, MaxDistance = 50;

        public CoulombSetting(int q1NanoCoulomb, int q2NanoCoulomb, int distanceCm)
        {
            Q1 = q1NanoCoulomb; Q2 = q2NanoCoulomb; R = distanceCm;
        }

        /// <summary>q1（nC）。</summary>
        public int Q1 { get; }
        /// <summary>q2（nC）。</summary>
        public int Q2 { get; }
        /// <summary>距離 r（cm）。</summary>
        public int R { get; }

        public bool IsValid => Q1 >= MinCharge && Q1 <= MaxCharge && Q2 >= MinCharge && Q2 <= MaxCharge && R >= MinDistance && R <= MaxDistance;

        public CoulombResult Compute() => new CoulombResult(this);

        public bool Equals(CoulombSetting o) => Q1 == o.Q1 && Q2 == o.Q2 && R == o.R;
        public override bool Equals(object obj) => obj is CoulombSetting o && Equals(o);
        public override int GetHashCode() => (Q1 * 31 + Q2) * 101 + R;
        public override string ToString() => "q1=" + Q1 + "nC q2=" + Q2 + "nC r=" + R + "cm";
    }

    /// <summary>実験 1 の計算結果（すべて Model Engine の値。表示はこれを写すだけ）。</summary>
    public sealed class CoulombResult
    {
        public CoulombResult(CoulombSetting setting)
        {
            if (!setting.IsValid) throw new ArgumentOutOfRangeException(nameof(setting), setting, "範囲外の設定。");
            Setting = setting;
            Q1 = setting.Q1 * PhysicalConstants.NanoCoulomb;
            Q2 = setting.Q2 * PhysicalConstants.NanoCoulomb;
            Distance = setting.R * PhysicalConstants.Centimeter;
            Charge1 = new PointCharge(new Vec3(-Distance / 2, 0, 0), Q1);
            Charge2 = new PointCharge(new Vec3(Distance / 2, 0, 0), Q2);
            Magnitude = ES.ForceMagnitude(Q1, Q2, Distance);
            ForceOn1 = ES.Force(Charge1, Charge2);
            ForceOn2 = ES.Force(Charge2, Charge1);
            Kind = setting.Q1 == 0 || setting.Q2 == 0 ? Interaction.None : (setting.Q1 > 0) == (setting.Q2 > 0) ? Interaction.Repel : Interaction.Attract;
        }

        public CoulombSetting Setting { get; }
        /// <summary>q1（C）。</summary>
        public double Q1 { get; }
        /// <summary>q2（C）。</summary>
        public double Q2 { get; }
        /// <summary>距離（m）。</summary>
        public double Distance { get; }
        public PointCharge Charge1 { get; }
        public PointCharge Charge2 { get; }
        /// <summary>力の大きさ F = k|q1 q2|/r²（N）。</summary>
        public double Magnitude { get; }
        /// <summary>q1 が q2 から受ける力（N）。</summary>
        public Vec3 ForceOn1 { get; }
        /// <summary>q2 が q1 から受ける力（N）。</summary>
        public Vec3 ForceOn2 { get; }
        public Interaction Kind { get; }

        /// <summary>q2 が受ける力が q1 の方を向いているか（引き合う）。力が 0 なら false。</summary>
        public bool ForceOn2TowardQ1 => Vec3.Dot(ForceOn2, Charge1.Position - Charge2.Position) > 0;
    }
}
