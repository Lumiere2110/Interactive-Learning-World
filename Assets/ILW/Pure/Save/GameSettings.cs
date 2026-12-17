using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using ILW.Learning.Core.Data;

namespace ILW.Save
{
    /// <summary>
    /// 設定（音量・マウス感度・画面・視点）。進捗とは別に保存する。
    /// 値は範囲に収めて持つ（範囲外の値を受け取ったら、収めた値にする。読み込みでは理由も知らせる）。
    /// </summary>
    public sealed class GameSettings
    {
        public const float MinVolume = 0f, MaxVolume = 1f, DefaultVolume = 0.5f, VolumeStep = 0.1f;
        public const float MinSensitivity = 0.02f, MaxSensitivity = 0.4f, DefaultSensitivity = 0.12f, SensitivityStep = 0.02f;

        private float volume = DefaultVolume;
        private float sensitivity = DefaultSensitivity;

        /// <summary>効果音の音量（0〜1）。</summary>
        public float Volume { get => volume; set => volume = Clamp(value, MinVolume, MaxVolume); }
        /// <summary>マウス 1 ピクセルあたりの視点の回転（度）。</summary>
        public float MouseSensitivity { get => sensitivity; set => sensitivity = Clamp(value, MinSensitivity, MaxSensitivity); }
        /// <summary>画面いっぱい（全画面）で遊ぶ。</summary>
        public bool FullScreen { get; set; } = true;
        /// <summary>一人称で遊ぶ（false なら三人称）。</summary>
        public bool FirstPerson { get; set; }

        /// <summary>段階で上げ下げする（ボタン用）。小数の誤差がたまらないよう、段の数に丸める。</summary>
        public void StepVolume(int steps) => Volume = (float)Math.Round(Math.Round(Volume / VolumeStep) + steps) * VolumeStep;
        public void StepSensitivity(int steps) => MouseSensitivity = (float)Math.Round(Math.Round(MouseSensitivity / SensitivityStep) + steps) * SensitivityStep;

        public GameSettings Clone() => new GameSettings
        {
            Volume = Volume, MouseSensitivity = MouseSensitivity, FullScreen = FullScreen, FirstPerson = FirstPerson,
        };

        private static float Clamp(float v, float min, float max)
        {
            if (float.IsNaN(v)) throw new ArgumentException("数ではない値。", nameof(v));
            return v < min ? min : v > max ? max : v;
        }
    }

    /// <summary>
    /// 設定 ⇄ JSON。形式：{ "format": 1, "volume": 0.5, "mouseSensitivity": 0.12, "fullScreen": true, "view": "third" }
    /// 読めない項目は既定の値にして、理由を problems に入れる（黙って捨てない）。読める項目は使う。
    /// </summary>
    public static class SettingsSerializer
    {
        public const int Format = 1;

        public static string ToJson(GameSettings s)
        {
            if (s == null) throw new ArgumentNullException(nameof(s));
            var sb = new StringBuilder();
            sb.Append("{\n  \"format\": ").Append(Format)
              .Append(",\n  \"volume\": ").Append(s.Volume.ToString("R", CultureInfo.InvariantCulture))
              .Append(",\n  \"mouseSensitivity\": ").Append(s.MouseSensitivity.ToString("R", CultureInfo.InvariantCulture))
              .Append(",\n  \"fullScreen\": ").Append(s.FullScreen ? "true" : "false")
              .Append(",\n  \"view\": ").Append(s.FirstPerson ? "\"first\"" : "\"third\"")
              .Append("\n}\n");
            return sb.ToString();
        }

