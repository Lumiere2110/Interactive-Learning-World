using ILW.Learning.Core;
using ILW.LearningUI;
using ILW.Lessons.Physics.Magnetism;
using ILW.PhysicsBoard;
using ILW.Visualization.LowPoly;
using UnityEngine;

namespace ILW.LessonViews.Physics.Magnetism
{
    /// <summary>4 階の実験「電磁誘導」の図：磁場の中のコイル、レールの上の棒、自己誘導のコイル。</summary>
    [LessonView(InductionLesson.IdText)]
    public sealed class InductionView : MagnetismView
    {
        protected override void Draw(object result, bool answers)
        {
            var r = (InductionResult)result;
            Stage.Clear();
            if (r.Case == InductionCase.Coil) Coil(r, answers);
            else if (r.Case == InductionCase.Rod) Rod(r, answers);
            else Self(r, answers);
        }

        private static float Up(double tesla) => tesla <= 0 ? 0f : 0.06f + 0.28f * (float)(tesla / 0.5);

        private void Coil(InductionResult r, bool answers)
        {
            var radius = Mathf.Sqrt((float)r.Area / Mathf.PI) * 2.5f;
            var turn = Quaternion.Euler(0f, 0f, -r.Degrees);
            var axis = turn * Vector3.up;
            var center = Vector3.up * 0.24f;
            var rings = Mathf.Clamp(r.Turns / 50, 2, 8);
            for (var k = 0; k < rings; k++) Stage.Ring("Ring_" + k, center + axis * ((k - (rings - 1) / 2f) * 0.010f), axis, radius, 0.004f, Copper, 0.2f);
            // 左＝はじめ、右＝あと。コイルの中にも、あとの磁場を通す
            void Field(string name, float x, double b)
            {
                for (var k = -1; k <= 1; k++) Stage.Arrow3D(name + "_" + k, new Vector3(x, 0.02f, k * 0.09f), Vector3.up, Up(b), MagnetColor, 0.006f);
            }
            Field("Before", -0.42f, r.B1);
            Field("After", 0.42f, r.B2);
            Field("Through", 0f, r.B2);
            Text("BeforeLabel", "はじめ " + MagnetismTexts.Tesla(r.B1), -0.38f, -0.24f);
            Text("AfterLabel", "あと " + MagnetismTexts.Tesla(r.B2), 0.38f, -0.24f);
            Setting(r.Turns + " 巻き、θ = " + r.Degrees + "°");
            if (answers && r.Emf != 0) RingArrows("Induced", center, axis, radius + 0.014f, r.Emf > 0, BoardStage.NetColor, 4, Mathf.Clamp(radius, 0.05f, 0.12f), 0.007f);
        }

        private void Rod(InductionResult r, bool answers)
        {
            const float h = 0.05f, left = -0.42f, right = 0.42f, x = 0.10f;
            var half = (float)r.Rod.Length / 2f;
            foreach (var s in new[] { -1f, 1f }) Stage.Rod("Rail_" + s, new Vector3(left, h, s * half), new Vector3(right, h, s * half), 0.005f, new Color(0.55f, 0.58f, 0.62f));
            Stage.Rod("LeftWire", new Vector3(left, h, -half), new Vector3(left, h, half), 0.004f, new Color(0.55f, 0.58f, 0.62f));
            var box = new MeshBuilder();
            box.Box(new Vector3(left, h, 0f), new Vector3(0.03f, 0.03f, Mathf.Min(0.09f, half * 1.4f)));
            Stage.Part("Resistor", box, new Color(0.85f, 0.75f, 0.55f));
            Stage.Rod("Bar", new Vector3(x, h + 0.010f, -half - 0.03f), new Vector3(x, h + 0.010f, half + 0.03f), 0.008f, Copper, 0.2f);
            var up = Up(r.Rod.B) * 0.6f;
            for (var i = 0; i < 4; i++)
                foreach (var z in new[] { -0.5f, 0.5f }) Stage.Arrow3D("B_" + i + "_" + z, new Vector3(-0.32f + i * 0.2f, 0.01f, z * half), Vector3.up, up, MagnetColor, 0.005f);
            if (r.Rod.Speed > 0) Stage.Arrow3D("Velocity", new Vector3(x, h + 0.03f, half * 0.4f), Vector3.right, 0.08f + 0.14f * (float)(r.Rod.Speed / 5), VelocityColor, 0.008f);
            Setting("磁場 " + MagnetismTexts.Tesla(r.Rod.B) + "、R = " + r.Rod.Resistance.ToString("0") + " Ω");
            if (!answers || r.Rod.Current <= 0) return;
            // 上から見て時計回り：棒は手前へ、手前のレールは左へ、抵抗は奥へ、奥のレールは右へ
            var c = BoardStage.NetColor;
            var len = Mathf.Min(0.12f, half * 1.2f);
            Stage.Arrow3D("Current_bar", new Vector3(x, h + 0.026f, len / 2f), Vector3.back, len, c, 0.006f);
            Stage.Arrow3D("Current_near", new Vector3(-0.08f, h + 0.014f, -half), Vector3.left, 0.14f, c, 0.006f);
            Stage.Arrow3D("Current_left", new Vector3(left, h + 0.026f, -len / 2f), Vector3.forward, len, c, 0.006f);
            Stage.Arrow3D("Current_far", new Vector3(-0.22f, h + 0.014f, half), Vector3.right, 0.14f, c, 0.006f);
            Stage.Arrow3D("Brake", new Vector3(x, h + 0.03f, -half * 0.4f), Vector3.left, 0.14f, BrakeColor, 0.008f);
            Answer("I = " + MagnetismTexts.Ampere(r.Rod.Current) + "、F = " + MagnetismTexts.Newton(r.Rod.Force));
        }

        private void Self(InductionResult r, bool answers)
        {
            const float h = 0.16f, half = 0.20f, radius = 0.08f;
            var center = Vector3.up * h;
            var count = 6 + Mathf.RoundToInt((float)r.Inductance * 100f);
            for (var k = 0; k < count; k++) Stage.Ring("Ring_" + k, center + Vector3.right * Mathf.Lerp(-half, half, k / (count - 1f)), Vector3.right, radius, 0.0032f, Copper, 0.2f);
            foreach (var s in new[] { -1f, 1f }) Stage.Rod("Lead_" + s, new Vector3(s * half, h - radius, 0f), new Vector3(s * 0.44f, h - radius, 0f), 0.004f, Copper, 0.2f);
            var change = r.CurrentChange;
            if (change != 0) Stage.Arrow3D("Change", new Vector3(change > 0 ? -0.14f : 0.14f, h + 0.13f, 0f), change > 0 ? Vector3.right : Vector3.left, 0.28f, CurrentColor, 0.008f);
            Setting("橙：電流 0 → " + MagnetismTexts.Signed(change) + " A（右が +）");
            if (!answers || r.Emf == 0) return;
            Stage.Arrow3D("Emf", new Vector3(r.Emf > 0 ? -0.14f : 0.14f, h + 0.18f, 0f), r.Emf > 0 ? Vector3.right : Vector3.left, 0.28f, BoardStage.NetColor, 0.008f);
            Answer("緑：誘導起電力 " + MagnetismTexts.Volt(System.Math.Abs(r.Emf)));
        }
    }
}
