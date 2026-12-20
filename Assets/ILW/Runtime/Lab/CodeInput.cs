namespace ILW.Lab.Runtime
{
    /// <summary>
    /// コード実験室の入力欄に入る文字の直し（docs/MOBILE_DESIGN.md M4）。
    /// スマホのキーボード（iPhone の初めの設定など）は、" を “ ” に、' を ‘ ’ に、-- を — に変えて打つ。
    /// C では使えない文字なので、打った人が意図した半角の記号に戻す（黙って消すと printf("hi") が printf(hi) になってしまう）。
    /// </summary>
    public static class CodeInput
    {
        /// <summary>「--」を打つと入る長い横線。2 文字（--）に戻すので、1 文字ずつの直し（<see cref="Straighten"/>）では扱わない。</summary>
        public const char LongDash = '\u2014';

        /// <summary>曲がった引用符などを半角の記号にする（それ以外はそのまま）。</summary>
        public static char Straighten(char c)
        {
            switch (c)
            {
                case '\u201C': // “
                case '\u201D': // ”
                case '\u201E': // „
                case '\u201F': // ‟
                    return '"';
                case '\u2018': // ‘
                case '\u2019': // ’
                case '\u201A': // ‚
                case '\u201B': // ‛
                    return '\'';
                case '\u2013': // – （短い横線）
                    return '-';
                default:
                    return c;
            }
        }

        /// <summary>長い横線（—）を「--」に戻す。</summary>
        public static string ExpandDashes(string text) => text.IndexOf(LongDash) < 0 ? text : text.Replace(LongDash.ToString(), "--");

        /// <summary>位置 index より前にある長い横線の数（「--」に戻すと、文字の位置がこの数だけ後ろへずれる）。</summary>
        public static int DashesBefore(string text, int index)
        {
            var n = 0;
            for (var i = 0; i < index && i < text.Length; i++) if (text[i] == LongDash) n++;
            return n;
        }
    }
}
