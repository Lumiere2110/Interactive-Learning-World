using System;
using ILW.Campus;
using ILW.Player;
using ILW.Visualization.LowPoly;
using UnityEngine;

namespace ILW.World
{
    /// <summary>
    /// 部屋のドア。調べると部屋の内側へ開く（開いたまま）。開くまでは当たり判定で通れない。
    /// 板は蝶番（ちょうつがい）を軸に回り、当たり判定も一緒に回る。
    /// </summary>
    public sealed class CampusDoor : MonoBehaviour
    {
        public const float OpenAngle = 100f;
        public const float OpenSeconds = 0.6f;
        public const float PanelHeight = 2.25f;

        private Transform hinge;
        private float angle;
        private float sign;

        public CampusRoom Room { get; private set; }
        public Interactable Interactable { get; private set; }
        public bool IsOpen { get; private set; }
        /// <summary>開き終わった（板が止まった）。</summary>
        public bool IsFullyOpen => IsOpen && Mathf.Approximately(angle, OpenAngle);

        /// <summary>ドアが開けられた（音を鳴らすなど）。</summary>
        public event Action<CampusDoor> Opened;

        /// <summary>
        /// ドアを作る。position はドアの中心（壁の上）、into は部屋へ入る向き。
        /// 板の幅は <see cref="CampusLayout.DoorWidth"/> より少し狭い。
        /// </summary>
        public static CampusDoor Build(Transform parent, CampusRoom room, Vector3 position, Color accent)
        {
            var go = new GameObject("Door_" + room.Name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            // ローカルの +z が部屋の中（into）
            go.transform.localRotation = Quaternion.Euler(0f, room.StageYaw, 0f);
            var door = go.AddComponent<CampusDoor>();
            door.Construct(room, accent);
            return door;
        }

        private void Construct(CampusRoom room, Color accent)
        {
            Room = room;
            var w = CampusLayout.DoorWidth - 0.1f;
            // 枠（壁の穴の縁）
            var frame = new MeshBuilder();
            frame.Box(new Vector3(-CampusLayout.DoorWidth / 2f - 0.05f, 1.2f, 0f), new Vector3(0.1f, 2.4f, 0.36f));
            frame.Box(new Vector3(CampusLayout.DoorWidth / 2f + 0.05f, 1.2f, 0f), new Vector3(0.1f, 2.4f, 0.36f));
            frame.Box(new Vector3(0f, 2.42f, 0f), new Vector3(CampusLayout.DoorWidth + 0.2f, 0.1f, 0.36f));
            Palette.CreateMeshObject("Frame", frame.Build("DoorFrame"), Palette.Trim, transform);

            // 蝶番は左端（廊下から見て）。板は右へ伸びる
            hinge = new GameObject("Hinge").transform;
            hinge.SetParent(transform, false);
            hinge.localPosition = new Vector3(-w / 2f, 0f, 0.05f);
            var panel = new MeshBuilder();
            panel.Box(new Vector3(w / 2f, PanelHeight / 2f + 0.02f, 0f), new Vector3(w, PanelHeight, 0.06f));
            Palette.CreateMeshObject("Panel", panel.Build("DoorPanel"), PropMeshes.Wood, hinge);
            var window = new MeshBuilder();
            window.Box(new Vector3(w / 2f, 1.65f, 0f), new Vector3(0.4f, 0.55f, 0.07f));
            Palette.CreateMeshObject("Window", window.Build("DoorWindow"), new Color(0.65f, 0.80f, 0.92f), hinge, 0.2f);
            var handle = new MeshBuilder();
            handle.Box(new Vector3(w - 0.12f, 1.0f, -0.06f), new Vector3(0.14f, 0.03f, 0.04f));
            handle.Box(new Vector3(w - 0.12f, 1.0f, 0.06f), new Vector3(0.14f, 0.03f, 0.04f));
            Palette.CreateMeshObject("Handle", handle.Build("DoorHandle"), Palette.Metal, hinge);
            var stripe = new MeshBuilder();
            stripe.Box(new Vector3(w / 2f, 2.05f, -0.035f), new Vector3(w, 0.06f, 0.01f));
            Palette.CreateMeshObject("Stripe", stripe.Build("DoorStripe"), accent, hinge, 0.8f);
            var col = hinge.gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(w / 2f, PanelHeight / 2f, 0f);
            col.size = new Vector3(w, PanelHeight, 0.08f);

            // 部屋の内側へ開く（+z 側へ回る）
            sign = -1f;

            // 調べる点はドアの廊下側
            var focus = new GameObject("Focus");
            focus.transform.SetParent(transform, false);
            focus.transform.localPosition = new Vector3(0f, 0f, -0.3f);
            Interactable = focus.AddComponent<Interactable>();
            Interactable.Prompt = "ドアを開ける（" + room.Name + "）";
            Interactable.Range = 2.2f;
            Interactable.Interacted += Open;
        }

        public void Open()
        {
            if (IsOpen) return;
            IsOpen = true;
            Interactable.enabled = false; // 開いたら調べる対象から外す
            Opened?.Invoke(this);
        }

        private void Update() => Animate(Time.deltaTime);

        /// <summary>板を回す（テストから時間を進められるよう公開）。</summary>
        public void Animate(float dt)
        {
            if (!IsOpen || angle >= OpenAngle) return;
            angle = Mathf.Min(OpenAngle, angle + dt * OpenAngle / OpenSeconds);
            var k = angle / OpenAngle;
            var eased = 1f - (1f - k) * (1f - k); // 最後はゆっくり
            hinge.localRotation = Quaternion.Euler(0f, sign * OpenAngle * eased, 0f);
        }
    }
}
