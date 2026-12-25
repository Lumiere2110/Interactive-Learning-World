using System.Collections.Generic;
using System.Linq;
using ILW.ExperimentUI;
using ILW.Learning.Core;
using ILW.LearningUI;
using ILW.Lessons.Physics.Electrostatics;
using ILW.Models.Physics;
using ILW.Models.Physics.Display;
using ILW.Models.Physics.Electrostatics;
using ILW.PhysicsBoard;
using ILW.Visualization.LowPoly;
using UnityEngine;
using UnityEngine.UI;

namespace ILW.LessonViews.Physics.Electrostatics
{
    /// <summary>
    /// 2 階の実験 1「電位と等電位面」の図：盤の等電位線（または高さで表した山と谷）、電荷、点 A・B、運ぶ道、電場の矢印。
    /// ボタンの名前：View_flat・View_height。
    /// </summary>
    [LessonView(PotentialLesson.IdText)]
    public sealed class PotentialView : LabView
    {
        private const int Columns = 121, Rows = 81;
        private const double HalfX = 0.30, HalfY = 0.20;
        /// <summary>「山と谷」で切る電位と、その高さ（0 V の面からの高さ、3D の m）。</summary>
        public const double CutVolts = 1500;
        public const float CutHeight = 0.20f, ZeroHeight = 0.24f;
        // 電位の色：正（赤）〜 0（灰色）〜 負（青）。どちらの側も、0 から離れるほど濃い
        private static readonly Color[] BandColors =
        {
            new Color(0.16f, 0.33f, 0.80f), new Color(0.38f, 0.55f, 0.90f), new Color(0.66f, 0.76f, 0.92f), new Color(0.80f, 0.80f, 0.80f),
            new Color(0.94f, 0.74f, 0.70f), new Color(0.92f, 0.50f, 0.45f), new Color(0.80f, 0.22f, 0.20f),
        };
        private static readonly double[] BandEdges = { -800, -300, -50, 50, 300, 800 };
        private static readonly Color PathColor = new Color(1f, 0.72f, 0.05f);

        private Button flatButton, heightButton;

        public BoardStage Stage { get; private set; }
        /// <summary>電位を高さで表しているか（ふつうは等電位線）。</summary>
        public bool ShowHeight { get; private set; }

        protected override void CreateStage(Transform stage) => Stage = BoardStage.Create(stage, "PotentialStage");
        protected override void ClearStage() => Stage.Clear();

        protected override void BuildViewOptions(Transform left)
        {
            var row = UiKit.Row(left, "ViewOptions", 34);
            flatButton = UiKit.Button(row, "View_flat", "図：等電位線", () => SetHeight(false), 15);
            heightButton = UiKit.Button(row, "View_height", "図：山と谷（高さ＝電位）", () => SetHeight(true), 15);
        }

        public void SetHeight(bool on)
        {
            ShowHeight = on;
            Refresh();
        }

        protected override void Draw(object result, bool answers)
        {
            UiKit.SetSelected(flatButton, !ShowHeight);
            UiKit.SetSelected(heightButton, ShowHeight);
            Draw((PotentialResult)result, answers, answers, ShowHeight && answers, true);
        }

        protected override void DrawExercise(string kind, object result) => Draw((PotentialResult)result, kind == "map", false, false, false);

        /// <param name="lines">等電位線を出す。</param>
        /// <param name="answers">電場の矢印・電位の値・運ぶ道を出す。</param>
        /// <param name="height">等電位線の代わりに、高さで表した面を出す。</param>
        /// <param name="showB">点 B も出す（点 A だけを聞く問題では出さない）。</param>
        private void Draw(PotentialResult r, bool lines, bool answers, bool height, bool showB)
        {
            Stage.Clear();
            var grid = lines || height ? PotentialMap.Sample(r.Charges, -HalfX, HalfX, -HalfY, HalfY, Columns, Rows) : null;
            if (height) Surface(grid);
            else if (lines) Contours(r, grid);
            for (var i = 0; i < 3; i++)
            {
                var c = r.BoardCharges[i];
                if (c.Placed && !height) Stage.Charge("Charge_" + "ABC"[i], c.Position, c.Q, "Q" + "ABC"[i] + " " + CoulombTexts.NanoCoulomb(c.Q));
                else if (c.Placed) Stage.LabelAt("Charge_" + "ABC"[i] + "_Label", "Q" + "ABC"[i], At(c.Position, ZeroHeight + (c.Q > 0 ? CutHeight + 0.03f : 0.03f)));
            }
            float Up(Vec3 p) => height ? HeightAt(r, p) + 0.012f : 0.012f;
            if (height)
            {
                Dot("PointA", r.A, Up(r.A)); Stage.LabelAt("PointA_Label", "A", At(r.A, Up(r.A) + 0.02f) + new Vector3(-0.04f, 0f, 0.04f));
                Dot("PointB", r.B, Up(r.B)); Stage.LabelAt("PointB_Label", "B", At(r.B, Up(r.B) + 0.02f) + new Vector3(-0.04f, 0f, 0.04f));
            }
            else
            {
                Stage.PointMark("PointA", r.A, "A", BoardStage.PointColor);
                if (showB && !r.B.Equals(r.A)) Stage.PointMark("PointB", r.B, "B", BoardStage.PointColor);
            }
            if (!answers) return;
            if (r.Path.Count > 1 && !r.A.Equals(r.B))
            {
                var pts = new List<Vector3>();
                for (var i = 0; i + 1 < r.Path.Count; i++)
                    for (var k = 0; k <= 40; k++)
                    {
                        var p = r.Path[i] + (r.Path[i + 1] - r.Path[i]) * (k / 40.0);
                        pts.Add(At(p, Up(p)));
                    }
                Stage.Tube("Path", pts, 0.004f, PathColor, 0.5f);
            }
            if (height) return;
            foreach (var (name, p, e, v) in new[] { ("A", r.A, r.FieldA, r.VA), ("B", r.B, r.FieldB, r.VB) })
            {
                Stage.Arrow("Field_" + name, BoardStage.ToLocal(p, 0.02f), e, (float)FieldDisplay.FieldScale.Length(e.Length), BoardStage.NetColor, 0.007f);
                Stage.Label("V_" + name, SiFormat.Format(v, "V"), BoardStage.ToLocal(p, 0f) + new Vector3(0f, 0f, -0.06f));
            }
        }

