using System;
using System.Collections.Generic;
using UnityEngine;

namespace ILW.Player
{
    /// <summary>
    /// 調べられるもの（教材ブースなど）。何が起きるかは持ち主（World 側）が決める。
    /// プレイヤーは中身を知らず、「近くにある・調べた」だけを伝える。
    /// </summary>
    public sealed class Interactable : MonoBehaviour
    {
        private static readonly List<Interactable> Active = new List<Interactable>();

        /// <summary>画面に出す案内（例：「集合と二項関係 を開く」）。</summary>
        public string Prompt { get; set; } = "調べる";
        /// <summary>調べられる距離（m）。</summary>
        public float Range { get; set; } = 2.6f;
        /// <summary>注目点（この点との距離で判定する）。</summary>
        public Vector3 FocusPoint => transform.position;

        public event Action Interacted;
        /// <summary>プレイヤーの注目が当たった／外れた（光らせるなど）。</summary>
        public event Action<bool> FocusChanged;

        public static IReadOnlyList<Interactable> All => Active;

        private void OnEnable() => Active.Add(this);
        private void OnDisable() => Active.Remove(this);

        internal void RaiseInteracted() => Interacted?.Invoke();
        internal void RaiseFocus(bool focused) => FocusChanged?.Invoke(focused);
    }

    /// <summary>
    /// プレイヤーの前にある「調べられるもの」を1つ選ぶ。
    /// 距離が範囲内で、向いている方向から 70° 以内のもののうち、近くて正面に近いものを選ぶ。
    /// </summary>
    public sealed class PlayerInteractor : MonoBehaviour
    {
        public const float MaxAngle = 70f;

        private Interactable current;

        public Interactable Current => current;
        /// <summary>注目の基準にする向き（カメラの水平方向）。未設定ならキャラクターの向き。</summary>
        public Func<Vector3> ForwardProvider { get; set; }

        public event Action<Interactable> CurrentChanged;

        private void Update() => Refresh();

        public void Refresh()
        {
            var best = FindBest(transform.position, ForwardProvider != null ? ForwardProvider() : transform.forward, Interactable.All);
            if (best == current) return;
            if (current != null) current.RaiseFocus(false);
            current = best;
            if (current != null) current.RaiseFocus(true);
            CurrentChanged?.Invoke(current);
        }

        /// <summary>選ばれた対象を調べる。対象が無ければ false。</summary>
        public bool TryInteract()
        {
            Refresh();
            if (current == null) return false;
            current.RaiseInteracted();
            return true;
        }

        /// <summary>選ぶ規則（テストしやすいよう静的にしてある）。</summary>
        public static Interactable FindBest(Vector3 position, Vector3 forward, IReadOnlyList<Interactable> candidates)
        {
            forward.y = 0f;
            if (forward.sqrMagnitude < 1e-6f) forward = Vector3.forward;
            forward.Normalize();
            Interactable best = null;
            var bestScore = float.MaxValue;
            foreach (var c in candidates)
            {
                var to = c.FocusPoint - position;
                to.y = 0f;
                var dist = to.magnitude;
                if (dist > c.Range) continue;
                var angle = dist < 0.01f ? 0f : Vector3.Angle(forward, to);
                if (angle > MaxAngle) continue;
                var score = dist + angle / MaxAngle; // 距離 + 正面からのずれ
                if (score < bestScore) { bestScore = score; best = c; }
            }
            return best;
        }
    }
}
