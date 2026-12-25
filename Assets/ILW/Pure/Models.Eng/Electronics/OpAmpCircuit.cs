using System;

namespace ILW.Models.Eng.Electronics
{
    public enum OpAmpKind { Inverting, NonInverting, Follower, Summing }

    /// <summary>
    /// 負帰還のオペアンプ回路。Vout = A (V+ − V−) と、抵抗の回路の式を連立して解く。入力の電流は 0、出力は ±limit までとする。
    /// </summary>
    public sealed class OpAmpCircuit
    {
        /// <param name="openLoop">開ループ利得。理想は double.PositiveInfinity。</param>
        public OpAmpCircuit(OpAmpKind kind, double v1, double v2, double r1, double r2, double rf, double limit, double openLoop)
        {
            Kind = kind; V1 = v1; V2 = v2; R1 = r1; R2 = r2; Rf = rf; Limit = limit; OpenLoop = openLoop;
            switch (kind)
            {
                case OpAmpKind.Inverting: NoiseGain = 1 + rf / r1; Ideal = -rf / r1 * v1; break;
                case OpAmpKind.NonInverting: NoiseGain = 1 + rf / r1; Ideal = NoiseGain * v1; break;
                case OpAmpKind.Follower: NoiseGain = 1; Ideal = v1; break;
                default: NoiseGain = 1 + rf / r1 + rf / r2; Ideal = -rf / r1 * v1 - rf / r2 * v2; break;
            }
            Linear = Ideal / (1 + (double.IsInfinity(openLoop) ? 0 : NoiseGain / openLoop));
            Output = System.Math.Max(-limit, System.Math.Min(limit, Linear));
        }

        public OpAmpKind Kind { get; }
        public double V1 { get; }
        public double V2 { get; }
        public double R1 { get; }
        public double R2 { get; }
        public double Rf { get; }
        public double Limit { get; }
        public double OpenLoop { get; }
        /// <summary>1 + Rf ÷（反転入力につながる入力抵抗の並列）。出力のうち V− に戻る割合の逆数。</summary>
        public double NoiseGain { get; }
        /// <summary>理想オペアンプの出力（電源の制限なし）。</summary>
        public double Ideal { get; }
        /// <summary>開ループ利得が有限のときの出力（電源の制限なし）。</summary>
        public double Linear { get; }
        public double Output { get; }
        public bool Saturated => System.Math.Abs(Linear) > Limit;
        public double Plus => Kind == OpAmpKind.NonInverting || Kind == OpAmpKind.Follower ? V1 : 0;

        /// <summary>反転入力の電圧（実際の出力から、抵抗の回路だけで決まる）。</summary>
        public double Minus
        {
            get
            {
                switch (Kind)
                {
                    case OpAmpKind.Inverting: return (V1 / R1 + Output / Rf) / (1 / R1 + 1 / Rf);
                    case OpAmpKind.NonInverting: return Output * R1 / (R1 + Rf);
                    case OpAmpKind.Follower: return Output;
                    default: return (V1 / R1 + V2 / R2 + Output / Rf) / (1 / R1 + 1 / R2 + 1 / Rf);
                }
            }
        }

        public double Difference => Plus - Minus;
        /// <summary>帰還抵抗を、反転入力から出力へ流れる電流。</summary>
        public double FeedbackCurrent => Kind == OpAmpKind.Follower ? 0 : (Minus - Output) / Rf;
        public OpAmpCircuit WithInput(double v1) => new OpAmpCircuit(Kind, v1, V2, R1, R2, Rf, Limit, OpenLoop);
    }
}
