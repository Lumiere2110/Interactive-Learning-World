using System;
using System.Collections.Generic;
using System.Linq;

namespace ILW.Explainer
{
    public enum ExplainerStatus { Paused, Playing, Finished }

    public enum ExplainerRepeat
    {
        None,
        /// <summary>今の場面を繰り返す。</summary>
        Scene,
        /// <summary>最後まで行ったら最初から。</summary>
        All,
    }

    /// <summary>操作 UI から呼ぶもの（<see cref="ExplainerPlayer"/> が実装する）。どれも、できないときは何もしない。</summary>
    public interface IExplainerControls
    {
        /// <summary>再生する。終わっていれば最初から。</summary>
        void Play();
        void Pause();
        /// <summary>次の字幕の頭へ（再生中なら再生を続ける）。最後の字幕では動かない。</summary>
        void Next();
        /// <summary>前の字幕の頭へ。最初の字幕では、その頭へ。</summary>
        void Previous();
        void GoToScene(int scene);
        /// <summary>全体の中の時刻（秒）へ。範囲の外は端に寄せる。</summary>
        void Seek(double seconds);
        void SetRepeat(ExplainerRepeat repeat);
        /// <summary><see cref="ExplainerPlayer.Speeds"/> のどれか。</summary>
        void SetSpeed(double speed);
    }

    /// <summary>ある瞬間の再生の様子（不変）。画面はこれだけを見て描く。</summary>
    public sealed class ExplainerSnapshot
    {
        internal ExplainerSnapshot(ExplainerPlayer p)
        {
            Title = p.Timeline.Definition.Title;
            SceneTitles = p.Timeline.SceneTitles;
            Status = p.Status;
            Repeat = p.Repeat;
            Speed = p.Speed;
            Position = p.Position;
            Duration = p.Timeline.Duration;
            Step = p.Step;
            StepCount = p.Timeline.Steps.Count;
            StepTime = System.Math.Min(p.Position - Step.Start, Step.Duration);
            ActiveEffects = Step.Effects.Where(e => StepTime >= e.At && (!e.Seconds.HasValue || StepTime < e.At + e.Seconds.Value)).ToList().AsReadOnly();
            PendingReveals = Step.Effects.Where(e => e.Kind == ExplainerEffectKind.Reveal && StepTime < e.At).ToList().AsReadOnly();
        }

        public string Title { get; }
        public IReadOnlyList<string> SceneTitles { get; }
        public ExplainerStatus Status { get; }
        public ExplainerRepeat Repeat { get; }
        public double Speed { get; }
        /// <summary>全体の中の時刻と、全体の長さ（秒。速さを変えても変わらない）。</summary>
        public double Position { get; }
        public double Duration { get; }
        /// <summary>今の字幕と計算結果。</summary>
        public ExplainerStep Step { get; }
        public int StepCount { get; }
        /// <summary>今の字幕が始まってからの秒。</summary>
        public double StepTime { get; }
        public string Caption => Step.Caption;
        public int Scene => Step.Scene;
        public string SceneTitle => SceneTitles[Step.Scene];
        public bool CanNext => Step.Index < StepCount - 1;
        public bool CanPrevious => Step.Index > 0 || StepTime > 0;
        /// <summary>いま効いている演出。</summary>
        public IReadOnlyList<ExplainerEffect> ActiveEffects { get; }
        /// <summary>まだ隠しておく対象（reveal の時刻の前）。</summary>
        public IReadOnlyList<ExplainerEffect> PendingReveals { get; }
    }

    /// <summary>
    /// 解説の再生。字幕・演出・場面は、すべて 1 つの時刻（Position）から決まるので、ずれることが無い。
    /// 成績・学習達成・保存・教材の状態は知らない（このアセンブリから参照できない）。
    /// </summary>
    public sealed class ExplainerPlayer : IExplainerControls
    {
        public static readonly IReadOnlyList<double> Speeds = Array.AsReadOnly(new[] { 0.5, 0.75, 1.0, 1.25, 1.5, 2.0 });

