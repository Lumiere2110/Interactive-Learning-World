using UnityEngine;

namespace ILW.Camera
{
    public enum ViewMode { FirstPerson, ThirdPerson }

    /// <summary>
    /// 一人称・三人称を切り替えるカメラ。入力装置は知らない（視点の変化量だけを受け取る）。
    /// 三人称では、壁にめり込まないようカメラを手前に寄せる。
    /// </summary>
    [RequireComponent(typeof(UnityEngine.Camera))]
    public sealed class CameraRig : MonoBehaviour
    {
        public const float MinPitch = -70f;
        public const float MaxPitch = 75f;

        [SerializeField] private Transform target;
        [SerializeField] private float eyeHeight = 1.62f;
        /// <summary>一人称の目の位置を体の中心からどれだけ前に出すか（自分の肩や白衣が視界に入らないように）。</summary>
        public const float FirstPersonForward = 0.2f;
        [SerializeField] private float thirdPersonDistance = 3.6f;
        [SerializeField] private float thirdPersonHeight = 1.5f;
        [SerializeField] private float shoulderOffset = 0.45f;
        [SerializeField] private float collisionRadius = 0.25f;

        private float smoothedDistance;

        public ViewMode Mode { get; private set; } = ViewMode.ThirdPerson;
        /// <summary>水平方向の向き（度）。移動の基準にもなる。</summary>
        public float Yaw { get; private set; }
        /// <summary>上下の向き（度、正で下向き）。</summary>
        public float Pitch { get; private set; } = 12f;

        /// <summary>視点モードが変わったとき（例：一人称では自分の頭を隠す）。</summary>
        public event System.Action<ViewMode> ModeChanged;

        public Transform Target
        {
            get => target;
            set { target = value; SnapNow(); }
        }

        public void SetYaw(float yaw) => Yaw = Mathf.Repeat(yaw, 360f);

        /// <summary>視点の変化量（度）。上下は範囲内に収める。</summary>
        public void ApplyLook(Vector2 deltaDegrees)
        {
            Yaw = Mathf.Repeat(Yaw + deltaDegrees.x, 360f);
            Pitch = ClampPitch(Pitch - deltaDegrees.y);
        }

        public static float ClampPitch(float pitch) => Mathf.Clamp(pitch, MinPitch, MaxPitch);

        public void ToggleMode() => SetMode(Mode == ViewMode.FirstPerson ? ViewMode.ThirdPerson : ViewMode.FirstPerson);

        public void SetMode(ViewMode mode)
        {
            if (Mode == mode) return;
            Mode = mode;
            SnapNow();
            ModeChanged?.Invoke(mode);
        }

        /// <summary>水平の前方向（移動の基準）。</summary>
        public Vector3 FlatForward => Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward;

        private void LateUpdate() => UpdatePose(Time.deltaTime, false);

        /// <summary>すぐに目標の位置へ（補間なし）。</summary>
        public void SnapNow() => UpdatePose(0f, true);

        private void UpdatePose(float dt, bool snap)
        {
            if (target == null) return;
            var rotation = Quaternion.Euler(Pitch, Yaw, 0f);
            if (Mode == ViewMode.FirstPerson)
            {
                transform.SetPositionAndRotation(target.position + Vector3.up * eyeHeight + FlatForward * FirstPersonForward, rotation);
                smoothedDistance = thirdPersonDistance;
                return;
            }

            var pivot = target.position + Vector3.up * thirdPersonHeight + (rotation * Vector3.right) * shoulderOffset;
            var back = rotation * Vector3.back;
            var wanted = thirdPersonDistance;
            if (Physics.SphereCast(pivot, collisionRadius, back, out var hit, thirdPersonDistance, ~0, QueryTriggerInteraction.Ignore)
                && !hit.transform.IsChildOf(target))
                wanted = Mathf.Max(0.3f, hit.distance);
            // 壁に近づくときはすぐ寄せ、離れるときはゆっくり戻す
            smoothedDistance = snap || wanted < smoothedDistance ? wanted : Mathf.MoveTowards(smoothedDistance, wanted, dt * 4f);
            transform.SetPositionAndRotation(pivot + back * smoothedDistance, rotation);
        }
    }
}
