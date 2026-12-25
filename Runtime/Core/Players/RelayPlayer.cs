using System.Collections.Generic;
using System.Linq;

namespace Fomoxa.Relay
{
    public sealed class RelayPlayer
    {
        internal RelayPlayer(string userId, IEnumerable<string> providers)
        {
            UserId = userId;
            Providers = providers.ToArray();
        }

        public string UserId { get; }

        public IReadOnlyList<string> Providers { get; }

        public bool IsGuest => Providers.Count == 0;

        public override string ToString() => UserId;
    }
}
