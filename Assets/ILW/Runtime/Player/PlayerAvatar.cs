using ILW.Visualization.LowPoly;
using UnityEngine;

namespace ILW.Player
{
    /// <summary>
    /// 自作のロープリ人型モデル（白衣の研究員）。関節ごとに空の GameObject（ピボット）を置き、
    /// その下に部位のメッシュをぶら下げる。アニメーションはピボットを回して作る（<see cref="PlayerAnimator"/>）。
    /// 身長は約 1.75m、足元が原点、顔は +z（transform.forward）を向く。
    /// </summary>
    public sealed class PlayerAvatar : MonoBehaviour
    {
        public Transform Hips { get; private set; }
        public Transform Torso { get; private set; }
        public Transform Head { get; private set; }
        public Transform LeftShoulder { get; private set; }
        public Transform RightShoulder { get; private set; }
        public Transform LeftElbow { get; private set; }
        public Transform RightElbow { get; private set; }
        public Transform LeftHip { get; private set; }
        public Transform RightHip { get; private set; }
        public Transform LeftKnee { get; private set; }
        public Transform RightKnee { get; private set; }

        private Renderer[] headRenderers;

        public static PlayerAvatar Build(Transform parent)
        {
            var root = new GameObject("Avatar");
            root.transform.SetParent(parent, false);
            var avatar = root.AddComponent<PlayerAvatar>();
            avatar.Construct();
            return avatar;
        }

        private void Construct()
        {
            Hips = Pivot("Hips", transform, new Vector3(0f, 0.92f, 0f));
            Part("Pelvis", Hips, Palette.Pants, b => b.Box(new Vector3(0, 0.02f, 0), new Vector3(0.34f, 0.16f, 0.2f)));

            Torso = Pivot("Torso", Hips, new Vector3(0f, 0.08f, 0f));
            Part("Shirt", Torso, Palette.Shirt, b => b.Box(new Vector3(0, 0.26f, 0), new Vector3(0.36f, 0.5f, 0.21f), 0.92f));
            // 白衣：前が開いた形を左右2枚の板で表す
            Part("CoatL", Torso, Palette.Coat, b => b.Box(new Vector3(-0.12f, 0.16f, 0), new Vector3(0.15f, 0.72f, 0.25f), 1.05f));
            Part("CoatR", Torso, Palette.Coat, b => b.Box(new Vector3(0.12f, 0.16f, 0), new Vector3(0.15f, 0.72f, 0.25f), 1.05f));
            Part("CoatBack", Torso, Palette.Coat, b => b.Box(new Vector3(0, 0.16f, -0.1f), new Vector3(0.39f, 0.72f, 0.05f)));
            var neck = Part("Neck", Torso, Palette.Skin, b => b.Prism(new Vector3(0, 0.5f, 0), 0.06f, 0.06f, 0.08f, 6));

            Head = Pivot("Head", Torso, new Vector3(0f, 0.58f, 0f));
            var face = Part("Face", Head, Palette.Skin, b => b.Box(new Vector3(0, 0.12f, 0), new Vector3(0.22f, 0.25f, 0.23f), 0.9f));
            var hair = Part("Hair", Head, Palette.Hair, b =>
            {
                b.Box(new Vector3(0, 0.25f, -0.01f), new Vector3(0.24f, 0.07f, 0.25f), 0.85f);
                b.Box(new Vector3(0, 0.15f, -0.11f), new Vector3(0.24f, 0.2f, 0.05f));
            });
            // 眼鏡（研究員らしさ）
            var glasses = Part("Glasses", Head, Palette.Trim, b =>
            {
                b.Box(new Vector3(-0.055f, 0.13f, 0.12f), new Vector3(0.07f, 0.045f, 0.01f));
                b.Box(new Vector3(0.055f, 0.13f, 0.12f), new Vector3(0.07f, 0.045f, 0.01f));
                b.Box(new Vector3(0, 0.14f, 0.12f), new Vector3(0.04f, 0.01f, 0.01f));
            });
            headRenderers = new[] { neck.GetComponent<Renderer>(), face.GetComponent<Renderer>(), hair.GetComponent<Renderer>(), glasses.GetComponent<Renderer>() };

            LeftShoulder = Arm("L", -1f, out var le);
            RightShoulder = Arm("R", 1f, out var re);
            LeftElbow = le;
            RightElbow = re;

            LeftHip = Leg("L", -1f, out var lk);
            RightHip = Leg("R", 1f, out var rk);
            LeftKnee = lk;
            RightKnee = rk;
        }

        private Transform Arm(string side, float sign, out Transform elbow)
        {
            var shoulder = Pivot("Shoulder" + side, Torso, new Vector3(0.23f * sign, 0.46f, 0f));
            Part("UpperArm" + side, shoulder, Palette.Coat, b => b.Box(new Vector3(0, -0.14f, 0), new Vector3(0.11f, 0.3f, 0.11f), 0.9f));
            elbow = Pivot("Elbow" + side, shoulder, new Vector3(0f, -0.29f, 0f));
            Part("Forearm" + side, elbow, Palette.Coat, b => b.Box(new Vector3(0, -0.12f, 0), new Vector3(0.1f, 0.26f, 0.1f), 0.9f));
            Part("Hand" + side, elbow, Palette.Skin, b => b.Box(new Vector3(0, -0.29f, 0), new Vector3(0.08f, 0.09f, 0.06f)));
            return shoulder;
        }

        private Transform Leg(string side, float sign, out Transform knee)
        {
            var hip = Pivot("Hip" + side, Hips, new Vector3(0.1f * sign, -0.04f, 0f));
            Part("Thigh" + side, hip, Palette.Pants, b => b.Box(new Vector3(0, -0.2f, 0), new Vector3(0.14f, 0.42f, 0.15f), 0.85f));
            knee = Pivot("Knee" + side, hip, new Vector3(0f, -0.42f, 0f));
            Part("Shin" + side, knee, Palette.Pants, b => b.Box(new Vector3(0, -0.2f, 0), new Vector3(0.12f, 0.4f, 0.13f), 0.9f));
            Part("Shoe" + side, knee, Palette.Shoes, b => b.Box(new Vector3(0, -0.42f, 0.04f), new Vector3(0.13f, 0.08f, 0.24f)));
            return hip;
        }

        /// <summary>一人称のとき自分の頭が視界をふさがないよう隠す。</summary>
        public void SetHeadVisible(bool visible)
        {
            foreach (var r in headRenderers) r.enabled = visible;
        }

        private static Transform Pivot(string name, Transform parent, Vector3 localPosition)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = localPosition;
            return t;
        }

        private static GameObject Part(string name, Transform parent, Color color, System.Action<MeshBuilder> shape)
        {
            var b = new MeshBuilder();
            shape(b);
            return Palette.CreateMeshObject(name, b.Build(name), color, parent);
        }
    }
}