        private static Vector3 At(Vec3 p, float h) => BoardStage.ToLocal(p, h);

        private void Dot(string name, Vec3 p, float h)
        {
            var b = new MeshBuilder();
            b.Sphere(Vector3.zero, 0.014f, 6, 12);
            Stage.Part(name, b, BoardStage.PointColor, 0.8f).localPosition = At(p, h);
        }

        private static float Height(double v) => ZeroHeight + CutHeight * (float)(System.Math.Max(-CutVolts, System.Math.Min(CutVolts, v)) / CutVolts);

        private static float HeightAt(PotentialResult r, Vec3 p) => Height(r.Charges.Sum(c => PhysicalConstants.Coulomb * c.Charge / System.Math.Max(0.001, Vec3.Distance(p, c.Position))));

        /// <summary>等電位線。0 V の両側に同じ間隔で引く（正は赤、負は青、0 は黒）。</summary>
        private void Contours(PotentialResult r, double[,] grid)
        {
            for (var n = -PotentialResult.LevelsPerSide; n <= PotentialResult.LevelsPerSide; n++)
            {
                var segments = PotentialMap.Contour(grid, n * r.LevelStep, -HalfX, HalfX, -HalfY, HalfY);
                if (segments.Count == 0 || r.Charges.Count == 0) continue;
                var b = new MeshBuilder();
                foreach (var (a, c) in segments)
                {
                    Vector3 p = At(a, 0.003f), q = At(c, 0.003f), d = q - p;
                    if (d.magnitude < 0.002f) continue; // 短すぎると面の向きが決まらず黒くなる。すき間は、となりの線を少し伸ばして埋める
                    p -= d.normalized * 0.0011f; q += d.normalized * 0.0011f;
                    var side = Vector3.Cross(Vector3.up, d.normalized) * (n == 0 ? 0.0035f : 0.0026f);
                    b.Quad(p - side, q - side, q + side, p + side); // 上の面だけ（裏も描くと、ちらつく）
                }
                if (b.VertexCount > 0) Stage.Part("Level_" + n, b, n > 0 ? BoardStyle.Positive : n < 0 ? BoardStyle.Negative : BoardStage.LineColor, 0f, false);
            }
        }

        /// <summary>電位を高さにした面。電位の帯ごとに色を変える（マスの真ん中の電位で決める）。</summary>
        private void Surface(double[,] grid)
        {
            var bands = BandColors.Select(_ => new MeshBuilder()).ToArray();
            const int skip = 2;
            Vector3 P(int i, int j)
            {
                var v = grid[i, j];
                return At(new Vec3(-HalfX + 2 * HalfX * i / (Columns - 1), -HalfY + 2 * HalfY * j / (Rows - 1), 0), Height(double.IsNaN(v) ? Near(grid, i, j) : v));
            }
            for (var i = 0; i + skip < Columns; i += skip)
                for (var j = 0; j + skip < Rows; j += skip)
                {
                    var v = grid[i + skip / 2, j + skip / 2];
                    if (double.IsNaN(v)) v = Near(grid, i + skip / 2, j + skip / 2);
                    var band = BandEdges.Count(e => v > e);
                    Vector3 a = P(i, j), b = P(i, j + skip), c = P(i + skip, j + skip), d = P(i + skip, j);
                    bands[band].Quad(a, b, c, d);
                    bands[band].Quad(d, c, b, a);
                }
            for (var k = 0; k < bands.Length; k++) if (bands[k].VertexCount > 0) Stage.Part("Surface_" + k, bands[k], BandColors[k], 0f, false);
        }

        /// <summary>電荷の上の点（値が決まらない）は、となりの点の符号の側で切った高さにする。</summary>
        private static double Near(double[,] grid, int i, int j) => (i > 0 ? grid[i - 1, j] : grid[i + 1, j]) > 0 ? CutVolts : -CutVolts;

        public override void Dispose()
        {
            if (Stage != null) Object.Destroy(Stage.gameObject);
            Stage = null;
        }
    }
}
