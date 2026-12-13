using System;

namespace ILW.Game
{
    public enum GameState
    {
        /// <summary>施設を歩き回っている。</summary>
        Exploring,
        /// <summary>教材を開いている（キャラクターは止まり、カーソルが出る）。</summary>
        InLesson,
    }

    /// <summary>ゲーム全体の状態と、許される遷移。許されない遷移は例外（不整合を隠さない）。</summary>
    public sealed class GameStateMachine
    {
        public GameState State { get; private set; } = GameState.Exploring;

        public event Action<GameState, GameState> Changed;

        public bool CanEnterLesson => State == GameState.Exploring;

        public void EnterLesson() => Move(GameState.Exploring, GameState.InLesson);
        public void ExitLesson() => Move(GameState.InLesson, GameState.Exploring);

        private void Move(GameState from, GameState to)
        {
            if (State != from) throw new InvalidOperationException(State + " から " + to + " へは移れない。");
            State = to;
            Changed?.Invoke(from, to);
        }
    }
}