        public static GameSettings FromJson(string json, out IReadOnlyList<string> problems)
        {
            if (json == null) throw new ArgumentNullException(nameof(json));
            var p = new List<string>();
            problems = p;
            var s = new GameSettings();
            JsonValue root;
            try { root = JsonValue.Parse(json); }
            catch (JsonFormatException e) { p.Add("設定の JSON の書き方が正しくないので、既定の設定にした：" + e.Message); return s; }
            if (root.Kind != JsonKind.Object) { p.Add("設定の一番外側がオブジェクトではないので、既定の設定にした。"); return s; }

            var format = root["format"];
            if (format == null || format.Kind != JsonKind.Number || format.AsNumber != Format)
            {
                p.Add("設定の形式が分からない（このゲームは形式 " + Format + "）ので、既定の設定にした。");
                return s;
            }
            foreach (var m in root.Members)
            {
                switch (m.Key)
                {
                    case "format": break;
                    case "volume":
                        Number(m.Value, "volume", GameSettings.MinVolume, GameSettings.MaxVolume, p, v => s.Volume = v);
                        break;
                    case "mouseSensitivity":
                        Number(m.Value, "mouseSensitivity", GameSettings.MinSensitivity, GameSettings.MaxSensitivity, p, v => s.MouseSensitivity = v);
                        break;
                    case "fullScreen":
                        if (m.Value.Kind == JsonKind.Boolean) s.FullScreen = m.Value.AsBoolean;
                        else p.Add("設定の fullScreen は true か false であること（既定の値にした）。");
                        break;
                    case "view":
                        if (m.Value.Kind == JsonKind.String && (m.Value.AsString == "first" || m.Value.AsString == "third"))
                            s.FirstPerson = m.Value.AsString == "first";
                        else p.Add("設定の view は \"first\" か \"third\" であること（既定の値にした）。");
                        break;
                    default:
                        p.Add("設定の " + m.Key + " は知らない項目（使わない）。");
                        break;
                }
            }
            return s;
        }

        private static void Number(JsonValue v, string name, float min, float max, List<string> p, Action<float> set)
        {
            if (v.Kind != JsonKind.Number) { p.Add("設定の " + name + " は数であること（既定の値にした）。"); return; }
            var d = v.AsNumber;
            if (d < min || d > max)
            {
                p.Add("設定の " + name + " = " + d.ToString(CultureInfo.InvariantCulture) + " は範囲（" + min.ToString(CultureInfo.InvariantCulture)
                      + "〜" + max.ToString(CultureInfo.InvariantCulture) + "）の外なので、範囲の端にした。");
            }
            set((float)d);
        }
    }

    /// <summary>設定の置き場所。</summary>
    public interface ISettingsStore
    {
        /// <summary>読み込む。無ければ既定の設定。読めない項目は既定にして problems に理由を入れる。</summary>
        GameSettings Load(out IReadOnlyList<string> problems);
        void Save(GameSettings settings);
    }

    /// <summary>ファイルに保存する（書き方は進捗と同じく、一時ファイルに書いてから置き換える）。</summary>
    public sealed class FileSettingsStore : ISettingsStore
    {
        public FileSettingsStore(string path)
        {
            if (string.IsNullOrEmpty(path)) throw new ArgumentException("保存先のパスが空。", nameof(path));
            Path = path;
        }

        public string Path { get; }

        public GameSettings Load(out IReadOnlyList<string> problems)
        {
            problems = new string[0];
            if (!File.Exists(Path)) return new GameSettings();
            try { return SettingsSerializer.FromJson(File.ReadAllText(Path), out problems); }
            catch (IOException e) { problems = new[] { "設定を読めなかったので、既定の設定にした：" + e.Message }; return new GameSettings(); }
            catch (UnauthorizedAccessException e) { problems = new[] { "設定を読めなかったので、既定の設定にした：" + e.Message }; return new GameSettings(); }
        }

        public void Save(GameSettings settings)
        {
            var json = SettingsSerializer.ToJson(settings);
            var dir = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(Path));
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var temp = Path + ".tmp";
            File.WriteAllText(temp, json);
            if (!File.Exists(Path)) { File.Move(temp, Path); return; }
            try { File.Replace(temp, Path, null); }
            catch (PlatformNotSupportedException)
            {
                File.Delete(Path);
                File.Move(temp, Path);
            }
        }
    }

    /// <summary>メモリに置くだけ（テスト・自動撮影用）。</summary>
    public sealed class MemorySettingsStore : ISettingsStore
    {
        public string Json { get; set; }
        public int SaveCount { get; private set; }

        public GameSettings Load(out IReadOnlyList<string> problems)
        {
            problems = new string[0];
            return Json == null ? new GameSettings() : SettingsSerializer.FromJson(Json, out problems);
        }

        public void Save(GameSettings settings)
        {
            Json = SettingsSerializer.ToJson(settings);
            SaveCount++;
        }
    }
}
