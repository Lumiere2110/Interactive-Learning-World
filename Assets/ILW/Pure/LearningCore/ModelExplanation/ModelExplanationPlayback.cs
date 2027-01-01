using System;
using System.Collections.Generic;

namespace ILW.Learning.Core.ModelExplanation
{
    /// <summary>モデル解説モードの1場面。字幕は常に 2 行以内を保証する。</summary>
    public sealed class ModelExplanationScene
    {
        public ModelExplanationScene(
            string id,
            string title,
            string subtitleLine1,
            string subtitleLine2,
            float durationSeconds,
            string simulatorMode = null,
            string simulatorPreset = null)
        {
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("場面IDが必要。", nameof(id));
            if (string.IsNullOrWhiteSpace(title)) throw new ArgumentException("場面名が必要。", nameof(title));
            if (string.IsNullOrWhiteSpace(subtitleLine1)) throw new ArgumentException("1行目字幕が必要。", nameof(subtitleLine1));
            if (subtitleLine1.Contains("\n") || (subtitleLine2 != null && subtitleLine2.Contains("\n")))
                throw new ArgumentException("字幕は各行に改行を含めず、合計2行以内に収める必要がある。");
            if (durationSeconds <= 0f) throw new ArgumentOutOfRangeException(nameof(durationSeconds));

            Id = id;
            Title = title;
            SubtitleLine1 = subtitleLine1.Trim();
            SubtitleLine2 = string.IsNullOrWhiteSpace(subtitleLine2) ? "" : subtitleLine2.Trim();
            DurationSeconds = durationSeconds;
            SimulatorMode = simulatorMode;
            SimulatorPreset = simulatorPreset;
        }

        public string Id { get; }
        public string Title { get; }
        public string SubtitleLine1 { get; }
        public string SubtitleLine2 { get; }
        public float DurationSeconds { get; }
        public string SimulatorMode { get; }
        public string SimulatorPreset { get; }

        public int SubtitleLineCount => string.IsNullOrEmpty(SubtitleLine2) ? 1 : 2;
        public string SubtitleText => string.IsNullOrEmpty(SubtitleLine2) ? SubtitleLine1 : SubtitleLine1 + "\n" + SubtitleLine2;
    }

    /// <summary>
    /// モデル解説モードの純C#再生コントローラ（再生・一時停止・巻き戻し・場面選択・速度変更・完了判定）。
    /// 表示層（UI）は状態を読んで描画するだけにし、再生計算と分離する。
    /// </summary>
    public sealed class ModelExplanationPlayback
    {
        private readonly IReadOnlyList<ModelExplanationScene> scenes;
        private int sceneIndex;
        private float elapsedInScene;
        private float speed = 1f;
        private bool playing;
        private bool completed;

        public ModelExplanationPlayback(IReadOnlyList<ModelExplanationScene> scenes, bool autoPlay = true)
        {
            if (scenes == null || scenes.Count == 0)
                throw new ArgumentException("解説場面が1つ以上必要。", nameof(scenes));
            this.scenes = scenes;
            playing = autoPlay;
        }

        public IReadOnlyList<ModelExplanationScene> Scenes => scenes;
        public int SceneCount => scenes.Count;
        public int SceneIndex => sceneIndex;
        public ModelExplanationScene CurrentScene => scenes[sceneIndex];
        public float ElapsedInScene => elapsedInScene;
        public float SceneProgress => Math.Max(0f, Math.Min(1f, elapsedInScene / CurrentScene.DurationSeconds));
        public float TotalProgress => (sceneIndex + SceneProgress) / scenes.Count;
        public float Speed => speed;
        public bool IsPlaying => playing;
        public bool IsCompleted => completed;

        public void Play()
        {
            if (completed)
            {
                sceneIndex = 0;
                elapsedInScene = 0f;
                completed = false;
            }
            playing = true;
        }

        public void Pause() => playing = false;

        public void TogglePlayPause()
        {
            if (playing) Pause();
            else Play();
        }

        /// <summary>巻き戻し：再生位置が途中なら現在場面の先頭へ、先頭付近なら前の場面へ戻す。</summary>
        public void Rewind()
        {
            completed = false;
            if (elapsedInScene > 0.35f)
            {
                elapsedInScene = 0f;
                return;
            }
            if (sceneIndex > 0)
            {
                sceneIndex--;
                elapsedInScene = 0f;
            }
            else
            {
                elapsedInScene = 0f;
            }
        }

        /// <summary>先頭場面の 0 秒へ完全巻き戻し。</summary>
        public void RewindToStart()
        {
            sceneIndex = 0;
            elapsedInScene = 0f;
            completed = false;
        }

        public void SelectScene(int index)
        {
            if (index < 0 || index >= scenes.Count) throw new ArgumentOutOfRangeException(nameof(index));
            sceneIndex = index;
            elapsedInScene = 0f;
            completed = false;
        }

        public void NextScene()
        {
            if (sceneIndex < scenes.Count - 1)
            {
                sceneIndex++;
                elapsedInScene = 0f;
                completed = false;
            }
            else
            {
                elapsedInScene = CurrentScene.DurationSeconds;
                playing = false;
                completed = true;
            }
        }

        public void PreviousScene()
        {
            completed = false;
            if (sceneIndex > 0) sceneIndex--;
            elapsedInScene = 0f;
        }

        public void SetSpeed(float multiplier)
        {
            if (multiplier < 0.25f) multiplier = 0.25f;
            if (multiplier > 4f) multiplier = 4f;
            speed = multiplier;
        }

        public void Tick(float deltaTime)
        {
            if (!playing || completed || deltaTime <= 0f) return;
            elapsedInScene += deltaTime * speed;
            while (elapsedInScene >= CurrentScene.DurationSeconds)
            {
                if (sceneIndex < scenes.Count - 1)
                {
                    elapsedInScene -= CurrentScene.DurationSeconds;
                    sceneIndex++;
                }
                else
                {
                    elapsedInScene = CurrentScene.DurationSeconds;
                    playing = false;
                    completed = true;
                    break;
                }
            }
        }
    }
}
