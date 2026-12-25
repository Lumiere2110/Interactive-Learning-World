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
    /// <summary>2 階の実験 2「ガウスの法則」の図：対称な電荷と、それを囲む閉じた面（紫の骨組み）、面の上の電場。1 cm を 3D の 1 cm で描く。</summary>
    [LessonView(GaussLesson.IdText)]
    public sealed class GaussView : LabView
    {
        private const float Thin = 0.0025f;
        /// <summary>直線・円柱の高さ（3D の m。長さ 10 cm の円柱を 2 倍に描く）。</summary>
        private const float LineHeight = 0.36f, CylinderHeight = 0.20f;

        public BoardStage Stage { get; private set; }

        protected override void CreateStage(Transform stage) => Stage = BoardStage.Create(stage, "GaussStage");
        protected override void ClearStage() => Stage.Clear();

        protected override void Draw(object result, bool answers)
        {
            var g = (GaussResult)result;
            Stage.Clear();
            var color = BoardStyle.ChargeColor(g.RawAmount);
            float r = (float)g.R, R = (float)g.Radius;
            var face = BoardStage.PointColor;
            var arrow = answers ? (float)FieldDisplay.FieldScale.Length(System.Math.Abs(g.Field)) * 0.7f : 0f;
            var sign = g.Field < 0 ? -1f : 1f;
            void Field(string name, Vector3 at, Vector3 outward)
            {
                if (arrow <= 0f) return;
                // 内向きは、矢印の先が面に着くように描く
                Stage.Arrow3D(name, sign > 0 ? at : at + outward * arrow, outward * sign, arrow, BoardStage.NetColor, 0.005f);
            }

            if (g.Shape == ChargeShape.Shell || g.Shape == ChargeShape.Ball)
            {
                if (g.Shape == ChargeShape.Ball)
                {
                    // 盤で切った断面（円）と、電荷の外側の輪
                    var b = new MeshBuilder();
                    b.Prism(new Vector3(0f, 0.001f, 0f), R, R, 0.004f, 48);
                    Stage.Part("Body", b, color * 0.75f + new Color(0f, 0f, 0f, 0.25f));
                }
                Stage.Ring("BodyEdge", new Vector3(0f, 0.006f, 0f), Vector3.up, R, 0.004f, color);
                for (var i = 0; i < 3; i++) Stage.Ring("BodyDome_" + i, Vector3.zero, Quaternion.Euler(0f, i * 60f, 0f) * Vector3.right, R, 0.0018f, color, 0f, 90f, 270f);
                Stage.Ring("Surface", new Vector3(0f, 0.012f, 0f), Vector3.up, r, Thin * 1.6f, face, 0.4f);
                for (var i = 0; i < 4; i++) Stage.Ring("SurfaceDome_" + i, Vector3.zero, Quaternion.Euler(0f, i * 45f + 22.5f, 0f) * Vector3.right, r, Thin * 0.7f, face, 0.4f, 90f, 270f);
                for (var i = 0; i < 8; i++)
                {
                    var o = Quaternion.Euler(0f, i * 45f, 0f) * Vector3.right;
                    Field("Field_" + i, new Vector3(0f, 0.012f, 0f) + o * r, o);
                }
                Field("Field_up", Vector3.up * r, Vector3.up);
                Stage.LabelAt("RLabel", "R = " + g.RadiusCm + " cm", new Vector3(-0.42f, 0.004f, 0.30f));
                Stage.LabelAt("rLabel", "r = " + g.RCm + " cm", new Vector3(-0.42f, 0.004f, 0.22f));
            }
            else if (g.Shape == ChargeShape.Line)
            {
                Stage.Rod("Body", Vector3.zero, Vector3.up * LineHeight, 0.006f, color, 0.3f);
                var low = (LineHeight - CylinderHeight) / 2f;
                for (var k = 0; k < 2; k++) Stage.Ring("Surface_" + k, Vector3.up * (low + k * CylinderHeight), Vector3.up, r, Thin * 1.4f, face, 0.4f);
                for (var i = 0; i < 8; i++)
                {
                    var o = Quaternion.Euler(0f, i * 45f, 0f) * Vector3.right;
                    Stage.Rod("SurfaceSide_" + i, o * r + Vector3.up * low, o * r + Vector3.up * (low + CylinderHeight), Thin * 0.7f, face, 0.4f);
                    Field("Field_" + i, o * r + Vector3.up * (LineHeight / 2f), o);
                }
                Stage.LabelAt("rLabel", "r = " + g.RCm + " cm", new Vector3(-0.42f, 0.004f, 0.30f));
            }
            else
            {
                var b = new MeshBuilder();
                b.Box(new Vector3(0f, 0.16f, 0f), new Vector3(0.006f, 0.32f, 0.66f));
                Stage.Part("Body", b, color * 0.75f + new Color(0f, 0f, 0f, 0.25f));
                const float radius = 0.0564f; // 底面積 100 cm²
                var mid = Vector3.up * 0.18f;
                foreach (var s in new[] { -1f, 1f })
                {
                    Stage.Ring("Surface_" + s, mid + Vector3.right * (s * r), Vector3.right, radius, Thin * 1.2f, face, 0.4f);
                    for (var i = -1; i <= 1; i++) Field("Field_" + s + "_" + i, mid + new Vector3(s * r, 0f, i * radius * 0.7f), Vector3.right * s);
                }
                for (var i = 0; i < 6; i++)
                {
                    var o = Quaternion.Euler(i * 60f, 0f, 0f) * Vector3.up * radius;
                    Stage.Rod("SurfaceSide_" + i, mid + o - Vector3.right * r, mid + o + Vector3.right * r, Thin * 0.7f, face, 0.4f);
                }
                Stage.LabelAt("rLabel", "面から " + g.RCm + " cm", new Vector3(-0.42f, 0.004f, 0.30f));
            }
            if (answers) Stage.LabelAt("FieldLabel", "E = " + FieldTexts.Field(System.Math.Abs(g.Field)), new Vector3(0.36f, 0.004f, 0.30f));
        }

        public override void Dispose()
        {
            if (Stage != null) Object.Destroy(Stage.gameObject);
            Stage = null;
        }
    }
}