        public ExplainerPlayer(ExplainerTimeline timeline)
        {
            Timeline = timeline ?? throw new ArgumentNullException(nameof(timeline));
            Step = timeline.Steps[0];
        }

        public ExplainerTimeline Timeline { get; }
        public ExplainerStatus Status { get; private set; } = ExplainerStatus.Paused;
        public ExplainerRepeat Repeat { get; private set; } = ExplainerRepeat.None;
        public double Speed { get; private set; } = 1.0;
        public double Position { get; private set; }
        public ExplainerStep Step { get; private set; }
        public ExplainerSnapshot Snapshot => new ExplainerSnapshot(this);

        /// <summary>時刻か設定が変わった（操作 1 回、または <see cref="Tick"/> 1 回につき 1 度）。</summary>
        public event Action<ExplainerSnapshot> Changed;

        public void Play()
        {
            if (Status == ExplainerStatus.Playing) return;
            if (Status == ExplainerStatus.Finished) MoveTo(Timeline.Steps[0]);
            Status = ExplainerStatus.Playing;
            Notify();
        }

        public void Pause()
        {
            if (Status != ExplainerStatus.Playing) return;
            Status = ExplainerStatus.Paused;
            Notify();
        }

        public void Next()
        {
            if (Step.Index < Timeline.Steps.Count - 1) Jump(Timeline.Steps[Step.Index + 1].Start);
        }

        public void Previous() => Jump(Timeline.Steps[System.Math.Max(0, Step.Index - 1)].Start);

        public void GoToScene(int scene)
        {
            if (scene < 0 || scene >= Timeline.SceneTitles.Count) throw new ArgumentOutOfRangeException(nameof(scene));
            Jump(Timeline.FirstOf(scene).Start);
        }

        public void Seek(double seconds)
        {
            if (double.IsNaN(seconds)) throw new ArgumentOutOfRangeException(nameof(seconds));
            Jump(System.Math.Min(System.Math.Max(seconds, 0), Timeline.Duration));
        }

        public void SetRepeat(ExplainerRepeat repeat)
        {
            if (Repeat == repeat) return;
            Repeat = repeat;
            Notify();
        }

        public void SetSpeed(double speed)
        {
            if (!Speeds.Contains(speed)) throw new ArgumentOutOfRangeException(nameof(speed), "速さは " + string.Join("・", Speeds) + " のどれか。");
            if (Speed == speed) return;
            Speed = speed;
            Notify();
        }

        /// <summary>実際の時間が経った（秒）。再生中だけ進む。1 回で字幕をいくつ越えても、正しい所に着く。</summary>
        public void Tick(double seconds)
        {
            if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds < 0) throw new ArgumentOutOfRangeException(nameof(seconds));
            if (Status != ExplainerStatus.Playing || seconds == 0) return;
            var from = Repeat == ExplainerRepeat.Scene ? Timeline.FirstOf(Step.Scene).Start : 0;
            var to = Repeat == ExplainerRepeat.Scene ? Timeline.LastOf(Step.Scene).End : Timeline.Duration;
            var position = Position + seconds * Speed;
            if (position >= to)
            {
                if (Repeat == ExplainerRepeat.None)
                {
                    position = to;
                    Status = ExplainerStatus.Finished;
                }
                else position = from + (position - to) % (to - from);
            }
            Place(position);
            Notify();
        }

        private void Jump(double position)
        {
            Place(position);
            if (position >= Timeline.Duration) Status = ExplainerStatus.Finished;
            else if (Status == ExplainerStatus.Finished) Status = ExplainerStatus.Paused;
            Notify();
        }

        private void MoveTo(ExplainerStep step) => Place(step.Start);

        private void Place(double position)
        {
            Position = position;
            Step = Timeline.Steps[0];
            foreach (var s in Timeline.Steps) if (s.Start <= position) Step = s; // 終わりの時刻は最後の字幕のまま
        }

        private void Notify() => Changed?.Invoke(Snapshot);
    }
}
