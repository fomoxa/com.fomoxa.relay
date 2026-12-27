using System;
using System.Threading;
using System.Threading.Tasks;
using Fomoxa.Net.Transports;
using Fomoxa.Networking;
using Fomoxa.Networking.Transports;
using Fomoxa.Relay.Edge;
using Fomoxa.Relay.Wire;

namespace Fomoxa.Relay.Transports
{
    public sealed class RelayTransportFactory : ITransportFactory
    {
        private readonly NodeDoors doors;
        private string? enteredAddress;
        private RelayRoom? enteredRoom;
        private PreparedRoom? preparedRoom;
        private JoinRoomResponse? preparedEntry;

        public RelayTransportFactory(EdgeClient edge, FomoxaRegistry registry, RelayTransportSettings settings)
        {
            Edge = edge ?? throw new ArgumentNullException(nameof(edge));
            Settings = settings ?? throw new ArgumentNullException(nameof(settings));
            edge.PingsOverUdp = settings.UseUdp;
            doors = new NodeDoors(
                settings.UseUdp ? settings.Udp ?? new EncryptedUdpTransportFactory(registry) : null,
                settings.WebSocket ?? new EncryptedWebSocketTransportFactory(registry, new WebSocketSettings { Tls = settings.Tls }),
                () => edge.PingsOverUdp = false);
        }

        public event Action<RelayRoom>? OnRoomOpened;

        public event Action<RelayTransportError>? OnError;

        internal event Action<RelayRoom>? OnRoomEntered;

        internal event Action<RelayListener>? OnListening;

        public RelayRoom? Room { get; private set; }

        public bool UdpBlocked => doors.UdpBlocked;

        public int FrameBudget => RelayWire.FrameBudget;

        internal RelayListener? Host { get; private set; }

        internal RelayListener? Listener { get; private set; }

        internal EdgeClient Edge { get; }

        internal RelayTransportSettings Settings { get; }

        internal TimeSpan Now => Settings.Clock();

        public IListenerTransport CreateListener(ushort port, out ushort boundPort)
        {
            boundPort = port;
            Listener = new RelayListener(this, preparedRoom);
            OnListening?.Invoke(Listener);
            return Listener;
        }

        public ITransportConnector CreateConnector(string address, ushort port)
        {
            if (string.IsNullOrEmpty(address))
            {
                throw new ArgumentException("the address of a relay connection is a room code or a room id", nameof(address));
            }

            return new RelayConnector(this, address, address == enteredAddress ? enteredRoom : null, preparedEntry);
        }

        internal Task<JoinRoomResponse> Join(string address, CancellationToken cancellation) =>
            address.StartsWith(RelayInvitation.RoomIdPrefix, StringComparison.Ordinal)
                ? Edge.JoinRoomById(new JoinRoomByIdRequest { RoomId = address }, cancellation)
                : Edge.JoinRoom(new JoinRoomRequest { RoomCode = address }, cancellation);

        internal NodeLink Link(NodeAddress node, RelayRole role, TimeSpan pingInterval) => new NodeLink(doors, node, role, Settings.Platform, Settings.OpenDirect, Settings.Clock, pingInterval);

        internal void Prepare(CreateRoomResponse created, RoomOptions? options, TimeSpan? grantEndsAt = null, bool isTakenOver = false) =>
            preparedRoom = new PreparedRoom(created, options, grantEndsAt, isTakenOver);

        internal void Prepare(JoinRoomResponse joined) => preparedEntry = joined;

        internal void ForgetPrepared()
        {
            preparedRoom = null;
            preparedEntry = null;
        }

        internal void Tick() => doors.Tick(Now);

        internal void Shutdown() => doors.Dispose();

        internal void Enter(string address, RelayRoom room)
        {
            enteredAddress = address;
            enteredRoom = room;
            OnRoomEntered?.Invoke(room);
        }

        internal void Forget(string address)
        {
            if (enteredAddress == address)
            {
                enteredAddress = null;
            }
        }

        internal void Open(RelayRoom room, RelayListener host)
        {
            Room = room;
            Host = host;
            OnRoomOpened?.Invoke(room);
        }

        internal void Close(RelayRoom? room)
        {
            if (Room == room)
            {
                Room = null;
                Host = null;
            }
        }

        internal void Report(RelayRole role, RelayError error, bool isFinal, RelayRoom? room = null) =>
            OnError?.Invoke(new RelayTransportError(role, error, isFinal, room));
    }
}
