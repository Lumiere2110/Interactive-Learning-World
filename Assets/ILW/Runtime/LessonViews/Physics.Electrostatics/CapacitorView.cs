using ILW.ExperimentUI;
using ILW.Learning.Core;
using ILW.LearningUI;
using ILW.Lessons.Physics.Electrostatics;
using ILW.Models.Physics.Display;
using ILW.Models.Physics.Electrostatics;
using ILW.PhysicsBoard;
using ILW.Visualization.LowPoly;
using UnityEngine;

namespace ILW.LessonViews.Physics.Electrostatics
{
    /// <summary>2 階の実験 3「平行板コンデンサ」の図：左に変える前、右に変えた後。間隔は 15 倍、極板の 1 辺は 2.4 倍に拡大する。</summary>
    [LessonView(CapacitorLesson.IdText)]
    public sealed class CapacitorView : LabView
    {
        private const float GapScale = 15f, SideScale = 2.4f, Floor = 0.05f, Plate = 0.008f;
        private static readonly Color PlateColor = new Color(0.36f, 0.40f, 0.47f);
        private static readonly LogArrowScale FieldScale = new LogArrowScale(1e5, 5, 0.03, 0.12);
        private static readonly Color WireColor = new Color(0.25f, 0.27f, 0.32f);

        public BoardStage Stage { get; private set; }

        protected override void CreateStage(Transform stage) => Stage = BoardStage.Create(stage, "CapacitorStage");
        protected override void ClearStage() => Stage.Clear();

        protected override void Draw(object result, bool answers)
        {
            var r = (CapacitorResult)result;
            Stage.Clear();
            One("Before", r.Before, -0.30f, true, answers, "はじめ");
            One("After", r.After, 0.30f, !r.Cut, answers, "あと");
        }

        private void One(string name, ParallelPlate p, float x, bool connected, bool answers, string title)
        {
            float side = Mathf.Sqrt((float)p.Area) * SideScale, gap = (float)p.Gap * GapScale;
            var c = new Vector3(x, 0f, 0.06f);
            var low = Floor + Plate / 2f;
            var high = Floor + Plate + gap + Plate / 2f;
            foreach (var (n, y) in new[] { ("Low", low), ("High", high) })
            {
                var b = new MeshBuilder();
                b.Box(c + Vector3.up * y, new Vector3(side, Plate, side));
                Stage.Part(name + "_" + n, b, PlateColor);
            }
            var er = (int)p.RelativePermittivity;
            if (er > 1)
            {
                var b = new MeshBuilder();
                b.Box(c + Vector3.up * (Floor + Plate + gap / 2f), new Vector3(side * 0.96f, gap * 0.98f, side * 0.98f));
                Stage.Part(name + "_Dielectric", b, Color.Lerp(new Color(0.80f, 0.72f, 0.42f), new Color(0.66f, 0.40f, 0.05f), (er - 1) / 9f));
            }
            // 支えと、電源への線
            var post = new MeshBuilder();
            post.Box(c + new Vector3(0f, Floor / 2f, 0f), new Vector3(0.03f, Floor, 0.03f));
            Stage.Part(name + "_Post", post, WireColor);
            float left = x - side / 2f, bx = x - 0.05f;
            const float bz = -0.24f;
            if (connected)
            {
                var battery = new MeshBuilder();
                battery.Box(new Vector3(x, 0.025f, bz), new Vector3(0.12f, 0.05f, 0.05f));
                Stage.Part(name + "_Battery", battery, new Color(0.30f, 0.34f, 0.42f));
                Stage.Rod(name + "_PlusCap", new Vector3(bx - 0.01f, 0.025f, bz), new Vector3(bx - 0.03f, 0.025f, bz), 0.012f, BoardStyle.Positive);
                Stage.Tube(name + "_WirePlus", new[] { new Vector3(bx - 0.03f, 0.025f, bz), new Vector3(left - 0.03f, 0.025f, bz), new Vector3(left - 0.03f, 0.025f, c.z), new Vector3(left - 0.03f, high, c.z), new Vector3(left, high, c.z) }, 0.004f, BoardStyle.Positive);
                Stage.Tube(name + "_WireMinus", new[] { new Vector3(x + 0.06f, 0.025f, bz), new Vector3(x + side / 2f + 0.03f, 0.025f, bz), new Vector3(x + side / 2f + 0.03f, low, c.z), new Vector3(x + side / 2f, low, c.z) }, 0.004f, WireColor);
            }
            // 題名は上の極板と同じ高さで、奥の縁の外側に置く（盤の面に置くと、間隔を広げたときに極板の後ろへ隠れる）
            Stage.LabelAt(name + "_Title", title, new Vector3(x, high + Plate / 2f, c.z + side / 2f + 0.06f));
            if (!answers) return;

            // 電荷の玉（数は電気量の対数の目安）と、手前の縁の電場の矢印
            var n0 = Mathf.Clamp(Mathf.RoundToInt(2f * (float)System.Math.Log10(System.Math.Max(1, p.Charge / 1e-12)) - 1f), 1, 9);
            MeshBuilder plus = new MeshBuilder(), minus = new MeshBuilder();
            for (var i = 0; i < n0; i++)
            {
                var px = x + side * 0.9f * ((i + 0.5f) / n0 - 0.5f);
                plus.Sphere(new Vector3(px, high + Plate / 2f + 0.006f, c.z - side / 2f + 0.01f), 0.008f, 6, 10);
                minus.Sphere(new Vector3(px, low - Plate / 2f - 0.006f, c.z - side / 2f + 0.01f), 0.008f, 6, 10);
            }
            Stage.Part(name + "_Plus", plus, BoardStyle.Positive, 0.3f);
            Stage.Part(name + "_Minus", minus, BoardStyle.Negative, 0.3f);
            var len = Mathf.Min((float)FieldScale.Length(p.Field), gap);
            for (var i = -1; i <= 1; i++)
                Stage.Arrow3D(name + "_Field_" + i, new Vector3(x + i * side * 0.32f, Floor + Plate + gap / 2f + len / 2f, c.z - side / 2f - 0.012f), Vector3.down, len, BoardStage.NetColor, 0.004f);
            Stage.LabelAt(name + "_Charge", "Q " + SiFormat.Format(p.Charge, "C"), new Vector3(x, 0.004f, -0.38f));
            Stage.LabelAt(name + "_Values", "V " + SiFormat.Format(p.Voltage, "V"), new Vector3(x, 0.004f, -0.31f));
        }

        public override void Dispose()
        {
            if (Stage != null) Object.Destroy(Stage.gameObject);
            Stage = null;
        }
    }
}
