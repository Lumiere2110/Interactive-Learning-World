using ILW.ExperimentUI;
using ILW.Models.Physics;
using ILW.Models.Physics.Display;
using ILW.PhysicsBoard;
using ILW.Visualization.LowPoly;
using UnityEngine;

namespace ILW.LessonViews.Physics.Magnetism
{
    /// <summary>磁場・力・電磁誘導・電磁波の図に共通の部品と色。物理の向き（x = 右、y = 奥、z = 上）を 3D の向きに直すのはここだけ。</summary>
    public abstract class MagnetismView : LabView
    {
        public static readonly Color Copper = new Color(0.80f, 0.45f, 0.20f);
        public static readonly Color CurrentColor = new Color(1f, 0.60f, 0.10f);
        public static readonly Color MagnetColor = BoardStage.PointColor;
        public static readonly Color VelocityColor = new Color(0.22f, 0.53f, 0.90f);
        public static readonly Color BrakeColor = new Color(0.90f, 0.25f, 0.22f);

        /// <summary>矢印の長さ（磁束密度：10 mT で最大、0.1 μT で最小）。</summary>
        protected static readonly LogArrowScale FieldScale = new LogArrowScale(1e-2, 5, 0.05, 0.30);

        public BoardStage Stage { get; private set; }

        protected override void CreateStage(Transform stage) => Stage = BoardStage.Create(stage, GetType().Name + "Stage");
        protected override void ClearStage() => Stage.Clear();

        protected static Vector3 Dir(Vec3 v)
        {
            var n = v.Normalized;
            return new Vector3((float)n.X, (float)n.Z, (float)n.Y);
        }

        /// <summary>物理の位置（m）→ 図の位置。</summary>
        protected static Vector3 At(Vec3 p, float scale, float height) => new Vector3((float)p.X * scale, height + (float)p.Z * scale, (float)p.Y * scale);

        protected void Ball(string name, Vector3 at, float radius, Color color)
        {
            var b = new MeshBuilder();
            b.Sphere(Vector3.zero, radius, 6, 12);
            Stage.Part(name, b, color, 0.6f).localPosition = at;
        }

        /// <summary>輪に沿った矢印（軸のまわりに右ねじの向きが正）。</summary>
        protected void RingArrows(string name, Vector3 center, Vector3 axis, float radius, bool positive, Color color, int count, float length, float thickness)
        {
            var turn = Quaternion.FromToRotation(Vector3.up, axis.normalized);
            for (var i = 0; i < count; i++)
            {
                var t = 2f * Mathf.PI * (i + 0.5f) / count;
                // 上から見て（x = 右、z = 奥）反時計回りが、上向きの軸の右ねじ
                var pos = turn * new Vector3(Mathf.Cos(t), 0f, Mathf.Sin(t)) * radius;
                var dir = turn * new Vector3(-Mathf.Sin(t), 0f, Mathf.Cos(t)) * (positive ? 1f : -1f);
                Stage.Arrow3D(name + "_" + i, center + pos - dir * (length / 2f), dir, length, color, thickness);
            }
        }

        /// <summary>盤に寝かせた文字。長い説明も入るように、1 階・2 階の印の文字より小さくする。</summary>
        protected void Text(string name, string text, float x, float z)
        {
            Stage.LabelAt(name, text, new Vector3(x, 0.014f, z)); // 遠いスマホの画面でも盤に埋もれない高さ
            Stage.Find(name).localScale *= 0.72f;
        }

        /// <summary>手前の 1 行目：いまの設定。</summary>
        protected void Setting(string text) => Text("SettingLabel", text, 0f, -0.34f);
        /// <summary>手前の 2 行目：実験で分かる値。</summary>
        protected void Answer(string text) => Text("AnswerLabel", text, 0f, -0.42f);

        public override void Dispose()
        {
            if (Stage != null) Object.Destroy(Stage.gameObject);
            Stage = null;
        }
    }
}
