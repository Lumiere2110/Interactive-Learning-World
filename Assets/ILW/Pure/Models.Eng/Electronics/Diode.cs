using System;

namespace ILW.Models.Eng.Electronics
{
    /// <summary>接合ダイオード（ショックレーの式、300 K、n = 1、逆方向の降伏は扱わない）。</summary>
    public static class Diode
    {
        /// <summary>逆方向飽和電流（A）。</summary>
        public const double Is = 1e-14;
        /// <summary>熱電圧 kT/q（300 K、V）。CODATA 2022 の k と q から。</summary>
        public const double Vt = 1.380649e-23 * 300 / 1.602176634e-19;
        /// <summary>導通中の電圧降下の近似（V）。</summary>
        public const double Drop = 0.7;

        public static double Current(double v) => Is * (System.Math.Exp(v / Vt) - 1);

        /// <summary>電源 source と抵抗 r を直列につないだときの、ダイオードの電圧（二分法。左辺は電圧について単調）。</summary>
        public static double Operating(double source, double r)
        {
            double lo = System.Math.Min(source, 0) - 1e-9, hi = System.Math.Max(System.Math.Min(source, 1.5), 0) + 1e-9;
            for (var i = 0; i < 200; i++)
            {
                var mid = (lo + hi) / 2;
                if (mid + r * Current(mid) > source) hi = mid; else lo = mid;
            }
            return (lo + hi) / 2;
        }
    }

    /// <summary>
    /// ダイオード整流と平滑コンデンサ（定常状態）。電源の抵抗は 0、導通中のダイオードの電圧降下は 1 個 0.7 V とする。
    /// 出力は、電源の山に沿って上がり、その後は R C で下がり、次の山に出会うと再び沿う。
    /// </summary>
    public sealed class Rectifier
    {
        public Rectifier(bool full, double peak, double hertz, double load, double farad)
        {
            Full = full; Peak = peak; Hertz = hertz; Load = load; Farad = farad;
            Drop = Diode.Drop * (full ? 2 : 1);
            Top = System.Math.Max(0, peak - Drop);
            if (farad <= 0 || Top <= 0) { Leave = System.Math.PI / 2; Meet = 0; Bottom = 0; return; }
            double w = 2 * System.Math.PI * hertz, tau = load * farad;
            // 山を過ぎて、電源の下がり方がコンデンサの放電より急になる角度
            double a = System.Math.PI / 2, b = System.Math.PI;
            for (var i = 0; i < 100; i++) { var m = (a + b) / 2; if (peak * System.Math.Cos(m) * w > -(peak * System.Math.Sin(m) - Drop) / tau) a = m; else b = m; }
            Leave = a;
            var start = peak * System.Math.Sin(Leave) - Drop;
            var turn = full ? System.Math.PI : 2 * System.Math.PI;
            // 次の山に出会う角度（次の山の始まりから数える）
            double lo = 0, hi = System.Math.PI / 2;
            for (var i = 0; i < 100; i++) { var m = (lo + hi) / 2; if (start * System.Math.Exp(-(m + turn - Leave) / (w * tau)) > peak * System.Math.Sin(m) - Drop) lo = m; else hi = m; }
            Meet = lo;
            Bottom = start * System.Math.Exp(-(Meet + turn - Leave) / (w * tau));
        }

        public bool Full { get; }
        public double Peak { get; }
        public double Hertz { get; }
        public double Load { get; }
        public double Farad { get; }
        /// <summary>電流の通り道にあるダイオードの電圧降下の合計。</summary>
        public double Drop { get; }
        public double Top { get; }
        public double Bottom { get; }
        /// <summary>出力が電源から離れる角度と、次の山に出会う角度（山の始まりから、rad）。</summary>
        public double Leave { get; }
        public double Meet { get; }
        public double Ripple => Top - Bottom;
        /// <summary>出力の山の周波数（全波は電源の 2 倍）。</summary>
        public double RippleHertz => Full ? 2 * Hertz : Hertz;
        /// <summary>リプルの近似 I ÷ (f C)。リプルが小さいときだけ合う。</summary>
        public double Estimate => Farad <= 0 ? Top : Top / Load / (RippleHertz * Farad);
        /// <summary>ダイオードが耐えるべき逆方向の電圧。半波（コンデンサあり）は 2 Vp − 0.7、無しは Vp。ブリッジは Vp − 0.7。</summary>
        public double PeakInverse => Full ? System.Math.Max(0, Peak - Diode.Drop) : Farad > 0 ? Peak + Top : Peak;

        /// <param name="angle">電源の角度（rad、0 以上）。</param>
        public double Source(double angle) => Peak * System.Math.Sin(angle);

        public double Output(double angle)
        {
            var turn = Full ? System.Math.PI : 2 * System.Math.PI;
            var x = angle % turn;
            double Hump(double t) => t <= System.Math.PI ? System.Math.Max(0, Peak * System.Math.Sin(t) - Drop) : 0;
            if (Farad <= 0 || Top <= 0) return Hump(x);
            if (x >= Meet && x <= Leave) return Hump(x);
            var after = x > Leave ? x - Leave : x + turn - Leave;
            return Hump(Leave) * System.Math.Exp(-after / (2 * System.Math.PI * Hertz * Load * Farad));
        }

        /// <summary>出力の平均（1 周期を細かく分けて足す）。</summary>
        public double Average()
        {
            const int n = 4000;
            double turn = Full ? System.Math.PI : 2 * System.Math.PI, sum = 0;
            for (var i = 0; i < n; i++) sum += Output((i + 0.5) * turn / n);
            return sum / n;
        }
    }
}
