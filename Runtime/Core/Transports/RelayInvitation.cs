using System;
using System.Diagnostics.CodeAnalysis;

namespace Fomoxa.Relay.Transports
{
    public sealed class RelayInvitation
    {
        public const string Key = "fomoxa_join";

        internal const string RoomIdPrefix = "room_";

        internal const string PartyPrefix = "party_";

        private const int LongestId = 64;

        internal RelayInvitation(string id) => Id = id;

        public bool IsToParty => Id.StartsWith(PartyPrefix, StringComparison.Ordinal);

        public string RoomId => IsToParty ? "" : Id;

        public string Text => $"{Key}={Id}";

        internal string Id { get; }

        public static bool TryRead(string? text, [NotNullWhen(true)] out RelayInvitation? invitation)
        {
            invitation = null;
            string start = Key + "=";
            string read = text ?? "";
            for (int found = read.IndexOf(start, StringComparison.Ordinal); found >= 0; found = read.IndexOf(start, found + start.Length, StringComparison.Ordinal))
            {
                string id = IdAt(read, found + start.Length);
                if ((found == 0 || !IsPartOfAName(read[found - 1])) && (IsId(id, RoomIdPrefix) || IsId(id, PartyPrefix)))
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

        private static bool IsId(string id, string prefix) =>
            id.StartsWith(prefix, StringComparison.Ordinal) && id.Length > prefix.Length && id.Length <= LongestId;

        private static bool IsPartOfAName(char symbol) =>
            symbol is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '_';
    }
}
