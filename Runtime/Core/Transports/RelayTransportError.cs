namespace Fomoxa.Relay.Transports
{
    public enum RelayRole
    {
        Host,
        Client,
    }

    public sealed class RelayTransportError
    {
        internal RelayTransportError(RelayRole role, RelayError error, bool isFinal, RelayRoom? room = null)
        {
            Role = role;
            Error = error;
            IsFinal = isFinal;
            Room = room;
        }

        public RelayRole Role { get; }

        public RelayError Error { get; }

        public bool IsFinal { get; }

        internal RelayRoom? Room { get; }

        public override string ToString() => $"{Role}: {Error}";
    }
}
