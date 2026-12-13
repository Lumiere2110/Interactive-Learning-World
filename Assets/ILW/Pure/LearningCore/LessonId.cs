using System;
using System.Text.RegularExpressions;

namespace ILW.Learning.Core
{
    /// <summary>
    /// 教材ID。形式は「分野.単元.教材」（例：math.sets.binary-relation）。
    /// 各区切りは英小文字・数字・ハイフンのみ。分野は math / physics / info / eng のいずれか。
    /// </summary>
    public readonly struct LessonId : IEquatable<LessonId>, IComparable<LessonId>
    {
        private static readonly Regex Pattern = new Regex("^[a-z0-9]+(-[a-z0-9]+)*$");

        private readonly string value;

        private LessonId(string value) { this.value = value; }

        public string Value => value ?? "";
        public string SubjectKey => Value.Split('.')[0];
        public string UnitKey => Value.Split('.')[1];
        public string LessonKey => Value.Split('.')[2];

        public Subject Subject => SubjectOf(SubjectKey);

        public static LessonId Parse(string text)
        {
            if (!TryParse(text, out var id, out var error)) throw new FormatException(error);
            return id;
        }

        public static bool TryParse(string text, out LessonId id, out string error)
        {
            id = default;
            if (string.IsNullOrEmpty(text)) { error = "教材IDが空。"; return false; }
            var parts = text.Split('.');
            if (parts.Length != 3) { error = "教材ID \"" + text + "\" は「分野.単元.教材」の3つに区切ること。"; return false; }
            foreach (var p in parts)
                if (!Pattern.IsMatch(p)) { error = "教材ID \"" + text + "\" の \"" + p + "\" は英小文字・数字・ハイフンのみで書くこと。"; return false; }
            if (!TrySubjectOf(parts[0], out _)) { error = "教材ID \"" + text + "\" の分野 \"" + parts[0] + "\" は math / physics / info / eng のいずれか。"; return false; }
            id = new LessonId(text);
            error = null;
            return true;
        }

        public static Subject SubjectOf(string key)
        {
            if (!TrySubjectOf(key, out var s)) throw new ArgumentException("未知の分野キー: " + key, nameof(key));
            return s;
        }

        private static bool TrySubjectOf(string key, out Subject subject)
        {
            switch (key)
            {
                case "math": subject = Subject.Mathematics; return true;
                case "physics": subject = Subject.Physics; return true;
                case "info": subject = Subject.Information; return true;
                case "eng": subject = Subject.Engineering; return true;
                default: subject = default; return false;
            }
        }

        public bool Equals(LessonId other) => string.Equals(Value, other.Value, StringComparison.Ordinal);
        public override bool Equals(object obj) => obj is LessonId o && Equals(o);
        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Value);
        public int CompareTo(LessonId other) => string.CompareOrdinal(Value, other.Value);
        public static bool operator ==(LessonId a, LessonId b) => a.Equals(b);
        public static bool operator !=(LessonId a, LessonId b) => !a.Equals(b);
        public override string ToString() => Value;
    }

    /// <summary>教材の分野（指示書 §7）。</summary>
    public enum Subject
    {
        Mathematics,
        Physics,
        Information,
        Engineering,
    }
}
