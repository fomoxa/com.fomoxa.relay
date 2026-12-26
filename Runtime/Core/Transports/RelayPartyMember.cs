using Fomoxa.Relay.Edge;

namespace Fomoxa.Relay.Transports
{
    public sealed class RelayPartyMember
    {
        internal RelayPartyMember(PartyMember member)
        {
            Name = member.Name;
            UserId = member.UserId;
            IsLeader = member.Leader;
            IsYou = member.You;
        }

        public string Name { get; }

        public string UserId { get; }

        public bool IsLeader { get; }

        public bool IsYou { get; }
    }
}
