using System;
using System.Runtime.ExceptionServices;
using Fomoxa.Networking;
using Fomoxa.Networking.Sessions;

namespace Fomoxa.Relay.Transports
{
    public sealed class RelayHostChange
    {
        public const int MaxStateBytes = Wire.RelayWire.MaxBackupBytes;
        internal static readonly TimeSpan SaveInterval = TimeSpan.FromSeconds(5);

        private readonly RelayTransportFactory factory;
        private readonly Func<(ServerManager Server, ClientManager Client)> managers;
        private RelayListener? saved;
        private TimeSpan savesAt;
        private PeerIdentities? identities;
        private ServerManager? server;
        private ExceptionDispatchInfo? lastSaveFailure;
        private (string RoomId, string PartyId) match = ("", "");

        internal RelayHostChange(RelayTransportFactory factory, Func<(ServerManager Server, ClientManager Client)> managers)
        {
            this.factory = factory;
            this.managers = managers;
            factory.OnListening += Listen;
        }

        public event Action? HostLost;

        public event Action<RelayRoom>? Returned;

        public Func<byte[]>? Save { get; set; }

        public Action<byte[]>? Restore { get; set; }

        public bool IsChanging { get; private set; }

        internal bool MayTakeOver => factory.Settings is { KeepRoomWhenHostLeaves: true, CanHost: true } && Save != null && Restore != null;

        public void SaveNow()
        {
            RelayListener? host = factory.Host;
            if (host == null || !host.OutlivesItsHost || Save == null)
            {
                return;
            }

            saved = host;
            savesAt = factory.Now + SaveInterval;
            host.Keep(Save());
        }

        public RelayPeerIdentity? IdentityOf(ulong peerId) => identities?.Of(peerId);

        internal void RequireFunctions()
        {
            if (!factory.Settings.KeepRoomWhenHostLeaves)
            {
                return;
            }

            if (factory.Settings.ReopenLostRoom)
            {
                throw new InvalidOperationException("KeepRoomWhenHostLeaves and ReopenLostRoom cannot both be on; the old host would open a second room while the others stay in the first");
            }

            if (Save == null || Restore == null)
            {
                throw new InvalidOperationException("KeepRoomWhenHostLeaves needs the functions HostChange.Save and HostChange.Restore; set both before entering a room");
            }
        }

        internal void Remember(string roomId, string partyId) => match = (roomId, partyId);

        internal void Begin()
        {
            IsChanging = true;
            HostLost?.Invoke();
        }

        internal void End(RelayRoom? room)
        {
            IsChanging = false;
            if (room != null)
            {
                Returned?.Invoke(room);
            }
        }

        internal void Tick()
        {
            ExceptionDispatchInfo? failure = lastSaveFailure;
            lastSaveFailure = null;
            failure?.Throw();
            RelayListener? host = factory.Host;
            if (host == null || !host.HasPlayers)
            {
                return;
            }

            if (saved != host)
            {
                saved = host;
                savesAt = factory.Now + SaveInterval;
            }
            else if (factory.Now >= savesAt)
            {
                SaveNow();
            }
        }

        private void Listen(RelayListener listener)
        {
            if (!listener.OutlivesItsHost)
            {
                return;
            }

            server = managers().Server;
            string partyId = match.RoomId == listener.PreparedRoomId ? match.PartyId : "";
            var own = new RelayPeerIdentity(factory.Edge.DeviceId, factory.Edge.Player.UserId, partyId);
            identities = new PeerIdentities(server.Authenticator, own);
            server.Authenticator = identities;
            server.OnServerConnectionState += Follow;
        }

        private void Follow(ServerConnectionStateArgs args)
        {
            if (args.State == ServerState.Stopping)
            {
                SaveForTheNextHost();
            }
            else if (args.State == ServerState.Stopped)
            {
                server!.OnServerConnectionState -= Follow;
                identities!.LeaveTo(server);
                identities = null;
            }
        }

        private void SaveForTheNextHost()
        {
            if (factory.Host?.HasPlayers != true)
            {
                return;
            }

            try
            {
                SaveNow();
            }
            catch (Exception failure)
            {
                lastSaveFailure = ExceptionDispatchInfo.Capture(failure);
            }
        }
    }
}
