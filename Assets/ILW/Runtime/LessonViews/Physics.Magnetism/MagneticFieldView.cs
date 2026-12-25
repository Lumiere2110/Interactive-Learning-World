using ILW.Learning.Core;
using ILW.LearningUI;
using ILW.Lessons.Physics.Magnetism;
using ILW.Models.Physics;
using ILW.Models.Physics.Magnetism;
using ILW.PhysicsBoard;
using UnityEngine;

namespace ILW.LessonViews.Physics.Magnetism
{
    /// <summary>3 階の実験 1「電流がつくる磁場」の図。1 cm を 3D の 1.4 cm で描く。</summary>
    [LessonView(MagneticFieldLesson.IdText)]
    public sealed class MagneticFieldView : MagnetismView
    {
        private const float Scale = 1.4f, LoopHeight = 0.32f, CoilHeight = 0.18f;

        protected override void Draw(object result, bool answers)
        {
            var r = (MagneticFieldResult)result;
            Stage.Clear();
            if (r.Shape == CurrentShape.Wires) Wires(r, answers);
            else if (r.Shape == CurrentShape.Loop) Loop(r, answers);
            else Solenoid(r, answers);
        }

        private void Wires(MagneticFieldResult r, bool answers)
        {
            for (var k = 0; k < 2; k++)
            {
                var i = r.Currents[k];
                if (i == 0) continue;
                var x = (k == 0 ? -1 : 1) * MagneticFieldLesson.WireCm / 100f * Scale;
                Stage.Rod("Wire_" + k, new Vector3(x, 0f, 0f), new Vector3(x, 0.36f, 0f), 0.006f, Copper, 0.2f);
                Stage.Arrow3D("Current_" + k, new Vector3(x, i > 0 ? 0.20f : 0.36f, 0f), i > 0 ? Vector3.up : Vector3.down, 0.16f, CurrentColor, 0.010f);
                Text("I" + k + "Label", "I" + (k + 1) + " = " + MagnetismTexts.Signed(i) + " A", x, -0.34f);
            }
            var at = At(r.Point, Scale, 0.012f);
            Ball("Point", at, 0.012f, BoardStage.PointColor);
            if (!answers) return;
            for (var ix = -5; ix <= 5; ix++)
                for (var iy = -4; iy <= 4; iy++)
                {
                    var p = new Vec3(ix * 0.05, iy * 0.05, 0);
                    // 導線のすぐ近くと、観測点の上には描かない
                    if (System.Math.Abs(iy) == 0 && System.Math.Abs(ix) == 2 || Vec3.Distance(p, r.Point) < 0.02) continue;
                    if (Magnetostatics.TryWires(r.WireList, p.X, p.Y, out var b) && b.Length > 1e-12) Small("Field_" + ix + "_" + iy, At(p, Scale, 0.006f), Dir(b));
                }
            Net(r, at, "B = " + MagnetismTexts.Tesla(r.Magnitude));
        }

        private void Small(string name, Vector3 center, Vector3 dir) => Stage.Arrow3D(name, center - dir * 0.022f, dir, 0.044f, BoardStage.FieldColor, 0.003f);

        private void Net(MagneticFieldResult r, Vector3 at, string label)
        {
            if (r.Magnitude > 0) Stage.Arrow3D("Net", at, Dir(r.B), (float)FieldScale.Length(r.Magnitude), BoardStage.NetColor, 0.008f);
            Answer(label);
        }

        private void Loop(MagneticFieldResult r, bool answers)
        {
            var a = r.RadiusCm / 100f * Scale;
            var center = Vector3.up * LoopHeight;
            var rings = Mathf.Min(r.Turns, 5);
            for (var k = 0; k < rings; k++) Stage.Ring("Ring_" + k, center + Vector3.right * ((k - (rings - 1) / 2f) * 0.010f), Vector3.right, a, 0.004f, Copper, 0.2f);
            Stage.Rod("Axis", new Vector3(-0.42f, LoopHeight, 0f), new Vector3(0.42f, LoopHeight, 0f), 0.0012f, BoardStage.LineColor);
            if (r.Currents[0] != 0) RingArrows("Current", center, Vector3.right, a, r.Currents[0] > 0, CurrentColor, 4, Mathf.Clamp(a, 0.04f, 0.10f), 0.007f);
            Setting("I = " + MagnetismTexts.Signed(r.Currents[0]) + " A、" + r.Turns + " 巻き、a = " + r.RadiusCm + " cm");
            var at = new Vector3(r.AxisCm / 100f * Scale, LoopHeight, 0f);
            Ball("Point", at, 0.012f, BoardStage.PointColor);
            if (!answers) return;
            if (r.Currents[0] != 0)
                for (var ix = -5; ix <= 5; ix++)
                    for (var iy = -4; iy <= 4; iy++)
                    {
                        var p = new Vec3(ix * 0.05, iy * 0.05, 0);
                        var fromWire = System.Math.Sqrt(p.X * p.X + System.Math.Pow(System.Math.Abs(p.Y) - r.RadiusCm / 100.0, 2));
                        if (fromWire < 0.025 || Vec3.Distance(p, new Vec3(r.AxisCm / 100.0, 0, 0)) < 0.02) continue;
                        Small("Field_" + ix + "_" + iy, At(p, Scale, LoopHeight), Dir(Magnetostatics.LoopAt(r.Currents[0], r.RadiusCm / 100.0, r.Turns, p)));
                    }
            Net(r, at, "B = " + MagnetismTexts.Tesla(r.Magnitude));
        }

        private void Solenoid(MagneticFieldResult r, bool answers)
        {
            const float half = 0.36f, radius = 0.11f;
            var center = Vector3.up * CoilHeight;
            var count = 8 + r.PerMeter / 100;
            for (var k = 0; k < count; k++) Stage.Ring("Ring_" + k, center + Vector3.right * Mathf.Lerp(-half, half, k / (count - 1f)), Vector3.right, radius, 0.0032f, Copper, 0.2f);
            if (r.Currents[0] != 0)
                foreach (var x in new[] { -half, 0f, half }) RingArrows("Current_" + x, center + Vector3.right * x, Vector3.right, radius + 0.004f, r.Currents[0] > 0, CurrentColor, 4, 0.07f, 0.006f);
            Setting("I = " + MagnetismTexts.Signed(r.Currents[0]) + " A、n = " + r.PerMeter + " 巻き/m");
            if (!answers || r.Magnitude == 0) return;
            var dir = Dir(r.B);
            var length = (float)FieldScale.Length(r.Magnitude);
            foreach (var z in new[] { -0.05f, 0f, 0.05f })
                for (var k = -1; k <= 1; k++) Stage.Arrow3D("Inside_" + z + "_" + k, center + new Vector3(k * 0.24f, 0f, z) - dir * (Mathf.Min(length, 0.2f) / 2f), dir, Mathf.Min(length, 0.2f), BoardStage.NetColor, 0.005f);
            Answer("B = " + MagnetismTexts.Tesla(r.Magnitude));
        }
    }
}
