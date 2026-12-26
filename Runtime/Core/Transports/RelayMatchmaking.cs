using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Fomoxa.Relay.Edge;

namespace Fomoxa.Relay.Transports
{
    public enum MatchmakingState
    {
        Idle,
        Searching,
        Entering,
    }

    public sealed class RelayMatchmaking
    {
        public const string DefaultQueue = "default";

        private readonly RelayRooms rooms;

        internal RelayMatchmaking(RelayRooms rooms)
        {
            this.rooms = rooms;
        }

        public event Action<RelayRoom>? MatchFound;

        public MatchmakingState State => rooms.Match switch
        {
            null => MatchmakingState.Idle,
            { Started: false } => MatchmakingState.Searching,
            _ => MatchmakingState.Entering,
        };

        public TimeSpan Waited => rooms.Match == null ? TimeSpan.Zero : rooms.Now - rooms.Match.Since;

        public Task<RelayRoom> Enqueue(string queue = DefaultQueue, IEnumerable<RoomProperty>? attributes = null, bool asPlayer = true, CancellationToken cancellation = default)
        {
            if (string.IsNullOrEmpty(queue))
            {
                throw new ArgumentException("matchmaking needs the name of a queue", nameof(queue));
            }

            var ticket = new EnqueueRequest { Queue = queue, Attributes = attributes?.ToList() ?? new List<RoomProperty>() };
            return rooms.FindMatch(ticket, asPlayer, "", cancellation);
        }

        internal void Announce(RelayRoom room) => MatchFound?.Invoke(room);
    }
}
