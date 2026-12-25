using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace ILW.Models.Info.Security
{
    /// <summary>出した所で決まる、文字の書きかえ（HTML の本文と、引用符で囲んだ属性）。</summary>
    public static class HtmlText
    {
        private static readonly (char mark, string safe)[] Marks = { ('&', "&amp;"), ('<', "&lt;"), ('>', "&gt;"), ('"', "&quot;"), ('\'', "&#39;") };
        public static string Escape(string x) { var s = new StringBuilder(); foreach (var c in x) { var m = Marks.FirstOrDefault(p => p.mark == c); s.Append(m.safe ?? c.ToString()); } return s.ToString(); }
        /// <summary>＆ を最後に書きかえた、まちがった順番（二重に書きかわる）。</summary>
        public static string WrongOrder(string x) => Marks.Skip(1).Aggregate(x, (s, m) => s.Replace(m.mark.ToString(), m.safe)).Replace("&", "&amp;");
        public static int Added(string x) => Escape(x).Length - x.Length;
        /// <summary>書きかえずに出したとき、文字ではなく構造として読まれるか（本文では「＜」と英字、属性では引用符）。</summary>
        public static bool BreaksOut(string x, bool attribute) => attribute ? x.Contains('"') : Enumerable.Range(0, System.Math.Max(0, x.Length - 1)).Any(i => x[i] == '<' && (x[i + 1] == '/' || char.IsLetter(x[i + 1])));
    }

    /// <summary>架空の名簿の、架空の問い合わせの言葉「名簿 から 名前 = '…' を探す」。条件は「または」でつなげる。</summary>
    public sealed class RosterQuery
    {
        public static readonly IReadOnlyList<string> Roster = new[] { "タナカ", "サトウ", "オ'ハラ", "スズキ" };
        private RosterQuery(IReadOnlyList<string> names, bool broken) { Names = names; Broken = broken; }
        /// <summary>条件に書かれた名前（条件の数だけ）。</summary>
        public IReadOnlyList<string> Names { get; }
        /// <summary>文法の誤りで、読めない。</summary>
        public bool Broken { get; }
        public IReadOnlyList<string> Found => Broken ? new string[0] : Roster.Where(Names.Contains).ToArray();

        /// <summary>入力を置き場所に入れる：どんな文字でも 1 つの名前のまま。</summary>
        public static RosterQuery Placeholder(string input) => new RosterQuery(new[] { input }, false);

        /// <summary>入力をつなげた文を、はじめから読み直す：引用符があると、そこで名前が終わる。</summary>
        public static RosterQuery Concatenate(string input)
        {
            var parts = ("名前 = '" + input + "'").Split('\'');
            // 引用符の外は、はじめが「名前 =」、間が「または 名前 =」、最後が空でなければ読めない
            var ok = parts.Length % 2 == 1 && parts[0].Trim() == "名前 =" && parts[parts.Length - 1].Trim() == "" && Enumerable.Range(1, parts.Length - 2).Where(i => i % 2 == 0).All(i => parts[i].Trim() == "または 名前 =");
            return new RosterQuery(ok ? parts.Where((_, i) => i % 2 == 1).ToArray() : new string[0], !ok);
        }
    }

    public enum SameSite { Strict, Lax, None }

    /// <summary>「記録を変える」要求を、サーバが受けつけるかどうか（POST で送る操作だけを考える）。</summary>
    public sealed class ChangeRequest
    {
        public ChangeRequest(bool otherSite, SameSite cookie, bool checksToken, bool permitted) { OtherSite = otherSite; Cookie = cookie; ChecksToken = checksToken; Permitted = permitted; }
        public bool OtherSite { get; }
        public SameSite Cookie { get; }
        public bool ChecksToken { get; }
        public bool Permitted { get; }
        /// <summary>ログイン中を示す Cookie が一緒に送られるか。</summary>
        public bool CookieSent => !OtherSite || Cookie == SameSite.None;
        /// <summary>合言葉（トークン）が合うか。別のサイトは、正しい値を知らない。</summary>
        public bool TokenPasses => !ChecksToken || !OtherSite;
        public bool Accepted => CookieSent && TokenPasses && Permitted;
    }
}
