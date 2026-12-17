using UnityEngine;

namespace ILW.Visualization.Audio
{
    /// <summary>
    /// 効果音（S8）。外部の音声ファイルは使わず、正弦波を重ねてその場で作る（権利が明確で、軽い）。
    /// 音は演出だけで、何かの判定には使わない。音が出ない環境（バッチ実行など）では何もしない。
    /// </summary>
    public static class Sfx
    {
        public enum Kind { Correct, Wrong, Open, Step, Door }

        private const int Rate = 44100;
        private static AudioSource source;
        private static AudioClip correct, wrong, open, step, door;

        /// <summary>音量（0〜1）。</summary>
        public static float Volume { get; set; } = 0.5f;

        /// <summary>最後に鳴らした音（テスト用）。</summary>
        public static Kind? LastPlayed { get; private set; }

        public static void Play(Kind kind)
        {
            LastPlayed = kind;
            if (AudioSettings.outputSampleRate <= 0) return;
            if (source == null)
            {
                var go = new GameObject("Sfx");
                source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f;
            }
            source.PlayOneShot(Clip(kind), Volume);
        }

        private static AudioClip Clip(Kind kind)
        {
            switch (kind)
            {
                // ド・ミ・ソと上がる明るい音
                case Kind.Correct: return correct ? correct : correct = Notes("SfxCorrect", 0.11f, 523.25f, 659.25f, 783.99f, 1046.5f);
                // 低い2音が下がる
                case Kind.Wrong: return wrong ? wrong : wrong = Notes("SfxWrong", 0.16f, 233.08f, 185.0f);
                // ふわっと上がる音（教材を開いたとき）
                case Kind.Open: return open ? open : open = Sweep("SfxOpen", 0.45f, 330f, 880f);
                // ドアが開く：低い音から少し上がる
                case Kind.Door: return door ? door : door = Sweep("SfxDoor", 0.35f, 180f, 260f);
                // 短い合図（ステップ送り）
                default: return step ? step : step = Notes("SfxStep", 0.06f, 880f);
            }
        }

        private static AudioClip Notes(string name, float noteLength, params float[] freqs)
        {
            var per = Mathf.RoundToInt(noteLength * Rate);
            var tail = Mathf.RoundToInt(0.25f * Rate);
            var data = new float[per * freqs.Length + tail];
            for (var n = 0; n < freqs.Length; n++)
            {
                var len = per + tail;
                for (var i = 0; i < len && n * per + i < data.Length; i++)
                {
                    var t = i / (float)Rate;
                    var env = Mathf.Min(1f, t / 0.005f) * Mathf.Exp(-t * 9f);
                    var w = Mathf.Sin(2f * Mathf.PI * freqs[n] * t) + 0.25f * Mathf.Sin(4f * Mathf.PI * freqs[n] * t);
                    data[n * per + i] += w * env * 0.35f;
                }
            }
            return Make(name, data);
        }

        private static AudioClip Sweep(string name, float length, float from, float to)
        {
            var count = Mathf.RoundToInt(length * Rate);
            var data = new float[count];
            var phase = 0f;
            for (var i = 0; i < count; i++)
            {
                var u = i / (float)count;
                var f = Mathf.Lerp(from, to, u * u);
                phase += 2f * Mathf.PI * f / Rate;
                var env = Mathf.Sin(u * Mathf.PI);
                data[i] = Mathf.Sin(phase) * env * 0.25f;
            }
            return Make(name, data);
        }

        private static AudioClip Make(string name, float[] data)
        {
            for (var i = 0; i < data.Length; i++) data[i] = Mathf.Clamp(data[i], -1f, 1f);
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
