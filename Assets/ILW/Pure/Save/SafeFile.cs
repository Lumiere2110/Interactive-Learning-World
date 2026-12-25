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
    }
}
