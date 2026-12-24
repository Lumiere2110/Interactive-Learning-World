using System;

namespace ILW.Game
{
    public enum GameState
    {
        /// <summary>タイトル画面。</summary>
        Title,
        /// <summary>キャンパスを歩き回っている。</summary>
        Exploring,
        /// <summary>部屋の端末で、教材を選んでいる。</summary>
        ChoosingLesson,
        /// <summary>教材を開いている（キャラクターは止まり、カーソルが出る）。</summary>
        InLesson,
        /// <summary>Esc のメニュー（止まっている）。閉じると前の状態に戻る。</summary>
        Paused,
        /// <summary>出口で「タイトル画面に戻りますか？」を聞いている。</summary>
        ConfirmingExit,
        /// <summary>ゲームパッド（G キー）を開いている（キャラクターは止まり、カーソルが出る）。</summary>
        UsingTablet,
    }

    /// <summary>
    /// ゲーム全体の状態と、許される遷移。許されない遷移は例外（不整合を隠さない）。
    /// <code>
    /// Title ─Start→ Exploring ─UseTerminal→ ChoosingLesson ─EnterLesson→ InLesson ─ExitLesson→ Exploring
    ///                  │                       └─CancelChoosing→ Exploring
    ///                  ├─AskExit→ ConfirmingExit ─ConfirmExit→ Title ／ ─DeclineExit→ Exploring
    ///                  ├─OpenTablet→ UsingTablet ─CloseTablet→ Exploring
    ///                  └ Exploring・InLesson ─Pause→ Paused ─Resume→ 元の状態（InLesson からは CloseLessonFromPause で Exploring）
    /// </code>
    /// </summary>
    public sealed class GameStateMachine
    {
        public GameStateMachine(GameState initial = GameState.Title) => State = initial;

        public GameState State { get; private set; }
        /// <summary>メニューを開く前の状態（Paused の間だけ意味がある）。</summary>
        public GameState ResumeTo { get; private set; }

        public event Action<GameState, GameState> Changed;

        public bool CanEnterLesson => State == GameState.Exploring || State == GameState.ChoosingLesson;
        public bool CanPause => State == GameState.Exploring || State == GameState.InLesson;

        public void Start() => Move(GameState.Exploring, GameState.Title);
        public void UseTerminal() => Move(GameState.ChoosingLesson, GameState.Exploring);
        public void CancelChoosing() => Move(GameState.Exploring, GameState.ChoosingLesson);

        /// <summary>教材を開く（端末で選んだとき。テストなどでは歩いているところから直接開いてもよい）。</summary>
        public void EnterLesson() => Move(GameState.InLesson, GameState.Exploring, GameState.ChoosingLesson);
        public void ExitLesson() => Move(GameState.Exploring, GameState.InLesson);

        public void Pause()
        {
            if (!CanPause) throw new InvalidOperationException(State + " ではメニューを開けない。");
            ResumeTo = State;
            Set(GameState.Paused);
        }

        public void Resume()
        {
            if (State != GameState.Paused) throw new InvalidOperationException(State + " から再開はできない。");
            Set(ResumeTo);
        }

        /// <summary>メニューの「教材を閉じる」：教材を開いていたときだけ。</summary>
        public void CloseLessonFromPause()
        {
            if (State != GameState.Paused || ResumeTo != GameState.InLesson)
                throw new InvalidOperationException("教材を開いていないので閉じられない。");
            Set(GameState.Exploring);
        }

        /// <summary>ゲームパッドを開く（歩いているときだけ）。</summary>
        public void OpenTablet() => Move(GameState.UsingTablet, GameState.Exploring);
        public void CloseTablet() => Move(GameState.Exploring, GameState.UsingTablet);

        public void AskExit() => Move(GameState.ConfirmingExit, GameState.Exploring);
        public void ConfirmExit() => Move(GameState.Title, GameState.ConfirmingExit);
        public void DeclineExit() => Move(GameState.Exploring, GameState.ConfirmingExit);

        private void Move(GameState to, params GameState[] from)
        {
            if (Array.IndexOf(from, State) < 0) throw new InvalidOperationException(State + " から " + to + " へは移れない。");
            Set(to);
        }

        private void Set(GameState to)
        {
            var from = State;
            State = to;
            Changed?.Invoke(from, to);
        }
    }
}
