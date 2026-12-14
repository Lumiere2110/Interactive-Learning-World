using System;
using UnityEngine;

namespace ILW.LearningUI
{
    /// <summary>毎フレーム経過時間を知らせるだけの部品（MonoBehaviour でない教材画面が時間で動くため）。</summary>
    public sealed class FrameTicker : MonoBehaviour
    {
        public event Action<float> Tick;
        private void Update() => Tick?.Invoke(Time.deltaTime);
    }
}
