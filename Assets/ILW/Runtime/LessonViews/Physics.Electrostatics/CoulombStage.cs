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
        private readonly List<Mesh> meshes = new List<Mesh>();

        /// <summary>今描いている矢印の始まり（ステージのローカル座標、テストで確かめる）。</summary>
        public Vector3 ArrowStart1 { get; private set; }
        public Vector3 ArrowStart2 { get; private set; }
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

        public void Clear()
        {
            foreach (var p in parts) if (p != null) Destroy(p);
            parts.Clear();
            foreach (var m in meshes) if (m != null) Destroy(m);
            meshes.Clear();
            ArrowCount = 0;
            ArrowLength1 = ArrowLength2 = 0f;
        }

        private void OnDestroy() => Clear();

        public void Show(CoulombResult r, CoulombStageOptions options = null)
        {
            options = options ?? new CoulombStageOptions();
            Clear();

            var s = r.Setting;
            var rad1 = (float)CoulombDisplay.SphereRadius(s.Q1);
            var rad2 = (float)CoulombDisplay.SphereRadius(s.Q2);
            var c1 = ToLocal(r.Charge1.Position.X, rad1);
            var c2 = ToLocal(r.Charge2.Position.X, rad2);
            Charge1 = Sphere("Charge1", c1, rad1, ChargeColor(s.Q1));
            Charge2 = Sphere("Charge2", c2, rad2, ChargeColor(s.Q2));
            // 名前は球の奥（力の値は手前に出す。間が狭いときに重ならないよう、q1 は左寄せの右端、q2 は右寄せの左端を球に合わせる）
            Label("Label1", "q1 " + CoulombTexts.NanoCoulomb(s.Q1), c1 + new Vector3(0.01f, 0.01f, 0.10f), LabelSize, TMPro.TextAlignmentOptions.Right);
            Label("Label2", "q2 " + CoulombTexts.NanoCoulomb(s.Q2), c2 + new Vector3(-0.01f, 0.01f, 0.10f), LabelSize, TMPro.TextAlignmentOptions.Left);

            // 距離の線と r（盤の上、手前にずらす）
            var line = new MeshBuilder();
            var z = -0.14f;
            line.Box(new Vector3((c1.x + c2.x) / 2f, 0.004f, z), new Vector3(Mathf.Abs(c2.x - c1.x), 0.004f, 0.006f));
            line.Box(new Vector3(c1.x, 0.004f, z), new Vector3(0.006f, 0.004f, 0.04f));
            line.Box(new Vector3(c2.x, 0.004f, z), new Vector3(0.006f, 0.004f, 0.04f));
            var distMesh = line.Build("CoulombDistance");
            AddMesh(Palette.CreateMeshObject("Distance", distMesh, LabelColor, transform), distMesh);
            Label("DistanceLabel", "r = " + CoulombTexts.Centimeter(s.R), new Vector3((c1.x + c2.x) / 2f, 0.012f, z - 0.045f), LabelSize);

            if (!options.ShowArrows || r.Magnitude == 0) return;
            var len = (float)CoulombDisplay.ForceScale.Length(r.Magnitude);
            ArrowLength1 = len;
            ArrowLength2 = len;
            var dir1 = Mathf.Sign((float)r.ForceOn1.X);
            var dir2 = Mathf.Sign((float)r.ForceOn2.X);
            // 矢印はいつも 2 つの電荷の外側に描く（間に描くと、長い矢印が相手の電荷を突き抜けて見える）。
            // しりぞけ合う：電荷から外へ出る矢印。引き合う：外から電荷を指す矢印（先が電荷に触れる）。向きはどちらも力の向き
            var out1 = -1f; // q1 の外側は −x
            var out2 = 1f;
            var start1 = dir1 == out1 ? c1 + new Vector3(dir1 * rad1, 0f, 0f) : c1 + new Vector3(out1 * (rad1 + len), 0f, 0f);
            var start2 = dir2 == out2 ? c2 + new Vector3(dir2 * rad2, 0f, 0f) : c2 + new Vector3(out2 * (rad2 + len), 0f, 0f);
            Arrow("Force1", start1, dir1, len);
            Arrow("Force2", start2, dir2, len);
            ArrowStart1 = start1;
            ArrowStart2 = start2;
            if (options.ShowForceLabels)
            {
                var f = CoulombTexts.Force(r.Magnitude);
                Label("ForceLabel1", f, new Vector3(c1.x + out1 * (rad1 + len / 2f), 0.01f, -0.06f), LabelSize);
                Label("ForceLabel2", f, new Vector3(c2.x + out2 * (rad2 + len / 2f), 0.01f, -0.06f), LabelSize);
            }
        }

        private Transform Sphere(string name, Vector3 center, float radius, Color color)
        {
            var b = new MeshBuilder();
            b.Sphere(Vector3.zero, radius, 6, 12);
            var mesh = b.Build(name);
            var go = Palette.CreateMeshObject(name, mesh, color, transform, 0.4f);
            go.transform.localPosition = center;
            AddMesh(go, mesh);
            return go.transform;
        }

        /// <summary>水平の矢印（dir：+1 なら +x、−1 なら −x）。軸と先の円すい。</summary>
        private void Arrow(string name, Vector3 start, float dir, float length)
        {
            var head = Mathf.Min(0.06f, length * 0.45f);
            var b = new MeshBuilder();
            b.Prism(Vector3.zero, 0.008f, 0.008f, length - head, 8);
            b.Prism(new Vector3(0f, length - head, 0f), 0.022f, 0f, head, 8);
            var mesh = b.Build(name);
            var go = Palette.CreateMeshObject(name, mesh, ArrowColor, transform, 0.8f);
            go.transform.localPosition = start;
            go.transform.localRotation = Quaternion.Euler(0f, 0f, dir > 0 ? -90f : 90f); // 上向き（+y）の矢印を横に倒す
            AddMesh(go, mesh);
            ArrowCount++;
        }

        /// <summary>3D の文字の大きさ（盤に寝かせて置く。字の高さは 3D で約 5 cm＝盤の 2.5 cm）。</summary>
        public const float LabelSize = 0.012f;

        /// <summary>文字を盤に寝かせる向き（読める面が上、字の上が奥）。立てると盤にめり込んで下半分が隠れる。</summary>
        public static readonly Quaternion FlatOnBoard = Quaternion.Euler(90f, 0f, 0f);

        private void Label(string name, string text, Vector3 position, float size, TMPro.TextAlignmentOptions align = TMPro.TextAlignmentOptions.Center)
        {
            var t = Fonts.CreateWorldText(name, text, transform, new Vector3(position.x, 0.004f, position.z), size, LabelColor, align);
            t.transform.localRotation = FlatOnBoard;
            if (align != TMPro.TextAlignmentOptions.Center)
            {
                // 寄せた側の端を position に合わせる
                t.rectTransform.pivot = new Vector2(align == TMPro.TextAlignmentOptions.Right ? 1f : 0f, 0.5f);
                t.rectTransform.localPosition = new Vector3(position.x, 0.004f, position.z);
            }
            Add(t.gameObject);
        }

        private void Add(GameObject go) => parts.Add(go);

        private void AddMesh(GameObject go, Mesh mesh)
        {
            parts.Add(go);
            meshes.Add(mesh);
        }
    }
}
