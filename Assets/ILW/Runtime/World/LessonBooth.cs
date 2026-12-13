using System;
using ILW.Learning.Core;
using ILW.Player;
using ILW.Visualization.LowPoly;
using ILW.Visualization.Text;
using UnityEngine;

namespace ILW.World
{
    /// <summary>
    /// 教材ブース。持っているのは教材IDと表示名だけで、教材の中身は知らない（設計書 §1.2）。
    /// 台座の上でホログラムの結晶が回り、プレイヤーが近づくと光が強くなる。
    /// 調べられたら <see cref="Opened"/> で教材IDを知らせる（開くのは Game Core）。
    /// </summary>
    public sealed class LessonBooth : MonoBehaviour
    {
        private const float SpinSpeed = 40f;          // 度/秒
        private const float BobAmplitude = 0.08f;
        private const float BobFrequency = 1.3f;

        private Transform crystal;
        private Light glow;
        private float baseGlow;
        private float focusBlend;
        private bool focused;
        private float time;
        private GameObject titleObject;

        public LessonId LessonId { get; private set; }
        public string Title { get; private set; }
        public Interactable Interactable { get; private set; }
        public bool IsFocused => focused;

        /// <summary>このブースの教材を開く操作があった。</summary>
        public event Action<LessonBooth> Opened;

        public static LessonBooth Build(Transform parent, LessonId id, string title, Vector3 position, Color color)
        {
            var go = new GameObject("Booth_" + id.Value);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            var booth = go.AddComponent<LessonBooth>();
            booth.Construct(id, title, color);
            return booth;
        }

        private void Construct(LessonId id, string title, Color color)
        {
            LessonId = id;
            Title = title;

            // 台座（八角の段2つ）と光る縁
            var pedestal = new MeshBuilder();
            pedestal.Prism(Vector3.zero, 0.85f, 0.75f, 0.25f, 8, Mathf.PI / 8f);
            pedestal.Prism(new Vector3(0, 0.25f, 0), 0.55f, 0.45f, 0.75f, 8, Mathf.PI / 8f);
            Palette.CreateMeshObject("Pedestal", pedestal.Build("Pedestal"), Palette.Metal, transform);
            var rim = new MeshBuilder();
            rim.Prism(new Vector3(0, 1.0f, 0), 0.47f, 0.5f, 0.05f, 8, Mathf.PI / 8f);
            Palette.CreateMeshObject("Rim", rim.Build("Rim"), color, transform, 1.5f);

            var col = gameObject.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0, 0.55f, 0);
            col.height = 1.1f;
            col.radius = 0.8f;

            // ホログラムの結晶
            crystal = new GameObject("Crystal").transform;
            crystal.SetParent(transform, false);
            crystal.localPosition = new Vector3(0, 1.65f, 0);
            var gem = new MeshBuilder();
            gem.Gem(Vector3.zero, 0.28f, 0.75f);
            Palette.CreateMeshObject("Gem", gem.Build("Gem"), color, crystal, 2.2f);

            glow = new GameObject("Glow").AddComponent<Light>();
            glow.transform.SetParent(transform, false);
            glow.transform.localPosition = new Vector3(0, 1.6f, 0);
            glow.type = LightType.Point;
            glow.color = color;
            glow.range = 4f;
            baseGlow = 0.8f;
            glow.intensity = baseGlow;
            glow.shadows = LightShadows.None;

            // 名前（入口側＝-z から読める向き）
            titleObject = Fonts.CreateWorldText("Title", title, transform, new Vector3(0, 2.45f, 0), 0.045f, Palette.Trim).gameObject;

            Interactable = gameObject.AddComponent<Interactable>();
            Interactable.Prompt = "「" + title + "」を開く";
            Interactable.Range = 2.6f;
            Interactable.Interacted += () => Opened?.Invoke(this);
            Interactable.FocusChanged += f => focused = f;
        }

        /// <summary>このブースの上に教材の 3D 表示が出ている間は、名前と結晶を隠す（表示と重ならないように）。</summary>
        public bool IsPresenting { get; private set; }

        public void SetPresenting(bool presenting)
        {
            IsPresenting = presenting;
            titleObject.SetActive(!presenting);
            crystal.gameObject.SetActive(!presenting);
        }

        /// <summary>教材の 3D 表示を置く位置（ブースの上の空間、ワールド座標）。</summary>
        public Vector3 StagePosition => transform.position + new Vector3(0f, 3.3f, 0f);

        private void Update() => Animate(Time.deltaTime);

        /// <summary>結晶の回転・上下と、注目されたときの光（テストから時間を進められるよう公開）。</summary>
        public void Animate(float dt)
        {
            time += dt;
            focusBlend = Mathf.MoveTowards(focusBlend, focused ? 1f : 0f, dt * 4f);
            crystal.localRotation = Quaternion.Euler(0f, time * SpinSpeed * (1f + focusBlend), 0f);
            crystal.localPosition = new Vector3(0f, 1.65f + Mathf.Sin(time * Mathf.PI * 2f * BobFrequency / 2f) * BobAmplitude, 0f);
            crystal.localScale = Vector3.one * (1f + 0.15f * focusBlend);
            glow.intensity = baseGlow * (1f + 1.5f * focusBlend);
        }
    }
}
