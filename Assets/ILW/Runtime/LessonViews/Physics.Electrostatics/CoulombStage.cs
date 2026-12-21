using System.Collections.Generic;
using ILW.Lessons.Physics.Electrostatics;
using ILW.Visualization.LowPoly;
using ILW.Visualization.Text;
using UnityEngine;

namespace ILW.LessonViews.Physics.Electrostatics
{
    /// <summary>描き方の選び方（確認問題では答えになるものを隠す）。</summary>
    public sealed class CoulombStageOptions
    {
        public bool ShowArrows = true;
        public bool ShowForceLabels = true;
    }

    /// <summary>
    /// 実験台の上の 3D 表示（計算はしない。<see cref="CoulombResult"/> と <see cref="CoulombDisplay"/> の約束を写すだけ）。
    /// 置き場所（ステージ）の原点は盤の中心。ローカルの x が盤の横（q1 は −x、q2 は +x）、y が上。盤の 1 cm は 3D で 2 cm。
    /// 電荷は球（正 = 赤、負 = 青、0 = 灰色）、力は対数の長さの矢印（横に値）、距離は盤の上の線（横に r）。
    /// </summary>
    public sealed class CoulombStage : MonoBehaviour
    {
        public static readonly Color Positive = new Color(0.92f, 0.32f, 0.30f);
        public static readonly Color Negative = new Color(0.30f, 0.52f, 0.96f);
        public static readonly Color Neutral = new Color(0.62f, 0.64f, 0.68f);
        public static readonly Color ArrowColor = new Color(1.00f, 0.80f, 0.25f);
        private static readonly Color LabelColor = new Color(0.10f, 0.12f, 0.16f);

        private readonly List<GameObject> parts = new List<GameObject>();

        /// <summary>今描いている矢印の長さ（3D、m。テストで確かめる）。</summary>
        public float ArrowLength1 { get; private set; }
        public float ArrowLength2 { get; private set; }
        public Transform Charge1 { get; private set; }
        public Transform Charge2 { get; private set; }
        public int ArrowCount { get; private set; }

        public static CoulombStage Create(Transform stage)
        {
            var go = new GameObject("CoulombStage");
            go.transform.SetParent(stage, false);
            return go.AddComponent<CoulombStage>();
        }

        public static Color ChargeColor(int nanoCoulomb) => nanoCoulomb > 0 ? Positive : nanoCoulomb < 0 ? Negative : Neutral;

        /// <summary>盤の上の位置（m）→ ステージのローカル座標。</summary>
        public static Vector3 ToLocal(double boardX, float height) => new Vector3((float)(boardX * CoulombDisplay.BoardToWorld), height, 0f);

        public void Show(CoulombResult r, CoulombStageOptions options = null)
        {
            options = options ?? new CoulombStageOptions();
            foreach (var p in parts) if (p != null) Destroy(p);
            parts.Clear();
            ArrowCount = 0;
            ArrowLength1 = ArrowLength2 = 0f;

            var s = r.Setting;
            var rad1 = (float)CoulombDisplay.SphereRadius(s.Q1);
            var rad2 = (float)CoulombDisplay.SphereRadius(s.Q2);
            var c1 = ToLocal(r.Charge1.Position.X, rad1);
            var c2 = ToLocal(r.Charge2.Position.X, rad2);
            Charge1 = Sphere("Charge1", c1, rad1, ChargeColor(s.Q1));
            Charge2 = Sphere("Charge2", c2, rad2, ChargeColor(s.Q2));
            Label("Label1", "q1  " + CoulombTexts.NanoCoulomb(s.Q1), c1 + new Vector3(0f, rad1 + 0.07f, 0f), 0.05f);
            Label("Label2", "q2  " + CoulombTexts.NanoCoulomb(s.Q2), c2 + new Vector3(0f, rad2 + 0.07f, 0f), 0.05f);

            // 距離の線と r（盤の上、手前にずらす）
            var line = new MeshBuilder();
            var z = -0.12f;
            line.Box(new Vector3((c1.x + c2.x) / 2f, 0.004f, z), new Vector3(Mathf.Abs(c2.x - c1.x), 0.004f, 0.006f));
            line.Box(new Vector3(c1.x, 0.004f, z), new Vector3(0.006f, 0.004f, 0.04f));
            line.Box(new Vector3(c2.x, 0.004f, z), new Vector3(0.006f, 0.004f, 0.04f));
            Add(Palette.CreateMeshObject("Distance", line.Build("CoulombDistance"), LabelColor, transform));
            Label("DistanceLabel", "r = " + CoulombTexts.Centimeter(s.R), new Vector3((c1.x + c2.x) / 2f, 0.03f, z - 0.05f), 0.045f);

            if (!options.ShowArrows || r.Magnitude == 0) return;
            var len = (float)CoulombDisplay.ForceScale.Length(r.Magnitude);
            ArrowLength1 = len;
            ArrowLength2 = len;
            var dir1 = Mathf.Sign((float)r.ForceOn1.X);
            var dir2 = Mathf.Sign((float)r.ForceOn2.X);
            Arrow("Force1", c1 + new Vector3(dir1 * rad1, 0f, 0f), dir1, len);
            Arrow("Force2", c2 + new Vector3(dir2 * rad2, 0f, 0f), dir2, len);
            if (options.ShowForceLabels)
            {
                var f = CoulombTexts.Force(r.Magnitude);
                Label("ForceLabel1", f, c1 + new Vector3(dir1 * (rad1 + len / 2f), 0.07f, 0f), 0.04f);
                Label("ForceLabel2", f, c2 + new Vector3(dir2 * (rad2 + len / 2f), 0.07f, 0f), 0.04f);
            }
        }

        private Transform Sphere(string name, Vector3 center, float radius, Color color)
        {
            var b = new MeshBuilder();
            b.Sphere(Vector3.zero, radius, 6, 12);
            var go = Palette.CreateMeshObject(name, b.Build(name), color, transform, 0.4f);
            go.transform.localPosition = center;
            Add(go);
            return go.transform;
        }

        /// <summary>水平の矢印（dir：+1 なら +x、−1 なら −x）。軸と先の円すい。</summary>
        private void Arrow(string name, Vector3 start, float dir, float length)
        {
            var head = Mathf.Min(0.06f, length * 0.45f);
            var b = new MeshBuilder();
            b.Prism(Vector3.zero, 0.008f, 0.008f, length - head, 8);
            b.Prism(new Vector3(0f, length - head, 0f), 0.022f, 0f, head, 8);
            var go = Palette.CreateMeshObject(name, b.Build(name), ArrowColor, transform, 0.8f);
            go.transform.localPosition = start;
            go.transform.localRotation = Quaternion.Euler(0f, 0f, dir > 0 ? -90f : 90f); // 上向き（+y）の矢印を横に倒す
            Add(go);
            ArrowCount++;
        }

        private void Label(string name, string text, Vector3 position, float size)
        {
            var t = Fonts.CreateWorldText(name, text, transform, position, size, LabelColor);
            Add(t.gameObject);
        }

        private void Add(GameObject go) => parts.Add(go);
    }
}
