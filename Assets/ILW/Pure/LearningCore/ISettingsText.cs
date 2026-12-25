using System.Collections.Generic;

namespace ILW.Learning.Core
{
    /// <summary>今の設定を、名前と単位の付いた値で書ける教材（任意。AI への質問文に使う）。</summary>
    public interface ISettingsText
    {
        IReadOnlyList<KeyValuePair<string, string>> SettingsText();
    }
}
