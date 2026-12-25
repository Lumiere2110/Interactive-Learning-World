using System.Linq;
using ILW.Learning.Core;
using ILW.LearningUI;
using ILW.Lessons.Physics.Magnetism;
using ILW.PhysicsBoard;
using ILW.Visualization.LowPoly;
using UnityEngine;

namespace ILW.LessonViews.Physics.Magnetism
{
    /// <summary>5 階の実験「電磁波」の図：直交しながら進む電場と磁場、充電中の極板の間の変位電流。</summary>
    [LessonView(WaveLesson.IdText)]
    public sealed class WaveView : MagnetismView
    {
        private const float Scale = 1.6f, Middle = 0.24f, Swing = 0.17f;

        protected override void Draw(object result, bool answers)
        {
            var r = (WaveResult)result;
            Stage.Clear();
            if (r.Case == WaveCase.Wave) Wave(r, answers);
            else Displacement(r, answers);
        }

        private void Wave(WaveResult r, bool answers)
        {
            var half = (float)WaveLesson.Span * Scale / 2f;
            Stage.Rod("Axis", new Vector3(-half, Middle, 0f), new Vector3(half, Middle, 0f), 0.0014f, BoardStage.LineColor);
            Stage.Arrow3D("Propagation", new Vector3(half - 0.10f, Middle, 0f), Vector3.right, 0.16f, VelocityColor, 0.010f);
            Setting("f = " + (r.Frequency / 1e9).ToString("0.0") + " GHz、εr = " + r.Er);
            if (!answers) return;
            float X(double meters) => (float)(meters * Scale) - half;
            float Of(double meters) => (float)(r.FieldAt(meters) / r.E0) * Swing;
            var xs = Enumerable.Range(0, 481).Select(i => WaveLesson.Span * i / 480).ToList();
            Stage.Tube("E", xs.Select(x => new Vector3(X(x), Middle + Of(x), 0f)).ToList(), 0.0035f, BrakeColor, 0.4f);
            Stage.Tube("B", xs.Select(x => new Vector3(X(x), Middle, -Of(x))).ToList(), 0.0035f, BoardStage.FieldColor, 0.4f);
            for (var i = 0; i <= 36; i++)
            {
                var m = WaveLesson.Span * i / 36;
                var f = Of(m);
                if (Mathf.Abs(f) < 0.012f) continue;
                var at = new Vector3(X(m), Middle, 0f);
                Stage.Arrow3D("EArrow_" + i, at, Vector3.up * Mathf.Sign(f), Mathf.Abs(f), BrakeColor, 0.0025f);
                Stage.Arrow3D("BArrow_" + i, at, Vector3.back * Mathf.Sign(f), Mathf.Abs(f), BoardStage.FieldColor, 0.0025f);
            }
            Answer("赤：電場　水色：磁場　波長 " + MagnetismTexts.Meter(r.Wavelength));
        }

        private void Displacement(WaveResult r, bool answers)
        {
            const float low = 0.12f, high = 0.30f, k = 1.4f;
            float plate = (float)r.Plate * k, radius = (float)r.R * k, mid = (low + high) / 2f;
            void Disc(string name, float y, Color c)
            {
                var b = new MeshBuilder();
                b.Prism(new Vector3(0f, y, 0f), plate, plate, 0.008f, 40);
                Stage.Part(name, b, c);
            }
            Disc("PlatePositive", low - 0.008f, BoardStyle.Positive);
            Disc("PlateNegative", high, BoardStyle.Negative);
            Stage.Rod("LeadLow", new Vector3(0f, 0f, 0f), new Vector3(0f, low - 0.008f, 0f), 0.006f, Copper, 0.2f);
            Stage.Rod("LeadHigh", new Vector3(0f, high + 0.008f, 0f), new Vector3(0f, 0.46f, 0f), 0.006f, Copper, 0.2f);
            Stage.Arrow3D("Current", new Vector3(0f, 0.34f, 0f), Vector3.up, 0.11f, CurrentColor, 0.010f);
            Stage.Ring("Circle", new Vector3(0f, mid, 0f), Vector3.up, radius, 0.0025f, BoardStage.FieldColor, 0.3f);
            Setting("充電 " + MagnetismTexts.Ampere(r.Current) + "、R = " + (r.Plate * 100).ToString("0") + " cm、r = " + (r.R * 100).ToString("0") + " cm");
            foreach (var s in new[] { 0.35f, 0.8f })
                for (var i = 0; i < 6; i++)
                {
                    var o = Quaternion.Euler(0f, i * 60f + s * 40f, 0f) * Vector3.right * (plate * s);
                    Stage.Arrow3D("E_" + s + "_" + i, o + Vector3.up * (low + 0.01f), Vector3.up, high - low - 0.02f, MagnetColor, 0.003f);
                }
            if (!answers) return;
            // 変化する電場は上向きに増えるので、磁場は上から見て反時計回り
            RingArrows("B", new Vector3(0f, mid, 0f), Vector3.up, radius, true, BoardStage.NetColor, 6, Mathf.Clamp(radius * 0.8f, 0.03f, 0.12f), 0.006f);
            Answer("B = " + MagnetismTexts.Tesla(r.B));
        }
    }
}
