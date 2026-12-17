using System;
using System.Collections.Generic;
using ILW.Campus;
using ILW.Player;
using ILW.Visualization.LowPoly;
using UnityEngine;

namespace ILW.World
{
    /// <summary>
    /// 部屋の端末（教卓の上の画面）。調べると、この部屋の教材を選ぶ画面を出すよう知らせる（出すのは Game Core）。
    /// 端末の上でホログラムの結晶が回り、教材を開いている間は隠れる。
    /// </summary>
    public sealed class RoomTerminal : MonoBehaviour
    {
        private const float SpinSpeed = 40f;
        /// <summary>教材の 3D 表示の中心の高さ（端末の位置から）。</summary>
        public const float StageHeight = 3.3f;

        private Transform crystal;
        private Light glow;
        private bool focused;
        private float focusBlend;
        private float time;
        private readonly List<Renderer> roof = new List<Renderer>();

        /// <summary>キャンパスの部屋（LAB の研究室の端末では null）。</summary>
        public CampusRoom Room { get; private set; }
        /// <summary>LAB の研究室の ID（キャンパスの端末では null）。</summary>
        public string LabRoomId { get; private set; }
        public string Label { get; private set; }
        private float yaw;
        public Interactable Interactable { get; private set; }
        public bool IsFocused => focused;
        public bool IsPresenting { get; private set; }

        /// <summary>この端末が調べられた。</summary>
        public event Action<RoomTerminal> Used;

        /// <summary>教材の 3D 表示を置く位置（端末の上の空間、ワールド座標）。</summary>
        public Vector3 StagePosition => transform.position + Vector3.up * StageHeight;
        /// <summary>3D 表示を見る向き（部屋の奥＝黒板の方）。</summary>
        public float StageYaw => yaw;

        public static RoomTerminal Build(Transform parent, CampusRoom room, Vector3 position, Color accent) =>
            Build(parent, room.Name, room.StageYaw, position, accent, "教材を選ぶ（" + room.Name + "）", room, null);

        /// <summary>名前・向き・案内の文を直接渡す形（LAB の研究室の端末など）。</summary>
        public static RoomTerminal Build(Transform parent, string label, float stageYaw, Vector3 position, Color accent, string prompt,
            CampusRoom room, string labRoomId)
        {
            var go = new GameObject("Terminal_" + label);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(0f, stageYaw, 0f);
            var t = go.AddComponent<RoomTerminal>();
            t.Room = room;
            t.LabRoomId = labRoomId;
            t.Label = label;
            t.yaw = stageYaw;
            t.Construct(prompt, accent);
            return t;
        }

        private void Construct(string prompt, Color accent)
        {
            // 教卓：台と、手前（-z、人が立つ側）へ傾いた画面
            var desk = new MeshBuilder();
            desk.Box(new Vector3(0f, 0.5f, 0f), new Vector3(1.2f, 1.0f, 0.6f));
            desk.Box(new Vector3(0f, 1.02f, 0f), new Vector3(1.3f, 0.05f, 0.7f));
            Palette.CreateMeshObject("Lectern", desk.Build("TerminalDesk"), Palette.Trim, transform);
            var rim = new MeshBuilder();
            rim.Box(new Vector3(0f, 0.95f, -0.31f), new Vector3(1.2f, 0.04f, 0.01f));
            Palette.CreateMeshObject("Rim", rim.Build("TerminalRim"), accent, transform, 1.5f);
            var screenRoot = new GameObject("Screen").transform;
            screenRoot.SetParent(transform, false);
            screenRoot.localPosition = new Vector3(0f, 1.25f, 0.05f);
            screenRoot.localRotation = Quaternion.Euler(-35f, 0f, 0f);
            var frame = new MeshBuilder();
            frame.Box(Vector3.zero, new Vector3(0.9f, 0.55f, 0.05f));
            Palette.CreateMeshObject("Frame", frame.Build("TerminalFrame"), Palette.Metal, screenRoot);
            var screen = new MeshBuilder();
            screen.Box(new Vector3(0f, 0f, -0.03f), new Vector3(0.82f, 0.47f, 0.01f));
            Palette.CreateMeshObject("Glass", screen.Build("TerminalGlass"), Color.Lerp(new Color(0.08f, 0.12f, 0.18f), accent, 0.5f), screenRoot, 1.2f);

            var col = gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.6f, 0f);
            col.size = new Vector3(1.3f, 1.2f, 0.7f);

            crystal = new GameObject("Crystal").transform;
            crystal.SetParent(transform, false);
            crystal.localPosition = new Vector3(0f, 2.0f, 0f);
            var gem = new MeshBuilder();
            gem.Gem(Vector3.zero, 0.25f, 0.65f);
            Palette.CreateMeshObject("Gem", gem.Build("Gem"), accent, crystal, 2.2f);

            glow = new GameObject("Glow").AddComponent<Light>();
            glow.transform.SetParent(transform, false);
            glow.transform.localPosition = new Vector3(0f, 1.9f, 0f);
            glow.type = LightType.Point;
            glow.color = accent;
            glow.range = 4f;
            glow.intensity = 0.8f;
            glow.shadows = LightShadows.None;

            // 調べる点は端末の手前
            var focus = new GameObject("Focus");
            focus.transform.SetParent(transform, false);
            focus.transform.localPosition = new Vector3(0f, 0f, -0.5f);
            Interactable = focus.AddComponent<Interactable>();
            Interactable.Prompt = prompt;
            Interactable.Range = 2.4f;
            Interactable.Interacted += () => Used?.Invoke(this);
            Interactable.FocusChanged += f => focused = f;
        }

        /// <summary>部屋の屋根（教材を観察している間は隠し、カメラが天井より上に回っても中が見えるようにする）。</summary>
        public void SetRoof(IEnumerable<Renderer> renderers)
        {
            roof.Clear();
            roof.AddRange(renderers);
        }

        public void SetPresenting(bool presenting)
        {
            IsPresenting = presenting;
            crystal.gameObject.SetActive(!presenting);
            foreach (var r in roof) if (r != null) r.enabled = !presenting;
        }

        private void Update() => Animate(Time.deltaTime);

        public void Animate(float dt)
        {
            time += dt;
            focusBlend = Mathf.MoveTowards(focusBlend, focused ? 1f : 0f, dt * 4f);
            crystal.localRotation = Quaternion.Euler(0f, time * SpinSpeed * (1f + focusBlend), 0f);
            crystal.localPosition = new Vector3(0f, 2.0f + Mathf.Sin(time * Mathf.PI * 1.3f) * 0.08f, 0f);
            crystal.localScale = Vector3.one * (1f + 0.15f * focusBlend);
            glow.intensity = 0.8f * (1f + 1.5f * focusBlend);
        }
    }
}
