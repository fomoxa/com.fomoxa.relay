namespace Fomoxa.Relay.Transports
{
    public sealed class RelayRoom
    {
        internal RelayRoom(string roomId, string roomCode, string hostKey)
        {
            RoomId = roomId;
            RoomCode = roomCode;
            HostKey = hostKey;
        }

        public string RoomId { get; }

        public string RoomCode { get; }

        public string HostKey { get; }

        public RelayInvitation Invitation => new RelayInvitation(RoomId);

        public bool IsHost => HostKey.Length > 0;
    }
}
