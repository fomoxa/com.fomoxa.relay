using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Fomoxa.Relay.Data
{
    internal static class Json
    {
        private const int DeepestNesting = 32;

        public static object? Read(string text)
        {
            var reader = new Reader(text);
            object? value = reader.Value(0);
            reader.End();
            return value;
        }

        public static StringBuilder Text(this StringBuilder into, string value)
        {
            into.Append('"');
            foreach (char letter in value)
            {
                if (letter is '"' or '\\')
                {
                    into.Append('\\').Append(letter);
                }
                else if (letter < ' ')
                {
                    into.Append("\\u").Append(((int)letter).ToString("x4", CultureInfo.InvariantCulture));
                }
                else
                {
                    into.Append(letter);
                }
            }

            return into.Append('"');
        }

        private sealed class Reader
        {
            private readonly string text;
            private int at;

            public Reader(string text)
            {
                this.text = text;
            }

            public object? Value(int depth)
            {
                if (depth > DeepestNesting)
                {
                    throw new FormatException("the JSON is nested too deeply");
                }

                Skip();
                switch (Peek())
                {
                    case '{':
                        return Object(depth);
                    case '[':
                        return Array(depth);
                    case '"':
                        return String();
                    case 't':
                        Word("true");
                        return true;
                    case 'f':
                        Word("false");
                        return false;
                    case 'n':
                        Word("null");
                        return null;
                    default:
                        return Number();
                }
            }

            public void End()
            {
                Skip();
                if (at < text.Length)
                {
                    throw Broken();
                }
            }

            private Dictionary<string, object?> Object(int depth)
            {
                var fields = new Dictionary<string, object?>();
                at++;
                Skip();
                if (Take('}'))
                {
                    return fields;
                }

                do
                {
                    Skip();
                    string name = String();
                    Skip();
                    Must(':');
                    fields[name] = Value(depth + 1);
                    Skip();
                }
                while (Take(','));
                Must('}');
                return fields;
            }

            private List<object?> Array(int depth)
            {
                var values = new List<object?>();
                at++;
                Skip();
                if (Take(']'))
                {
                    return values;
                }

                do
                {
                    values.Add(Value(depth + 1));
                    Skip();
                }
                while (Take(','));
                Must(']');
                return values;
            }

            private string String()
            {
                Must('"');
                var value = new StringBuilder();
                while (true)
                {
                    char letter = Next();
                    if (letter == '"')
                    {
                        return value.ToString();
                    }

                    value.Append(letter == '\\' ? Escaped() : letter);
                }
            }

            private char Escaped()
            {
                char kind = Next();
                switch (kind)
                {
                    case 'b':
                        return '\b';
                    case 'f':
                        return '\f';
                    case 'n':
                        return '\n';
                    case 'r':
                        return '\r';
                    case 't':
                        return '\t';
                    case '"':
                    case '\\':
                    case '/':
                        return kind;
                    case 'u' when at + 4 <= text.Length && ushort.TryParse(text.Substring(at, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out ushort code):
                        at += 4;
                        return (char)code;
                    default:
                        throw Broken();
                }
            }

            private object Number()
            {
                int start = at;
                while (at < text.Length && (char.IsDigit(text[at]) || "+-.eE".IndexOf(text[at]) >= 0))
                {
                    at++;
                }

                string number = text.Substring(start, at - start);
                if (long.TryParse(number, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long whole))
                {
                    return whole;
                }

                if (double.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out double real))
                {
                    return real;
                }

                throw Broken();
            }

            private void Word(string word)
            {
                if (string.CompareOrdinal(text, at, word, 0, word.Length) != 0)
                {
                    throw Broken();
                }

                at += word.Length;
            }

            private void Skip()
            {
                while (at < text.Length && text[at] is ' ' or '\t' or '\r' or '\n')
                {
                    at++;
                }
            }

            private char Peek() => at < text.Length ? text[at] : throw Broken();

            private char Next()
            {
                char letter = Peek();
                at++;
                return letter;
            }

            private bool Take(char letter)
            {
                if (at >= text.Length || text[at] != letter)
                {
                    return false;
                }

                at++;
                return true;
            }

            private void Must(char letter)
            {
                if (!Take(letter))
                {
                    throw Broken();
                }
            }

            private FormatException Broken() => new FormatException($"the JSON is broken at letter {at}");
        }
    }
}
