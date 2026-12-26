using System;
using Fomoxa.Relay.Wire;

namespace Fomoxa.Relay.Transports
{
    public readonly struct RelayPeerIdentity
    {
        internal RelayPeerIdentity(string deviceId, string userId)
        {
            DeviceId = deviceId;
            UserId = userId;
        }

        public string DeviceId { get; }

        public string UserId { get; }

        public static bool TryRead(ReadOnlyMemory<byte> connectionData, out RelayPeerIdentity identity)
        {
            identity = default;
            if (!RelayWire.TryReadControl(connectionData.Span, out object? control) || !(control is PeerJoined joined))
            {
                return false;
            }

            identity = new RelayPeerIdentity(joined.DeviceId, joined.UserId);
            return true;
        }
    }
}
