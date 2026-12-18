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

        /// <summary>キャンパスの部屋（LAB の研究室のドアでは null）。</summary>
        public CampusRoom Room { get; private set; }
        /// <summary>ドアの先の名前（「〇〇室」「ソート研究室」など）。</summary>
        public string Label { get; private set; }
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
        public static CampusDoor Build(Transform parent, CampusRoom room, Vector3 position, Color accent) =>
            Build(parent, room.Name, room.StageYaw, position, accent, room);

        /// <summary>名前と向き（部屋へ入る向き、度）を直接渡す形（LAB の研究室など）。</summary>
        public static CampusDoor Build(Transform parent, string label, float intoYaw, Vector3 position, Color accent, CampusRoom room = null)
        {
            var go = new GameObject("Door_" + label);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            // ローカルの +z が部屋の中（into）
            go.transform.localRotation = Quaternion.Euler(0f, intoYaw, 0f);
            var door = go.AddComponent<CampusDoor>();
            door.Construct(label, room, accent);
            return door;
        }

        private void Construct(string label, CampusRoom room, Color accent)
        {
            Room = room;
            Label = label;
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
            Interactable.Prompt = "ドアを開ける（" + label + "）";
            Interactable.Range = 2.2f;
            Interactable.Interacted += Toggle;
            panelWidth = w;
        }

        private float panelWidth;

        /// <summary>閉め終わった（板が止まった）。</summary>
        public bool IsFullyClosed => !IsOpen && angle <= 0f;

        /// <summary>ドアが閉められた。</summary>
        public event Action<CampusDoor> Closed;
        /// <summary>閉めようとしたが、板が動く範囲に人がいたので閉めなかった。</summary>
        public event Action<CampusDoor> CloseBlocked;

        /// <summary>調べたとき：閉まっていれば開け、開いていれば閉める。</summary>
        public void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        public void Open()
        {
            if (IsOpen) return;
            IsOpen = true;
            UpdatePrompt();
            Opened?.Invoke(this);
        }

        /// <summary>
        /// 閉める。板が回る範囲（部屋の内側の 1/4 円を囲む箱）に人（CharacterController）がいれば閉めず、
        /// CloseBlocked で知らせる（板が人を通り抜けたり、人を閉じ込めたりしないように）。
        /// </summary>
        public bool Close()
        {
            if (!IsOpen) return true;
            if (SwingBlocked())
            {
                CloseBlocked?.Invoke(this);
                return false;
            }
            IsOpen = false;
            UpdatePrompt();
            Closed?.Invoke(this);
            return true;
        }

        private void UpdatePrompt() => Interactable.Prompt = (IsOpen ? "ドアを閉める（" : "ドアを開ける（") + Label + "）";

        /// <summary>板が回る範囲に人がいるか。</summary>
        public bool SwingBlocked()
        {
            var center = transform.TransformPoint(new Vector3(0f, PanelHeight / 2f, panelWidth / 2f + 0.05f));
            var half = new Vector3(panelWidth / 2f + 0.1f, PanelHeight / 2f - 0.1f, panelWidth / 2f + 0.1f);
            foreach (var c in Physics.OverlapBox(center, half, transform.rotation, ~0, QueryTriggerInteraction.Ignore))
                if (c is CharacterController) return true;
            return false;
        }

        private void Update() => Animate(Time.deltaTime);

        /// <summary>板を回す（開ける・閉める。テストから時間を進められるよう公開）。</summary>
        public void Animate(float dt)
        {
            var goal = IsOpen ? OpenAngle : 0f;
            if (Mathf.Approximately(angle, goal)) return;
            angle = Mathf.MoveTowards(angle, goal, dt * OpenAngle / OpenSeconds);
            var k = angle / OpenAngle;
            // 開くときも閉めるときも、止まる手前でゆっくりにする
            var eased = IsOpen ? 1f - (1f - k) * (1f - k) : k * k;
            hinge.localRotation = Quaternion.Euler(0f, sign * OpenAngle * eased, 0f);
        }
    }
}
