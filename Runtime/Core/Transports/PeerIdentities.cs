using System.Collections.Generic;
using Fomoxa.Networking;

namespace Fomoxa.Relay.Transports
{
    internal sealed class PeerIdentities : IServerAuthenticator
    {
        private readonly IServerAuthenticator? game;
        private readonly RelayPeerIdentity own;
        private readonly Dictionary<ulong, RelayPeerIdentity> known = new Dictionary<ulong, RelayPeerIdentity>();

        public PeerIdentities(IServerAuthenticator? game, RelayPeerIdentity own)
        {
            this.game = game;
            this.own = own;
        }

        public void RegisterServer(ServerAuthentication server) => game?.RegisterServer(server);

        public void OnServerAuthenticating(ServerAuthenticationContext context)
        {
            known[context.PeerId] = RelayPeerIdentity.TryRead(context.ConnectionData, out RelayPeerIdentity player) ? player : own;
            if (game == null)
            {
                context.Accept();
            }
            else
            {
                game.OnServerAuthenticating(context);
            }
        }

        public RelayPeerIdentity? Of(ulong peerId) => known.TryGetValue(peerId, out RelayPeerIdentity player) ? player : (RelayPeerIdentity?)null;

        public void LeaveTo(ServerManager server)
        {
            if (server.Authenticator == this)
            {
                server.Authenticator = game;
            }
        }
    }
}
