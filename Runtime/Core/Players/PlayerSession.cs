using System;
using Fomoxa.Relay.Edge;

namespace Fomoxa.Relay
{
    public sealed class PlayerSession
    {
        private const int KeyBytes = 32;

        private readonly IPlayerKeyStore? keys;
        private byte[]? key;
        private byte[] ticket = Array.Empty<byte>();
        private TimeSpan ticketEndsAt;

        public PlayerSession(string appId, IPlayerKeyStore? keys = null)
        {
            AppId = appId;
            this.keys = keys;
        }

        public string AppId { get; }

        internal RelayPlayer? Current { get; private set; }

        internal string UserId => Current?.UserId ?? "";

        internal byte[] TicketAt(TimeSpan now) => now < ticketEndsAt ? ticket : Array.Empty<byte>();

        internal byte[] LoadKey()
        {
            key ??= keys?.Load(AppId);
            return key?.Length == KeyBytes ? key : Array.Empty<byte>();
        }

        internal RelayPlayer Accept(SignInResponse signedIn, TimeSpan now)
        {
            if (signedIn.DeviceKey.Length > 0)
            {
                keys?.Save(AppId, signedIn.DeviceKey);
                key = signedIn.DeviceKey;
            }

            KeepTicket(signedIn.Ticket, signedIn.TicketLifetimeMs, now);
            return Current = new RelayPlayer(signedIn.UserId, signedIn.Providers);
        }

        internal RelayPlayer Relink(LinkedProviders linked, TimeSpan now)
        {
            KeepTicket(linked.Ticket, linked.TicketLifetimeMs, now);
            return Current = new RelayPlayer(UserId, linked.Providers);
        }

        internal void ForgetTicket() => ticket = Array.Empty<byte>();

        internal void SignOut(bool forgetPlayer)
        {
            Current = null;
            ForgetTicket();
            if (forgetPlayer)
            {
                key = null;
                keys?.Delete(AppId);
            }
        }

        private void KeepTicket(byte[] issued, uint lifetimeMs, TimeSpan now)
        {
            ticket = issued;
            ticketEndsAt = now + TimeSpan.FromMilliseconds(lifetimeMs);
        }
    }
}
