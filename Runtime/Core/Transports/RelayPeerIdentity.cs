using System;
using Fomoxa.Relay.Wire;

namespace Fomoxa.Relay.Transports
{
    public readonly struct RelayPeerIdentity
    {
        internal RelayPeerIdentity(string deviceId, string userId, string partyId)
        {
            DeviceId = deviceId;
            UserId = userId;
            PartyId = partyId;
        }

        public string DeviceId { get; }

        public string UserId { get; }

        public string PartyId { get; }

        public static bool TryRead(ReadOnlyMemory<byte> connectionData, out RelayPeerIdentity identity)
        {
            identity = default;
            if (!RelayWire.TryReadControl(connectionData.Span, out object? control) || !(control is PeerJoined joined))
            {
                return false;
            }

            identity = new RelayPeerIdentity(joined.DeviceId, joined.UserId, joined.PartyId);
            return true;
        }
    }
}
