namespace Fomoxa.Relay.Transports
{
    public enum RelayRole
    {
        Host,
        Client,
    }

    public sealed class RelayTransportError
    {
        internal RelayTransportError(RelayRole role, RelayError error, bool isFinal)
        {
            Role = role;
            Error = error;
            IsFinal = isFinal;
        }

        public RelayRole Role { get; }

        public RelayError Error { get; }

        public bool IsFinal { get; }

        public override string ToString() => $"{Role}: {Error}";
    }
}
