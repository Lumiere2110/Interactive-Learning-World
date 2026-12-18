using UnityEngine;

namespace ILW.Player
{
    /// <summary>
    /// キャラクターの移動。入力装置は知らない（「どちらへ進みたいか」を受け取る）。
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerMotor : MonoBehaviour
    {
        public const float WalkSpeed = 3.2f;
        public const float RunSpeed = 6.0f;
        private const float Gravity = -20f;
        private const float TurnSpeed = 720f; // 度/秒
        private const float Acceleration = 18f;
        /// <summary>ジャンプの高さ（m）。速さは √(2gh)。</summary>
        public const float JumpHeight = 1.0f;
        public static float JumpSpeed => Mathf.Sqrt(2f * -Gravity * JumpHeight);

        private CharacterController controller;
        private Vector3 horizontalVelocity;
        private float verticalVelocity;

        /// <summary>水平の速さ（m/s）。アニメーションの歩幅に使う。</summary>
        public float Speed => horizontalVelocity.magnitude;
        public bool IsRunning { get; private set; }
        /// <summary>地面に立っている（直前の移動の結果）。</summary>
        public bool IsGrounded { get; private set; } = true;
        /// <summary>上下の速さ（m/s、上向きが正）。</summary>
        public float VerticalVelocity => verticalVelocity;
        /// <summary>false の間は入力を受け付けない（教材を開いている間など）。</summary>
        public bool InputEnabled { get; set; } = true;

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            controller.height = 1.8f;
            controller.radius = 0.3f;
            controller.center = new Vector3(0f, 0.9f, 0f);
            controller.stepOffset = 0.3f;
            controller.slopeLimit = 45f;
        }

        /// <summary>
        /// 1フレーム分動かす。input は (左右, 前後) で長さ1以下、forward は進む基準の水平方向。
        /// faceForward が true なら移動方向に関係なく forward を向く（一人称）。
        /// </summary>
        /// <param name="jump">ジャンプする（地面に立っているときだけ跳ぶ）。</param>
        public void Step(Vector2 input, Vector3 forward, bool run, bool faceForward, float dt, bool jump = false)
        {
            if (!InputEnabled) { input = Vector2.zero; jump = false; }
            input = Vector2.ClampMagnitude(input, 1f);
            forward.y = 0f;
            forward = forward.sqrMagnitude > 1e-6f ? forward.normalized : transform.forward;
            var right = Vector3.Cross(Vector3.up, forward);
            var wish = forward * input.y + right * input.x;

            IsRunning = run && input.sqrMagnitude > 0.01f;
            var target = wish * (IsRunning ? RunSpeed : WalkSpeed);
            horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, target, Acceleration * dt);

            if (IsGrounded && verticalVelocity < 0f) verticalVelocity = -1f;
            if (jump && IsGrounded) verticalVelocity = JumpSpeed;
            verticalVelocity += Gravity * dt;

            var flags = controller.Move((horizontalVelocity + Vector3.up * verticalVelocity) * dt);
            IsGrounded = controller.isGrounded;
            // 天井に頭をぶつけたら上向きの速さを消す（張り付かない）
            if ((flags & CollisionFlags.Above) != 0 && verticalVelocity > 0f) verticalVelocity = 0f;

            var face = faceForward ? forward : (wish.sqrMagnitude > 0.01f ? wish : Vector3.zero);
            if (face.sqrMagnitude > 0.01f)
            {
                var goal = Quaternion.LookRotation(face, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, goal, TurnSpeed * dt);
            }
        }

        /// <summary>その場に置き直す（速度も0に）。</summary>
        public void Teleport(Vector3 position, float yaw)
        {
            if (controller == null) controller = GetComponent<CharacterController>();
            controller.enabled = false;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            controller.enabled = true;
            horizontalVelocity = Vector3.zero;
            verticalVelocity = 0f;
            IsGrounded = true;
        }
    }
}
