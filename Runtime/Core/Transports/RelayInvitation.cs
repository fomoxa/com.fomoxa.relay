using System;
using System.Diagnostics.CodeAnalysis;

namespace Fomoxa.Relay.Transports
{
    public sealed class RelayInvitation
    {
        public const string Key = "fomoxa_join";

        internal const string RoomIdPrefix = "room_";

        private const int LongestId = 64;

        internal RelayInvitation(string roomId) => RoomId = roomId;

        public string RoomId { get; }

        public string Text => $"{Key}={RoomId}";

        public static bool TryRead(string? text, [NotNullWhen(true)] out RelayInvitation? invitation)
        {
            invitation = null;
            string start = Key + "=";
            string read = text ?? "";
            for (int found = read.IndexOf(start, StringComparison.Ordinal); found >= 0; found = read.IndexOf(start, found + start.Length, StringComparison.Ordinal))
            {
                string id = IdAt(read, found + start.Length);
                if ((found == 0 || !IsPartOfAName(read[found - 1])) && IsRoomId(id))
                {
                    invitation = new RelayInvitation(id);
                    return true;
                }
            }

            return false;
        }

        public string LinkOn(string page)
        {
            if (page == null || !page.Contains("://"))
            {
                throw new ArgumentException($"the page of an invitation is a whole address such as https://example.com/play, not \"{page}\"", nameof(page));
            }

            int fragment = page.IndexOf('#');
            string address = fragment < 0 ? page : page.Substring(0, fragment);
            string rest = page.Substring(address.Length);
            return $"{address}{(address.Contains('?') ? '&' : '?')}{Text}{rest}";
        }

        public override string ToString() => Text;

        private static string IdAt(string text, int from)
        {
            int end = from;
            while (end < text.Length && IsPartOfAName(text[end]))
            {
                end++;
            }

            return text.Substring(from, end - from);
        }

        private static bool IsRoomId(string id) =>
            id.StartsWith(RoomIdPrefix, StringComparison.Ordinal) && id.Length > RoomIdPrefix.Length && id.Length <= LongestId;

        private static bool IsPartOfAName(char symbol) =>
            symbol is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '_';
    }
}
