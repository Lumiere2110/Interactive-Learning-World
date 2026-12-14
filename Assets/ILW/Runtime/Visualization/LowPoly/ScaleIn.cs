using UnityEngine;

namespace ILW.Visualization.LowPoly
{
    /// <summary>
    /// 現れる演出（S8）：指定した向きに 0 から元の大きさへ広がる。終わったら自分を消す。
    /// 例）教材の背景の板が上下に開く。
    /// </summary>
    public sealed class ScaleIn : MonoBehaviour
    {
        private Vector3 target;
        private Vector3 from;
        private float duration;
        private float delay;
        private float t;

        public bool Finished => t >= delay + duration;

        /// <summary>axes の成分が 1 の向きだけ 0 から広げる（例：Vector3.up なら上下に開く）。</summary>
        public static ScaleIn Attach(GameObject go, Vector3 axes, float duration, float delay = 0f)
        {
            var s = go.AddComponent<ScaleIn>();
            s.target = go.transform.localScale;
            s.from = new Vector3(
                axes.x > 0f ? 0.001f : s.target.x,
                axes.y > 0f ? 0.001f : s.target.y,
                axes.z > 0f ? 0.001f : s.target.z);
            s.duration = Mathf.Max(0.01f, duration);
            s.delay = Mathf.Max(0f, delay);
            go.transform.localScale = s.from;
            return s;
        }

        private void Update() => Advance(Time.deltaTime);

        public void Advance(float dt)
        {
            t += dt;
            var u = Mathf.Clamp01((t - delay) / duration);
            var e = 1f - (1f - u) * (1f - u) * (1f - u); // 速く開いてゆっくり止まる
            transform.localScale = Vector3.LerpUnclamped(from, target, e);
            if (u >= 1f)
            {
                transform.localScale = target;
                Destroy(this);
            }
        }
    }
}
