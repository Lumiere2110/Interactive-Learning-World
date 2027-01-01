using UnityEngine;

namespace ILW.Game
{
    /// <summary>
    /// 画面に出す版の書き方を 1 か所にまとめる。元は PlayerSettings.bundleVersion（実行時は Application.version）だけ。
    /// Web の HTML（題名・読み込み画面）も、ビルド時に同じ値・同じ書き方で入れる（ProjectSetup.PatchIndexHtml）。
    /// タグ・README・公開物との一致は tools/qa/version-check.mjs で確かめる。
    /// </summary>
    public static class AppVersion
    {
        /// <summary>画面に出す形（例：v1.28.0-beta.1）。公開版のタグと同じ文字列。</summary>
        public static string Label => Format(Application.version);

        public static string Format(string version) => "v" + version;
    }
}
