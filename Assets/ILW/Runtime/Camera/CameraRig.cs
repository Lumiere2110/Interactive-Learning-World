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
        private float smoothedY;

        // 観察（教材中）：対象の周りを回って見る
        public const float MinObserveDistance = 2.5f;
        public const float MaxObserveDistance = 12f;
        private Vector3 observeFocus;
        private Vector3 observeOffset;
        private float observeYaw, observePitch, observeDistance;
        private float observeMax = MaxObserveDistance;
        private float observeMin = MinObserveDistance;
        private bool observeCollision = true;

        /// <summary>教材の 3D 表示を観察している。</summary>
        public bool IsObserving { get; private set; }
        public float ObserveDistance => observeDistance;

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

        /// <summary>
        /// 観察を始める。focus を中心に、yaw の向きから distance 離れて見る。
        /// screenOffset は見る点を横にずらす量（m、画面の端の操作パネルを避けるため）。
        /// </summary>
        /// <param name="maxDistance">離れられる最大の距離（部屋の中なら部屋に収まる距離）。null なら <see cref="MaxObserveDistance"/>。</param>
        /// <param name="collide">true なら、見る点とカメラの間に壁があるとき手前に寄せる（タイトル画面の遠景では false）。</param>
        /// <param name="minDistance">近づける最小の距離（実験台の上の小さなものを見るとき）。null なら <see cref="MinObserveDistance"/>。</param>
        public void BeginObserve(Vector3 focus, float yaw, float distance, Vector3 screenOffset, float? maxDistance = null, bool collide = true, float? minDistance = null)
        {
            IsObserving = true;
            observeMin = Mathf.Clamp(minDistance ?? MinObserveDistance, 0.5f, MinObserveDistance);
            observeMax = Mathf.Max(observeMin, maxDistance ?? MaxObserveDistance);
            observeCollision = collide;
            observeFocus = focus;
            observeOffset = screenOffset;
            observeYaw = yaw;
            observePitch = 4f;
            observeDistance = Mathf.Clamp(distance, observeMin, observeMax);
        }

        /// <summary>観察の中心のまわりを回る向き（度）を直接決める（タイトル画面でゆっくり回すため）。</summary>
        public void SetObserveYaw(float yaw) => observeYaw = Mathf.Repeat(yaw, 360f);
        public float ObserveYaw => observeYaw;
        public float ObserveMaxDistance => observeMax;

        /// <summary>観察の見下ろす角度を変える（-60〜60 度）。教材が「上から見た方が分かる」ときに使う。</summary>
        public void SetObservePitch(float degrees) => observePitch = Mathf.Clamp(degrees, -60f, 60f);

        /// <summary>観察の距離を変える。いつもの最小より近い距離も選べる（そこまで近づけるようになる）。</summary>
        public void SetObserveDistance(float distance)
        {
            observeMin = Mathf.Clamp(Mathf.Min(observeMin, distance), 0.5f, observeMax);
            observeDistance = Mathf.Clamp(distance, observeMin, observeMax);
        }

        public float ObservePitch => observePitch;

        public void EndObserve()
        {
            if (!IsObserving) return;
            IsObserving = false;
            SnapNow();
        }

        /// <summary>観察中に周りを回る（度）。上下は -60°〜60°。</summary>
        public void Orbit(Vector2 deltaDegrees)
        {
            observeYaw = Mathf.Repeat(observeYaw + deltaDegrees.x, 360f);
            observePitch = Mathf.Clamp(observePitch - deltaDegrees.y, -60f, 60f);
        }

        /// <summary>観察中に近づく（正）／離れる（負）。</summary>
        public void Zoom(float amount)
        {
            observeDistance = Mathf.Clamp(observeDistance - amount, observeMin, observeMax);
        }

        /// <summary>観察中のカメラの目標の位置と向き。</summary>
        public Pose ObservePose
        {
            get
            {
                var rot = Quaternion.Euler(observePitch, observeYaw, 0f);
                var look = observeFocus + Quaternion.Euler(0f, observeYaw, 0f) * observeOffset;
                return new Pose(look - rot * Vector3.forward * observeDistance, rot);
            }
        }

        /// <summary>水平の前方向（移動の基準）。</summary>
        public Vector3 FlatForward => Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward;

        private void LateUpdate() => UpdatePose(Time.deltaTime, false);

        /// <summary>すぐに目標の位置へ（補間なし）。</summary>
        public void SnapNow() => UpdatePose(0f, true);

        private void UpdatePose(float dt, bool snap)
        {
            if (IsObserving)
            {
                var goal = ObservePose;
                if (observeCollision)
                {
                    // 見る点からカメラへ向かって壁があれば、その手前に寄せる（部屋の壁の外に出ない）
                    var look = goal.position + goal.rotation * Vector3.forward * observeDistance;
                    var toCamera = goal.position - look;
                    if (Physics.SphereCast(look, collisionRadius, toCamera.normalized, out var wall, toCamera.magnitude, ~0, QueryTriggerInteraction.Ignore)
                        && (target == null || !wall.transform.IsChildOf(target)))
                        goal = new Pose(look + toCamera.normalized * Mathf.Max(0.5f, wall.distance - 0.1f), goal.rotation);
                }
                var k = snap ? 1f : 1f - Mathf.Exp(-8f * dt);
                transform.SetPositionAndRotation(Vector3.Lerp(transform.position, goal.position, k),
                    Quaternion.Slerp(transform.rotation, goal.rotation, k));
                return;
            }
            if (target == null) return;
            var rotation = Quaternion.Euler(Pitch, Yaw, 0f);
            // 上下（ジャンプ・段差）はなめらかに追う。左右・前後はそのまま追う（操作が遅れて感じないように）
            smoothedY = snap ? target.position.y : Mathf.Lerp(smoothedY, target.position.y, 1f - Mathf.Exp(-14f * dt));
            var basePos = new Vector3(target.position.x, smoothedY, target.position.z);
            if (Mode == ViewMode.FirstPerson)
            {
                transform.SetPositionAndRotation(basePos + Vector3.up * eyeHeight + FlatForward * FirstPersonForward, rotation);
                smoothedDistance = thirdPersonDistance;
                return;
            }

            var pivot = basePos + Vector3.up * thirdPersonHeight + (rotation * Vector3.right) * shoulderOffset;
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
