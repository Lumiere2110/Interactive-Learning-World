using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ILW.Learning.Core.Data
{
    public enum JsonKind { Null, Boolean, Number, String, Array, Object }

    /// <summary>
    /// JSON の値（不変）。教材データを読むためだけの最小限の実装。
    /// Unity の .NET プロファイルには System.Text.Json が無く、外部ライブラリを増やさないため自前で持つ。
    /// オブジェクトのキーの順序は保持し、キーの重複はエラーにする。
    /// </summary>
    public sealed class JsonValue
    {
        private readonly bool boolean;
        private readonly double number;
        private readonly string text;
        private readonly List<JsonValue> items;
        private readonly List<KeyValuePair<string, JsonValue>> members;

        private JsonValue(JsonKind kind, bool boolean = false, double number = 0, string text = null,
            List<JsonValue> items = null, List<KeyValuePair<string, JsonValue>> members = null)
        {
            Kind = kind;
            this.boolean = boolean;
            this.number = number;
            this.text = text;
            this.items = items;
            this.members = members;
        }

        public JsonKind Kind { get; }

        public bool AsBoolean => Kind == JsonKind.Boolean ? boolean : throw Wrong(JsonKind.Boolean);
        public double AsNumber => Kind == JsonKind.Number ? number : throw Wrong(JsonKind.Number);
        public string AsString => Kind == JsonKind.String ? text : throw Wrong(JsonKind.String);
        public IReadOnlyList<JsonValue> Items => Kind == JsonKind.Array ? items.AsReadOnly() : throw Wrong(JsonKind.Array);
        public IReadOnlyList<KeyValuePair<string, JsonValue>> Members => Kind == JsonKind.Object ? members.AsReadOnly() : throw Wrong(JsonKind.Object);

        /// <summary>オブジェクトのメンバー。無ければ null。</summary>
        public JsonValue this[string key]
        {
            get
            {
                if (Kind != JsonKind.Object) throw Wrong(JsonKind.Object);
                foreach (var m in members) if (m.Key == key) return m.Value;
                return null;
            }
        }

        private InvalidOperationException Wrong(JsonKind expected) =>
            new InvalidOperationException("JSON の値は " + Kind + " で " + expected + " ではない。");

        // ---------------- 解析 ----------------

        public static JsonValue Parse(string json)
        {
            if (json == null) throw new ArgumentNullException(nameof(json));
            var p = new Parser(json);
            p.SkipWhitespace();
            if (p.Pos < json.Length && json[p.Pos] == '﻿') { p.Pos++; p.SkipWhitespace(); } // BOM
            var v = p.ReadValue();
            p.SkipWhitespace();
            if (p.Pos != json.Length) throw p.Error("値の後ろに余分な文字がある");
            return v;
        }

        private sealed class Parser
        {
            private readonly string s;
            public int Pos;

            public Parser(string s) { this.s = s; }

            public JsonFormatException Error(string message)
            {
                int line = 1, col = 1;
                for (var i = 0; i < Pos && i < s.Length; i++)
                {
                    if (s[i] == '\n') { line++; col = 1; } else col++;
                }
                return new JsonFormatException(message + "（" + line + "行 " + col + "列）", line, col);
            }

            public void SkipWhitespace()
            {
                while (Pos < s.Length && (s[Pos] == ' ' || s[Pos] == '\t' || s[Pos] == '\n' || s[Pos] == '\r')) Pos++;
            }

            public JsonValue ReadValue()
            {
                SkipWhitespace();
                if (Pos >= s.Length) throw Error("値が無い（データが途中で終わっている）");
                var c = s[Pos];
                switch (c)
                {
                    case '{': return ReadObject();
                    case '[': return ReadArray();
                    case '"': return new JsonValue(JsonKind.String, text: ReadString());
                    case 't': Expect("true"); return new JsonValue(JsonKind.Boolean, boolean: true);
                    case 'f': Expect("false"); return new JsonValue(JsonKind.Boolean, boolean: false);
                    case 'n': Expect("null"); return new JsonValue(JsonKind.Null);
                    default:
                        if (c == '-' || (c >= '0' && c <= '9')) return ReadNumber();
                        throw Error("予期しない文字 '" + c + "'");
                }
            }

            private void Expect(string word)
            {
                if (string.CompareOrdinal(s, Pos, word, 0, word.Length) != 0) throw Error(word + " を期待した");
                Pos += word.Length;
            }

            private JsonValue ReadObject()
            {
                Pos++; // {
                var members = new List<KeyValuePair<string, JsonValue>>();
                var keys = new HashSet<string>(StringComparer.Ordinal);
                SkipWhitespace();
                if (Pos < s.Length && s[Pos] == '}') { Pos++; return new JsonValue(JsonKind.Object, members: members); }
                while (true)
                {
                    SkipWhitespace();
                    if (Pos >= s.Length || s[Pos] != '"') throw Error("キー（\"...\"）を期待した");
                    var keyPos = Pos;
                    var key = ReadString();
                    if (!keys.Add(key)) { Pos = keyPos; throw Error("キー \"" + key + "\" が重複している"); }
                    SkipWhitespace();
                    if (Pos >= s.Length || s[Pos] != ':') throw Error("':' を期待した");
                    Pos++;
                    members.Add(new KeyValuePair<string, JsonValue>(key, ReadValue()));
                    SkipWhitespace();
                    if (Pos >= s.Length) throw Error("'}' が無い");
                    if (s[Pos] == ',') { Pos++; continue; }
                    if (s[Pos] == '}') { Pos++; return new JsonValue(JsonKind.Object, members: members); }
                    throw Error("',' か '}' を期待した");
                }
            }

            private JsonValue ReadArray()
            {
                Pos++; // [
                var items = new List<JsonValue>();
                SkipWhitespace();
                if (Pos < s.Length && s[Pos] == ']') { Pos++; return new JsonValue(JsonKind.Array, items: items); }
                while (true)
                {
                    items.Add(ReadValue());
                    SkipWhitespace();
                    if (Pos >= s.Length) throw Error("']' が無い");
                    if (s[Pos] == ',') { Pos++; continue; }
                    if (s[Pos] == ']') { Pos++; return new JsonValue(JsonKind.Array, items: items); }
                    throw Error("',' か ']' を期待した");
                }
            }

            private string ReadString()
            {
                Pos++; // "
                var sb = new StringBuilder();
                while (true)
                {
                    if (Pos >= s.Length) throw Error("文字列が閉じていない");
                    var c = s[Pos++];
                    if (c == '"') return sb.ToString();
                    if (c < 0x20) { Pos--; throw Error("文字列の中に制御文字がある（改行は \\n と書く）"); }
                    if (c != '\\') { sb.Append(c); continue; }
                    if (Pos >= s.Length) throw Error("エスケープが途中で終わっている");
                    var e = s[Pos++];
                    switch (e)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            if (Pos + 4 > s.Length) throw Error("\\u の後に16進数4桁が必要");
                            if (!int.TryParse(s.Substring(Pos, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var code))
                                throw Error("\\u の後に16進数4桁が必要");
                            sb.Append((char)code);
                            Pos += 4;
                            break;
                        default:
                            Pos--;
                            throw Error("未知のエスケープ \\" + e);
                    }
                }
            }

            private JsonValue ReadNumber()
            {
                var start = Pos;
                if (s[Pos] == '-') Pos++;
                if (Pos >= s.Length || !char.IsDigit(s[Pos])) throw Error("数値の形式が正しくない");
                if (s[Pos] == '0') Pos++;
                else while (Pos < s.Length && char.IsDigit(s[Pos])) Pos++;
                if (Pos < s.Length && s[Pos] == '.')
                {
                    Pos++;
                    if (Pos >= s.Length || !char.IsDigit(s[Pos])) throw Error("小数点の後に数字が必要");
                    while (Pos < s.Length && char.IsDigit(s[Pos])) Pos++;
                }
                if (Pos < s.Length && (s[Pos] == 'e' || s[Pos] == 'E'))
                {
                    Pos++;
                    if (Pos < s.Length && (s[Pos] == '+' || s[Pos] == '-')) Pos++;
                    if (Pos >= s.Length || !char.IsDigit(s[Pos])) throw Error("指数部に数字が必要");
                    while (Pos < s.Length && char.IsDigit(s[Pos])) Pos++;
                }
                var v = double.Parse(s.Substring(start, Pos - start), NumberStyles.Float, CultureInfo.InvariantCulture);
                return new JsonValue(JsonKind.Number, number: v);
            }
        }
    }

    public sealed class JsonFormatException : FormatException
    {
        public JsonFormatException(string message, int line, int column) : base(message)
        {
            Line = line;
            Column = column;
        }

        public int Line { get; }
        public int Column { get; }
    }
}
