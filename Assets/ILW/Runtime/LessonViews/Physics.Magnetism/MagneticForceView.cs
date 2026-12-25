using System.Collections.Generic;
using System.Linq;
using ILW.Learning.Core;
using ILW.LearningUI;
using ILW.Lessons.Physics.Magnetism;
using ILW.Models.Physics;
using ILW.Models.Physics.Display;
using ILW.PhysicsBoard;
using UnityEngine;

namespace ILW.LessonViews.Physics.Magnetism
{
    /// <summary>3 階の実験 2「磁場の力」の図。粒子の軌道は、設定ごとに見やすい大きさにそろえて縮尺を書く。</summary>
    [LessonView(MagneticForceLesson.IdText)]
    public sealed class MagneticForceView : MagnetismView
    {
        private static readonly Color PathColor = new Color(1f, 0.72f, 0.05f);
        private static readonly LogArrowScale ParticleScale = new LogArrowScale(1e-14, 4, 0.06, 0.24);
        private static readonly LogArrowScale WireScale = new LogArrowScale(1, 6, 0.05, 0.24);
        private const float Scale = 1.4f;

        /// <summary>軌道の縮尺：図の 1 m が、実際の何 m か（粒子の実験で、答えを出しているときだけ）。</summary>
        public float MetersPerUnit { get; private set; }

        protected override void Draw(object result, bool answers)
        {
            var r = (MagneticForceResult)result;
            Stage.Clear();
            MetersPerUnit = 0f;
            if (r.Case == ForceCase.Particle) Particle(r, answers);
            else if (r.Case == ForceCase.Wire) Wire(r, answers);
            else Pair(r, answers);
        }

        private void Particle(MagneticForceResult r, bool answers)
        {
            var start = new Vector3(0f, 0.10f, 0f);
            if (answers)
            {
                var pts = r.Trace();
                double Span(System.Func<Vec3, double> f) => pts.Max(f) - pts.Min(f);
                double Middle(System.Func<Vec3, double> f) => (pts.Max(f) + pts.Min(f)) / 2;
                var s = System.Math.Min(System.Math.Min(0.56 / System.Math.Max(1e-12, Span(p => p.X)), 0.50 / System.Math.Max(1e-12, Span(p => p.Y))), 0.30 / System.Math.Max(1e-12, Span(p => p.Z)));
                MetersPerUnit = (float)(1 / s);
                double cx = Middle(p => p.X), cy = Middle(p => p.Y), low = pts.Min(p => p.Z);
                Vector3 Place(Vec3 p) => new Vector3((float)((p.X - cx) * s), 0.08f + (float)((p.Z - low) * s), (float)((p.Y - cy) * s));
                start = Place(pts[0]);
                Stage.Tube("Path", pts.Where((_, i) => i % 4 == 0).Select(Place).ToList(), 0.004f, PathColor, 0.4f);
                if (r.Force != 0) Stage.Arrow3D("Force", start, new Vector3(0f, 0f, r.Force > 0 ? 1f : -1f), (float)ParticleScale.Length(System.Math.Abs(r.Force)), BoardStage.NetColor, 0.008f);
                Answer("縮尺：図の 10 cm ＝ 実際の " + MagnetismTexts.Meter(0.1 / s));
            }
            Ball("Particle", start, 0.018f, r.Charge > 0 ? BoardStyle.Positive : BoardStyle.Negative);
            Stage.Arrow3D("Velocity", start, Dir(r.Velocity), 0.18f, VelocityColor, 0.008f);
            if (r.B != 0)
                foreach (var x in new[] { -0.40f, 0.40f })
                    foreach (var z in new[] { -0.26f, 0f, 0.26f })
                        Stage.Arrow3D("B_" + x + "_" + z, new Vector3(x, r.B > 0 ? 0.02f : 0.20f, z), r.B > 0 ? Vector3.up : Vector3.down, 0.18f, MagnetColor, 0.006f);
            if (r.E != 0)
                foreach (var x in new[] { -0.32f, 0.32f }) Stage.Arrow3D("E_" + x, new Vector3(x, 0.02f, -0.12f), Vector3.forward, 0.24f, BrakeColor, 0.006f);
            Setting((r.B == 0 ? "磁場なし" : "紫：磁場 " + MagnetismTexts.Tesla(r.B)) + (r.E == 0 ? "" : "、赤：電場 " + SiFormat.Format(r.E, "V/m")));
        }

        private void Wire(MagneticForceResult r, bool answers)
        {
            const float h = 0.27f;
            var half = (float)r.LengthM * Scale / 2f;
            Stage.Rod("Wire", new Vector3(-half, h, 0f), new Vector3(half, h, 0f), 0.008f, Copper, 0.2f);
            if (r.I1 != 0) Stage.Arrow3D("Current", new Vector3(r.I1 > 0 ? -half * 0.6f : half * 0.6f, h + 0.018f, 0f), r.I1 > 0 ? Vector3.right : Vector3.left, half * 1.2f, CurrentColor, 0.006f);
            if (r.WireB > 0)
            {
                var d = Dir(r.WireField);
                var side = new Vector3(-d.z, 0f, d.x);
                for (var k = -2; k <= 2; k++) Stage.Arrow3D("B_" + k, new Vector3(0f, 0.10f, 0f) + side * (k * 0.12f) - d * 0.18f, d, 0.36f, MagnetColor, 0.005f);
            }
            Setting("紫：磁場 " + MagnetismTexts.Tesla(r.WireB) + "、導線との角度 " + r.WireDegrees + "°");
            if (!answers) return;
            if (System.Math.Abs(r.WireForce) > 0) Stage.Arrow3D("Force", new Vector3(0f, h, 0f), r.WireForce > 0 ? Vector3.up : Vector3.down, (float)WireScale.Length(System.Math.Abs(r.WireForce)), BoardStage.NetColor, 0.010f);
            Answer("F = " + MagnetismTexts.Newton(System.Math.Abs(r.WireForce)));
        }

        private void Pair(MagneticForceResult r, bool answers)
        {
            const float h = 0.12f;
            var x = (float)r.DistanceM * Scale / 2f;
            var i = new[] { r.I1, r.I2 };
            for (var k = 0; k < 2; k++)
            {
                var side = k == 0 ? -1f : 1f;
                Stage.Rod("Wire_" + k, new Vector3(side * x, h, -0.30f), new Vector3(side * x, h, 0.30f), 0.006f, Copper, 0.2f);
                if (i[k] != 0) Stage.Arrow3D("Current_" + k, new Vector3(side * x, h + 0.014f, i[k] > 0 ? 0.05f : -0.05f), i[k] > 0 ? Vector3.forward : Vector3.back, 0.20f, CurrentColor, 0.007f);
                Text("I" + k + "Label", "I" + (k + 1) + " = " + MagnetismTexts.Signed(i[k]) + " A", side * Mathf.Max(x, 0.14f), 0.36f);
                if (!answers || r.PairForce == 0) continue;
                // 引き合う矢印は、間隔がせまいと重なるので、高さを少しずらす
                var dir = Vector3.right * (r.PairForce > 0 ? -side : side);
                Stage.Arrow3D("Force_" + k, new Vector3(side * x, h + 0.05f + k * 0.04f, 0f), dir, (float)WireScale.Length(System.Math.Abs(r.PairForce)), BoardStage.NetColor, 0.008f);
            }
            Setting("間隔 " + (r.DistanceM * 100).ToString("0") + " cm");
            if (answers) Answer("1 m あたりの力 " + SiFormat.Format(System.Math.Abs(r.PairForce), "N"));
        }
    }
}
