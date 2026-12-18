using UnityEngine;

namespace ILW.Player
{
    /// <summary>
    /// コードで作るアニメーション（Animator やモーションデータを使わない）。
    /// - 歩く・走る：脚と腕を逆位相で振り、膝を曲げ、体を上下させる。振り幅と速さは移動速度に比例
    /// - 立ち止まる：呼吸のようにゆっくり上下
    /// - 調べる：右手を前に差し出す（<see cref="PlayReach"/>）
    /// </summary>
    public sealed class PlayerAnimator : MonoBehaviour
    {
        private const float StrideLength = 1.1f;   // 1歩（片足）で進む距離 m
        private const float WalkLegSwing = 30f;     // 度
        private const float RunLegSwing = 50f;
        private const float ReachDuration = 0.6f;

        private PlayerAvatar avatar;
        private PlayerMotor motor;
        private float phase;
        private float moveBlend;
        private float idleTime;
        private float reachTime = -1f;
        private float hipsBaseY;
        private float airBlend;

        /// <summary>歩行の位相（ラジアン）。テスト・足音などから参照する。</summary>
        public float Phase => phase;
        /// <summary>0 = 静止、1 = 移動中。</summary>
        public float MoveBlend => moveBlend;

        public void Bind(PlayerAvatar avatar, PlayerMotor motor)
        {
            this.avatar = avatar;
            this.motor = motor;
            hipsBaseY = avatar.Hips.localPosition.y;
        }

        /// <summary>手を差し出す動き（ブースを調べたとき）。</summary>
        public void PlayReach() => reachTime = 0f;

        private void Update() => Tick(Time.deltaTime);

        public void Tick(float dt)
        {
            if (avatar == null || motor == null) return;
            var speed = motor.Speed;
            moveBlend = Mathf.MoveTowards(moveBlend, speed > 0.1f ? 1f : 0f, dt * 5f);
            // 片足で StrideLength 進むので、位相は 2π で 2 歩
            phase = Mathf.Repeat(phase + speed / StrideLength * Mathf.PI * dt, Mathf.PI * 2f);
            idleTime += dt;

            var runT = Mathf.InverseLerp(PlayerMotor.WalkSpeed, PlayerMotor.RunSpeed, speed);
            var swing = Mathf.Lerp(WalkLegSwing, RunLegSwing, runT) * moveBlend;
            var s = Mathf.Sin(phase);

            avatar.LeftHip.localRotation = Quaternion.Euler(s * swing, 0f, 0f);
            avatar.RightHip.localRotation = Quaternion.Euler(-s * swing, 0f, 0f);
            // 膝は後ろへだけ曲がる（脚を前に振り出すときに曲げる）
            avatar.LeftKnee.localRotation = Quaternion.Euler(Mathf.Max(0f, -s) * swing * 1.2f, 0f, 0f);
            avatar.RightKnee.localRotation = Quaternion.Euler(Mathf.Max(0f, s) * swing * 1.2f, 0f, 0f);

            var armSwing = swing * 0.8f;
            avatar.LeftShoulder.localRotation = Quaternion.Euler(-s * armSwing, 0f, -4f);
            avatar.RightShoulder.localRotation = Quaternion.Euler(s * armSwing, 0f, 4f);
            var elbowBend = Mathf.Lerp(10f, 35f + 25f * runT, moveBlend);
            avatar.LeftElbow.localRotation = Quaternion.Euler(-elbowBend, 0f, 0f);
            avatar.RightElbow.localRotation = Quaternion.Euler(-elbowBend, 0f, 0f);

            // 体の上下：1歩ごとに沈む（|cos| が2歩で2回）＋立ち止まったときの呼吸
            var bob = -Mathf.Abs(Mathf.Cos(phase)) * 0.04f * moveBlend * (1f + runT);
            var breath = Mathf.Sin(idleTime * 2f) * 0.008f * (1f - moveBlend);
            var p = avatar.Hips.localPosition;
            avatar.Hips.localPosition = new Vector3(p.x, hipsBaseY + bob + breath, p.z);
            avatar.Torso.localRotation = Quaternion.Euler(4f * moveBlend + 6f * runT, s * 4f * moveBlend, 0f);

            // 空中：脚を少し曲げ、腕を広げる（地面に戻るとすぐ戻す）
            airBlend = Mathf.MoveTowards(airBlend, motor.IsGrounded ? 0f : 1f, dt * 8f);
            if (airBlend > 0f)
            {
                avatar.LeftHip.localRotation = Quaternion.Slerp(avatar.LeftHip.localRotation, Quaternion.Euler(-35f, 0f, 0f), airBlend);
                avatar.RightHip.localRotation = Quaternion.Slerp(avatar.RightHip.localRotation, Quaternion.Euler(-10f, 0f, 0f), airBlend);
                avatar.LeftKnee.localRotation = Quaternion.Slerp(avatar.LeftKnee.localRotation, Quaternion.Euler(50f, 0f, 0f), airBlend);
                avatar.RightKnee.localRotation = Quaternion.Slerp(avatar.RightKnee.localRotation, Quaternion.Euler(30f, 0f, 0f), airBlend);
                avatar.LeftShoulder.localRotation = Quaternion.Slerp(avatar.LeftShoulder.localRotation, Quaternion.Euler(-20f, 0f, -35f), airBlend);
                avatar.RightShoulder.localRotation = Quaternion.Slerp(avatar.RightShoulder.localRotation, Quaternion.Euler(-20f, 0f, 35f), airBlend);
            }

            if (reachTime >= 0f)
            {
                reachTime += dt;
                var t = Mathf.Clamp01(reachTime / ReachDuration);
                var w = Mathf.Sin(t * Mathf.PI); // 0→1→0
                avatar.RightShoulder.localRotation = Quaternion.Slerp(avatar.RightShoulder.localRotation, Quaternion.Euler(-80f, 0f, 4f), w);
                avatar.RightElbow.localRotation = Quaternion.Slerp(avatar.RightElbow.localRotation, Quaternion.Euler(-10f, 0f, 0f), w);
                if (t >= 1f) reachTime = -1f;
            }
        }
    }
}
