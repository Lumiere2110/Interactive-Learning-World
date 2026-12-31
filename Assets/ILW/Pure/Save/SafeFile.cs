using System;
using System.IO;

namespace ILW.Save
{
    /// <summary>保存ファイルの書き方：一時ファイルに書いてから置き換える（途中で落ちても前の保存が残る）。</summary>
    public static class SafeFile
    {
        public static void Write(string path, string text)
        {
            var dir = Path.GetDirectoryName(Path.GetFullPath(path));
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var temp = path + ".tmp";
            File.WriteAllText(temp, text);
            if (!File.Exists(path)) { File.Move(temp, path); return; }
            try { File.Replace(temp, path, null); }
            catch (PlatformNotSupportedException)
            {
                // Web 版（ブラウザの中のファイル）では置き換えが使えないことがある：消してから移す
                File.Delete(path);
                File.Move(temp, path);
            }
        }

        /// <summary>置き換えの途中（本体を消した後）で落ちていたら、書き終えていた一時ファイルを本体に戻す。本体があれば何もしない。</summary>
        public static void RecoverInterrupted(string path)
        {
            if (!File.Exists(path) && File.Exists(path + ".tmp")) File.Move(path + ".tmp", path);
        }

        /// <summary>まだ使われていない「元の名前＋印＋日時」の名前（同じ秒に 2 回残しても重ならない）。</summary>
        public static string AsideName(string path, string mark)
        {
            var name = path + mark + DateTime.Now.ToString("yyyyMMdd-HHmmss");
            var unique = name;
            for (var i = 2; File.Exists(unique); i++) unique = name + "-" + i;
            return unique;
        }
    }
}
