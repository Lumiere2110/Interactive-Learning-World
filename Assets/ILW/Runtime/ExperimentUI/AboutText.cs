using System.Linq;
using System.Text;
using ILW.Learning.Core;

namespace ILW.ExperimentUI
{
    /// <summary>「この教材について」の文（更新日・簡略化した点・出典）。教材データに無ければ空の文字列。</summary>
    public static class AboutText
    {
        public static string Of(LessonDefinition def)
        {
            var a = def.About;
            if (a == null) return "";
            var sb = new StringBuilder("<b>この教材について</b>");
            if (a.AsOf != null) sb.Append("\n内容の時点：" + a.AsOf);
            if (a.Simplifications.Count > 0) sb.Append("\n簡略化した点：" + string.Join("／", a.Simplifications));
            foreach (var s in a.Sources)
                sb.Append("\n出典：" + s.Name + "（" + s.Checked + " に確認）" + (s.Url != null ? "\n<color=#9AA8BA>" + s.Url + "</color>" : ""));
            sb.Append("\n更新日：" + a.Updated);
            return sb.ToString();
        }
    }
}
