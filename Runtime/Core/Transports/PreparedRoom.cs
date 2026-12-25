using System;
using Fomoxa.Relay.Edge;

namespace Fomoxa.Relay.Transports
{
    internal sealed class PreparedRoom
    {
        public PreparedRoom(CreateRoomResponse created, RoomOptions? options, TimeSpan? grantEndsAt)
        {
            Created = created;
            Options = options;
            GrantEndsAt = grantEndsAt;
        }

        public CreateRoomResponse Created { get; }

        public RoomOptions? Options { get; }

        public TimeSpan? GrantEndsAt { get; }
    }
}
