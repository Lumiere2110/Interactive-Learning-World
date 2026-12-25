using System;
using ILW.Models.Eng.Circuits;

namespace ILW.Models.Eng.Networks
{
    /// <summary>
    /// 2 つの電源（V1 と R1 の直列、V2 と R2 の直列）と負荷 RL が、同じ 2 点 A–B の間に並ぶ回路（不変）。
    /// 重ね合わせ・テブナン・ノートン・最大電力供給を、分数のまま求める。電位の基準は B、電流は A に入る向き（負荷は A から B）を正とする。
    /// </summary>
    public sealed class TwoSourceNetwork
    {
        private static readonly string[] Nodes = { "B", "A", "P1", "P2" };

        public TwoSourceNetwork(Rational v1, Rational r1, Rational v2, Rational r2, Rational load)
        {
            if (r1 <= Rational.Zero || r2 <= Rational.Zero || load <= Rational.Zero) throw new ArgumentOutOfRangeException(nameof(load), "抵抗は正であること。");
            V1 = v1; R1 = r1; V2 = v2; R2 = r2; Load = load;
            Voltage = Solve(v1, v2);
            OnlyFirst = Solve(v1, 0);
            OnlySecond = Solve(0, v2);
            Norton = v1 / r1 + v2 / r2;
            Resistance = (r1.Inverse() + r2.Inverse()).Inverse();
            Thevenin = Norton * Resistance;
        }

        public Rational V1 { get; }
        public Rational R1 { get; }
        public Rational V2 { get; }
        public Rational R2 { get; }
        public Rational Load { get; }

        /// <summary>負荷の電圧（A の電位）。キルヒホッフの法則の連立方程式から求める。</summary>
        public Rational Voltage { get; }
        /// <summary>電源 1 だけを働かせた（V2 を短絡した）ときの負荷の電圧。</summary>
        public Rational OnlyFirst { get; }
        /// <summary>電源 2 だけを働かせた（V1 を短絡した）ときの負荷の電圧。</summary>
        public Rational OnlySecond { get; }
        /// <summary>テブナンの等価電圧（負荷を外したときの A–B の電圧）。</summary>
        public Rational Thevenin { get; }
        /// <summary>等価抵抗（電源を短絡して A–B から見た抵抗。R1 と R2 の並列）。</summary>
        public Rational Resistance { get; }
        /// <summary>ノートンの等価電流（A–B を短絡したときの電流）。</summary>
        public Rational Norton { get; }

        public Rational Current => Voltage / Load;
        public Rational CurrentFirst => (V1 - Voltage) / R1;
        public Rational CurrentSecond => (V2 - Voltage) / R2;
        public Rational Power => Voltage * Current;
        /// <summary>片方ずつのときの電力を足したもの（本当の電力とは一般に違う）。</summary>
        public Rational PowerSum => (OnlyFirst * OnlyFirst + OnlySecond * OnlySecond) / Load;
        /// <summary>負荷を変えたときに得られる最大の電力（RL = 等価抵抗のとき）。</summary>
        public Rational MaxPower => Thevenin * Thevenin / (4 * Resistance);
        public bool Matched => Load == Resistance;
        /// <summary>等価回路の中での効率（負荷の電力 ÷ 等価電源が出す電力）。元の回路の効率とは一般に違う。</summary>
        public Rational Efficiency => Load / (Load + Resistance);

        /// <summary>負荷の大きさ x のときの負荷の電力（グラフ用）。</summary>
        public double PowerAt(double x)
        {
            double v = Thevenin.ToDouble(), r = Resistance.ToDouble();
            return v * v * x / ((x + r) * (x + r));
        }

        private Rational Solve(Rational v1, Rational v2)
        {
            var s = CircuitSolver.Solve(new Circuit(Nodes, new[]
            {
                Element.Source("V1", 0, 2, v1), Element.Resistor("R1", 2, 1, R1), Element.Source("V2", 0, 3, v2), Element.Resistor("R2", 3, 1, R2), Element.Resistor("RL", 1, 0, Load),
            }));
            if (!s.Solved) throw new InvalidOperationException(s.Problem);
            return s.Potentials[1];
        }
    }
}
