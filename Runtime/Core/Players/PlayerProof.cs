using System;
using System.Text;

namespace Fomoxa.Relay
{
    public sealed class PlayerProof
    {
        public const string SteamIdentity = "fomoxa-relay";

        private PlayerProof(string provider, byte[] credential, string nonce)
        {
            if (string.IsNullOrEmpty(provider))
            {
                throw new ArgumentException("name a login provider of the app; see Sign-in on the Fomoxa dashboard", nameof(provider));
            }

            Provider = provider;
            Credential = credential;
            Nonce = nonce;
        }

        public string Provider { get; }

        internal byte[] Credential { get; }

        internal string Nonce { get; }

        public static PlayerProof SteamTicket(byte[] ticket, string provider = "steam")
        {
            if (ticket == null || ticket.Length == 0)
            {
                throw new ArgumentException("pass the ticket that Steam gave the game", nameof(ticket));
            }

            return new PlayerProof(provider, (byte[])ticket.Clone(), "");
        }

        public static PlayerProof IdToken(string provider, string token, string nonce = "")
        {
            if (string.IsNullOrEmpty(token))
            {
                throw new ArgumentException("pass the ID token that the provider gave the game", nameof(token));
            }

            return new PlayerProof(provider, Encoding.UTF8.GetBytes(token), nonce ?? "");
        }

        public override string ToString() => Provider;
    }
}
