using ILW.DiagramBoard;
using ILW.LearningUI;
using UnityEngine;

namespace ILW.ExperimentUI
{
    /// <summary>平らな図の教材の画面の共通部分（科目によらない）：部屋の黒板に図を描き、正面から見る。</summary>
    public abstract class DiagramLabView : LabView, IObserveDistance
    {
        public override float ObservePitch => 0f;
        /// <summary>黒板が図の場所いっぱいに見える距離（スマホは欄が狭いので近くから見る）。</summary>
        public float ObserveDistance => UiKit.Pick(5.2f, 2.7f);

        public DiagramStage Board { get; private set; }
        protected override void CreateStage(Transform stage) => Board = DiagramStage.Create(stage, GetType().Name + "Board");
        protected override void ClearStage() => Board.Clear();

        /// <summary>表のマス。</summary>
        protected void Cell(string name, string text, Vector2 at, Vector2 size, Color color, float letter, Color? ink = null)
        {
            Board.Box(name, at, size - Vector2.one * 0.02f, color);
            Board.Text(name + "_text", text, at, letter, ink, maxWidth: size.x * 0.92f);
        }

        public override void Dispose()
        {
            if (Board != null) Object.Destroy(Board.gameObject);
            Board = null;
        }
    }
}
