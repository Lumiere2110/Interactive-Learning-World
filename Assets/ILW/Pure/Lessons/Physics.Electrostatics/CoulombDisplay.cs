using ILW.Models.Physics.Display;

namespace ILW.Lessons.Physics.Electrostatics
{
    /// <summary>
    /// 実験台の 3D 表示の約束（表示側はこれに従って描くだけ）。盤の 1 cm は 3D で 2 cm（設計 §4.2）。
    /// 力の矢印は対数の長さ：基準 10^-2 N で 0.65 m、6 桁下（10^-8 N）で 0.05 m。実験 1 の力（約 3.6×10^-8 〜 9.0×10^-3 N）は切らずに入る。
    /// </summary>
    public static class CoulombDisplay
    {
        /// <summary>盤の 1 m が 3D で何 m か。</summary>
        public const double BoardToWorld = 2.0;
        /// <summary>盤の大きさ（m）：60 cm × 40 cm。</summary>
        public const double BoardWidth = 0.60, BoardDepth = 0.40;
        public static readonly LogArrowScale ForceScale = new LogArrowScale(1e-2, 6, 0.05, 0.65);
        /// <summary>電荷の球の半径（3D、m）：電気量の大きさが 1 nC で 0.025、10 nC で 0.05（大きさの目安。比は数値で読む）。</summary>
        public static double SphereRadius(int nanoCoulomb) => nanoCoulomb == 0 ? 0.02 : 0.025 + 0.025 * (System.Math.Abs(nanoCoulomb) - 1) / 9.0;
    }
}

namespace ILW.Lessons.Physics.Electrostatics
{
    /// <summary>
    /// 実験 2・3 の表示の約束。盤の 1 cm は 3D で 2 cm（<see cref="CoulombDisplay.BoardToWorld"/>）、盤の +y は奥（3D の +z）。
    /// 電場の矢印は対数の長さ：基準 10^6 N/C で 0.30 m、5 桁下（10 N/C）で 0.04 m。実験 2・3 の電場（約 25〜9×10^5 N/C）は切らずに入る。
    /// 盤全体の目安の矢印は短い（10 cm ごとの点で 0.02〜0.08 m）。力の矢印は実験 1 と同じ。
    /// </summary>
    public static class FieldDisplay
    {
        public static readonly ILW.Models.Physics.Display.LogArrowScale FieldScale = new ILW.Models.Physics.Display.LogArrowScale(1e6, 5, 0.04, 0.30);
        public static readonly ILW.Models.Physics.Display.LogArrowScale GridScale = new ILW.Models.Physics.Display.LogArrowScale(1e6, 5, 0.02, 0.08);
        /// <summary>盤全体の目安の矢印を置く間隔（cm）。</summary>
        public const int GridStep = 10;
    }
}
