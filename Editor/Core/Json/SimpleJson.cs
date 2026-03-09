using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace BobForUnity.Core.Json
{
    /// <summary>
    /// Lightweight JSON parser and serializer for the Anthropic API.
    /// Parses JSON into Dictionary/List/string/double/bool/null object graphs.
    /// </summary>
    public static class SimpleJson
    {
        #region Parsing

        public static object Parse(string json)
        {
            if (string.IsNullOrEmpty(json))
                throw new ArgumentException("JSON string is null or empty");
            int index = 0;
            var result = ParseValue(json, ref index);
            SkipWhitespace(json, ref index);
            return result;
        }

        public static Dictionary<string, object> ParseObject(string json)
        {
            return Parse(json) as Dictionary<string, object>;
        }

        public static List<object> ParseArray(string json)
        {
            return Parse(json) as List<object>;
        }

        static object ParseValue(string json, ref int index)
        {
            SkipWhitespace(json, ref index);
            if (index >= json.Length)
                throw new FormatException("Unexpected end of JSON");

            char c = json[index];
            switch (c)
            {
                case '{': return ParseObjectInternal(json, ref index);
                case '[': return ParseArrayInternal(json, ref index);
                case '"': return ParseString(json, ref index);
                case 't':
                case 'f': return ParseBool(json, ref index);
                case 'n': return ParseNull(json, ref index);
                default:
                    if (c == '-' || char.IsDigit(c))
                        return ParseNumber(json, ref index);
                    throw new FormatException($"Unexpected character '{c}' at position {index}");
            }
        }

        static Dictionary<string, object> ParseObjectInternal(string json, ref int index)
        {
            var dict = new Dictionary<string, object>();
            index++; // skip '{'
            SkipWhitespace(json, ref index);

            if (index < json.Length && json[index] == '}')
            {
                index++;
                return dict;
            }

            while (index < json.Length)
            {
                SkipWhitespace(json, ref index);
                string key = ParseString(json, ref index);
                SkipWhitespace(json, ref index);

                if (index >= json.Length || json[index] != ':')
                    throw new FormatException($"Expected ':' at position {index}");
                index++; // skip ':'

                object value = ParseValue(json, ref index);
                dict[key] = value;

                SkipWhitespace(json, ref index);
                if (index < json.Length && json[index] == ',')
                {
                    index++;
                    continue;
                }
                if (index < json.Length && json[index] == '}')
                {
                    index++;
                    return dict;
                }
                throw new FormatException($"Expected ',' or '}}' at position {index}");
            }
            throw new FormatException("Unterminated object");
        }

        static List<object> ParseArrayInternal(string json, ref int index)
        {
            var list = new List<object>();
            index++; // skip '['
            SkipWhitespace(json, ref index);

            if (index < json.Length && json[index] == ']')
            {
                index++;
                return list;
            }

            while (index < json.Length)
            {
                object value = ParseValue(json, ref index);
                list.Add(value);

                SkipWhitespace(json, ref index);
                if (index < json.Length && json[index] == ',')
                {
                    index++;
                    continue;
                }
                if (index < json.Length && json[index] == ']')
                {
                    index++;
                    return list;
                }
                throw new FormatException($"Expected ',' or ']' at position {index}");
            }
            throw new FormatException("Unterminated array");
        }

        static string ParseString(string json, ref int index)
        {
            if (index >= json.Length || json[index] != '"')
                throw new FormatException($"Expected '\"' at position {index}");
            index++; // skip opening '"'

            var sb = new StringBuilder();
            while (index < json.Length)
            {
                char c = json[index];
                if (c == '\\')
                {
                    index++;
                    if (index >= json.Length)
                        throw new FormatException("Unterminated string escape");
                    char esc = json[index];
                    switch (esc)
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
                            if (index + 4 >= json.Length)
                                throw new FormatException("Invalid unicode escape");
                            string hex = json.Substring(index + 1, 4);
                            sb.Append((char)int.Parse(hex, NumberStyles.HexNumber));
                            index += 4;
                            break;
                        default:
                            sb.Append(esc);
                            break;
                    }
                }
                else if (c == '"')
                {
                    index++; // skip closing '"'
                    return sb.ToString();
                }
                else
                {
                    sb.Append(c);
                }
                index++;
            }
            throw new FormatException("Unterminated string");
        }

        static object ParseNumber(string json, ref int index)
        {
            int start = index;
            bool isFloat = false;

            if (json[index] == '-') index++;
            while (index < json.Length && char.IsDigit(json[index])) index++;
            if (index < json.Length && json[index] == '.')
            {
                isFloat = true;
                index++;
                while (index < json.Length && char.IsDigit(json[index])) index++;
            }
            if (index < json.Length && (json[index] == 'e' || json[index] == 'E'))
            {
                isFloat = true;
                index++;
                if (index < json.Length && (json[index] == '+' || json[index] == '-')) index++;
                while (index < json.Length && char.IsDigit(json[index])) index++;
            }

            string numStr = json.Substring(start, index - start);
            if (isFloat)
                return double.Parse(numStr, CultureInfo.InvariantCulture);

            if (long.TryParse(numStr, out long longVal))
            {
                if (longVal >= int.MinValue && longVal <= int.MaxValue)
                    return (long)longVal;
                return longVal;
            }
            return double.Parse(numStr, CultureInfo.InvariantCulture);
        }

        static bool ParseBool(string json, ref int index)
        {
            if (json.Substring(index, 4) == "true")
            {
                index += 4;
                return true;
            }
            if (json.Substring(index, 5) == "false")
            {
                index += 5;
                return false;
            }
            throw new FormatException($"Invalid boolean at position {index}");
        }

        static object ParseNull(string json, ref int index)
        {
            if (json.Substring(index, 4) == "null")
            {
                index += 4;
                return null;
            }
            throw new FormatException($"Invalid null at position {index}");
        }

        static void SkipWhitespace(string json, ref int index)
        {
            while (index < json.Length && char.IsWhiteSpace(json[index]))
                index++;
        }

        #endregion

        #region Serialization

        public static string Serialize(object obj)
        {
            var sb = new StringBuilder();
            SerializeValue(obj, sb);
            return sb.ToString();
        }

        static void SerializeValue(object obj, StringBuilder sb)
        {
            if (obj == null)
            {
                sb.Append("null");
            }
            else if (obj is string s)
            {
                SerializeString(s, sb);
            }
            else if (obj is bool b)
            {
                sb.Append(b ? "true" : "false");
            }
            else if (obj is int i)
            {
                sb.Append(i.ToString(CultureInfo.InvariantCulture));
            }
            else if (obj is long l)
            {
                sb.Append(l.ToString(CultureInfo.InvariantCulture));
            }
            else if (obj is float f)
            {
                sb.Append(f.ToString(CultureInfo.InvariantCulture));
            }
            else if (obj is double d)
            {
                sb.Append(d.ToString(CultureInfo.InvariantCulture));
            }
            else if (obj is Dictionary<string, object> dict)
            {
                SerializeObject(dict, sb);
            }
            else if (obj is IList list)
            {
                SerializeArray(list, sb);
            }
            else
            {
                SerializeString(obj.ToString(), sb);
            }
        }

        static void SerializeString(string s, StringBuilder sb)
        {
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20)
                            sb.AppendFormat("\\u{0:x4}", (int)c);
                        else
                            sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }

        static void SerializeObject(Dictionary<string, object> dict, StringBuilder sb)
        {
            sb.Append('{');
            bool first = true;
            foreach (var kvp in dict)
            {
                if (!first) sb.Append(',');
                first = false;
                SerializeString(kvp.Key, sb);
                sb.Append(':');
                SerializeValue(kvp.Value, sb);
            }
            sb.Append('}');
        }

        static void SerializeArray(IList list, StringBuilder sb)
        {
            sb.Append('[');
            for (int i = 0; i < list.Count; i++)
            {
                if (i > 0) sb.Append(',');
                SerializeValue(list[i], sb);
            }
            sb.Append(']');
        }

        #endregion

        #region Helper Extensions

        public static string GetString(this Dictionary<string, object> dict, string key, string defaultValue = null)
        {
            if (dict != null && dict.TryGetValue(key, out object val) && val is string s)
                return s;
            return defaultValue;
        }

        public static int GetInt(this Dictionary<string, object> dict, string key, int defaultValue = 0)
        {
            if (dict != null && dict.TryGetValue(key, out object val))
            {
                if (val is long l) return (int)l;
                if (val is int i) return i;
                if (val is double d) return (int)d;
            }
            return defaultValue;
        }

        public static long GetLong(this Dictionary<string, object> dict, string key, long defaultValue = 0)
        {
            if (dict != null && dict.TryGetValue(key, out object val))
            {
                if (val is long l) return l;
                if (val is int i) return i;
                if (val is double d) return (long)d;
            }
            return defaultValue;
        }

        public static double GetDouble(this Dictionary<string, object> dict, string key, double defaultValue = 0)
        {
            if (dict != null && dict.TryGetValue(key, out object val))
            {
                if (val is double d) return d;
                if (val is long l) return l;
                if (val is int i) return i;
            }
            return defaultValue;
        }

        public static bool GetBool(this Dictionary<string, object> dict, string key, bool defaultValue = false)
        {
            if (dict != null && dict.TryGetValue(key, out object val) && val is bool b)
                return b;
            return defaultValue;
        }

        public static List<object> GetArray(this Dictionary<string, object> dict, string key)
        {
            if (dict != null && dict.TryGetValue(key, out object val) && val is List<object> list)
                return list;
            return null;
        }

        public static Dictionary<string, object> GetObject(this Dictionary<string, object> dict, string key)
        {
            if (dict != null && dict.TryGetValue(key, out object val) && val is Dictionary<string, object> obj)
                return obj;
            return null;
        }

        #endregion
    }
}
