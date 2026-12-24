using UnityEngine;

namespace ILW.PhysicsBoard
{
    /// <summary>盤の上の 3D 表示の色と文字の約束（電磁気の教材で共通）。</summary>
    public static class BoardStyle
    {
        public static readonly Color Positive = new Color(0.92f, 0.32f, 0.30f);
        public static readonly Color Negative = new Color(0.30f, 0.52f, 0.96f);
        public static readonly Color Neutral = new Color(0.62f, 0.64f, 0.68f);
        /// <summary>力の矢印。</summary>
        public static readonly Color Force = new Color(1.00f, 0.80f, 0.25f);
        public static readonly Color Label = new Color(0.10f, 0.12f, 0.16f);

        /// <summary>3D の文字の大きさ（盤に寝かせて置く。字の高さは 3D で約 5 cm＝盤の 2.5 cm）。</summary>
        public const float LabelSize = 0.012f;

        /// <summary>文字を盤に寝かせる向き（読める面が上、字の上が奥）。立てると盤にめり込んで下半分が隠れる。</summary>
        public static readonly Quaternion FlatOnBoard = Quaternion.Euler(90f, 0f, 0f);

        /// <summary>電荷の色（正 = 赤、負 = 青、0 = 灰色）。</summary>
        public static Color ChargeColor(int nanoCoulomb) => nanoCoulomb > 0 ? Positive : nanoCoulomb < 0 ? Negative : Neutral;
    }
}
