using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Fomoxa.Net.Transports;
using Fomoxa.Relay.Edge;
using Fomoxa.Relay.Wire;

namespace Fomoxa.Relay.Transports
{
    internal sealed class RelayListener : IListenerTransport
    {
        public static readonly TimeSpan SilenceLimit = TimeSpan.FromSeconds(15);
        public static readonly TimeSpan WatchedHostSilenceLimit = TimeSpan.FromSeconds(8);
        public static readonly TimeSpan FarewellLimit = TimeSpan.FromSeconds(0.5);

        private readonly RelayTransportFactory factory;
        private readonly CancellationTokenSource cancellation = new CancellationTokenSource();
        private readonly Dictionary<ushort, RelayPeerTransport> peers = new Dictionary<ushort, RelayPeerTransport>();
        private readonly Queue<RelayPeerTransport> arrivals = new Queue<RelayPeerTransport>();
        private readonly HashSet<ushort> gone = new HashSet<ushort>();
        private readonly Dictionary<ushort, object> removals = new Dictionary<ushort, object>();
        private readonly HashSet<ushort> unsent = new HashSet<ushort>();
        private readonly HashSet<string> banned = new HashSet<string>(StringComparer.Ordinal);
        private readonly PreparedRoom? prepared;
        private readonly bool mayChangeHosts;
        private Task<CreateRoomResponse>? call;
        private NodeLink? link;
        private RelayRoom? room;
        private RoomDescription? description;
        private TimeSpan nextTry;
        private int failures;
        private bool opened;
        private bool finished;
        private bool bansNext;
        private bool stateTaken;
        private bool restored;
        private bool endsWithItsHost;

        public RelayListener(RelayTransportFactory factory, PreparedRoom? prepared)
        {
            this.factory = factory;
            this.prepared = prepared;
            mayChangeHosts = factory.Settings.KeepRoomWhenHostLeaves;
            call = prepared == null ? null : Task.FromResult(prepared.Created);
            nextTry = factory.Now;
        }

        internal bool OutlivesItsHost => mayChangeHosts && !endsWithItsHost;

        internal bool HasPlayers => peers.Count > 0;

        internal string PreparedRoomId => prepared?.Created.RoomId ?? "";

        private bool IsTakenOver => prepared?.IsTakenOver == true;

        private RoomOptions WantedOptions => prepared?.Options ?? factory.Settings.Room;

        public AcceptOutcome Accept()
        {
            if (arrivals.Count == 0 && !finished)
            {
                Advance();
            }

            while (arrivals.Count > 0)
            {
                RelayPeerTransport arrival = arrivals.Dequeue();
                if (!arrival.HasLeft)
                {
                    return AcceptOutcome.Accepted(arrival);
                }
            }

            return AcceptOutcome.Pending;
        }

        public void Dispose()
        {
            if (finished)
            {
                return;
            }

            cancellation.Cancel();
            WaitUntilSaved();
            link?.Leave(OutlivesItsHost ? RelayErrorCode.HostChanging : RelayErrorCode.RoomClosed);
            link?.CloseGracefully();
            End();
        }

        internal SendOutcome Send(ushort peer, ReadOnlySpan<byte> payload) => link?.Send(peer, payload) ?? SendOutcome.Closed;

        internal void Kick(ushort peer)
        {
            if (!peers.Remove(peer, out RelayPeerTransport? removed))
            {
                return;
            }

            if (bansNext && removed.DeviceId.Length > 0)
            {
                bansNext = false;
                banned.Add(removed.DeviceId);
                Remove(peer, new Ban { DeviceId = removed.DeviceId });
                return;
            }

            Remove(peer, new Kick { Peer = peer });
        }

        internal void Follow(Task change, RoomOptions wanted) => description?.Follow(change, wanted);

        internal void Keep(byte[] state) => link?.Backup.Save(state);

        internal void EndWithItsHost() => endsWithItsHost = true;

        internal bool TryTakeState(out byte[]? state)
        {
            state = null;
            if (stateTaken || link?.Backup.IsLoaded != true)
            {
                return false;
            }

            stateTaken = true;
            state = link.Backup.Loaded;
            return true;
        }

        internal void FinishRestoring() => restored = true;

        internal bool Ban(Action disconnect)
        {
            bansNext = true;
            try
            {
                disconnect();
                return !bansNext;
            }
            finally
            {
                bansNext = false;
            }
        }

        private void Advance()
        {
            if (link == null)
            {
                Ask();
                return;
            }

            SendRemovals();
            link.Tick();
            while (link.TryReceive(out RelayHeader header, out ReadOnlySpan<byte> body))
            {
                Read(header, body);
            }

            link.GiveUpWhenSilent();
            if (link.Error != null)
            {
                Lose(link.Error);
            }
            else if (link.IsOpen && link.Silence >= (mayChangeHosts ? WatchedHostSilenceLimit : SilenceLimit))
            {
                Lose(new RelayError(RelayErrorCode.Disconnected));
            }
            else if (!link.IsOpen && GrantIsOver(factory.Now))
            {
                Lose(new RelayError(RelayErrorCode.Unreachable));
            }
            else if (link.IsOpen && !opened && IsReady(link))
            {
                opened = true;
                description ??= new RoomDescription(WantedOptions);
                factory.Open(room!, this);
            }
        }

        private bool IsReady(NodeLink open)
        {
            if (!IsTakenOver)
            {
                return true;
            }

            if (restored)
            {
                open.Backup.SayReady();
            }
            else
            {
                open.Backup.Load();
            }

            return open.Backup.IsReady;
        }

        private void WaitUntilSaved()
        {
            var waited = Stopwatch.StartNew();
            while (link != null && !link.Backup.IsSaved && link.Error == null && OutlivesItsHost && waited.Elapsed < FarewellLimit)
            {
                link.Tick();
                while (link.TryReceive(out _, out _))
                {
                }

                Thread.Sleep(1);
            }
        }

        private void Ask()
        {
            if (call == null)
            {
                if (factory.Now < nextTry)
                {
                    return;
                }

                call = prepared?.GrantEndsAt == null ? CreateRoom() : Task.FromResult(prepared.Created);
            }

            if (!call.IsCompleted)
            {
                return;
            }

            Task<CreateRoomResponse> answered = call;
            call = null;
            if (answered.Status != TaskStatus.RanToCompletion)
            {
                Lose(RelayErrors.Of(answered));
                return;
            }

            CreateRoomResponse created = answered.Result;
            room = new RelayRoom(created.RoomId, created.RoomCode, created.HostKey);
            link = factory.Link(new NodeAddress(created.NodeAddress, created.NodePort, created.NodeWebSocketUrl, created.Grant), RelayRole.Host, mayChangeHosts ? NodeLink.WatchedHostPingInterval : NodeLink.PingInterval);
        }

        private Task<CreateRoomResponse> CreateRoom()
        {
            RelayTransportSettings settings = factory.Settings;
            var request = new CreateRoomRequest { RoomToken = settings.RoomToken, Region = settings.Region, Options = description?.Current ?? WantedOptions, HostChange = mayChangeHosts };
            return factory.Edge.CreateRoom(request, cancellation.Token);
        }

        private bool GrantIsOver(TimeSpan at) => at >= prepared?.GrantEndsAt;

        private bool Reopens(RelayError error) =>
            opened && error.Code == RelayErrorCode.Disconnected && factory.Settings.ReopenLostRoom && prepared?.GrantEndsAt == null;

        private void Lose(RelayError error)
        {
            RelayRoom? lost = room;
            if (Reopens(error))
            {
                CloseRoom();
                opened = false;
                failures = 0;
            }

            TimeSpan again = factory.Now + EdgeRetry.Delay(failures++, factory.Settings.Jitter(), error.RetryAfter);
            bool isFinal = opened || !EdgeRetry.Allows(error.Code) || GrantIsOver(again);
            if (isFinal)
            {
                End();
            }
            else
            {
                link = null;
                nextTry = again;
            }

            factory.Report(RelayRole.Host, error, isFinal, lost);
        }

        private void End()
        {
            finished = true;
            CloseRoom();
        }

        private void CloseRoom()
        {
            link?.Dispose();
            link = null;
            foreach (RelayPeerTransport peer in peers.Values)
            {
                peer.Leave();
            }

            peers.Clear();
            gone.Clear();
            removals.Clear();
            unsent.Clear();
            factory.Close(room);
            room = null;
        }

        private void Remove(ushort peer, object removal)
        {
            removals[peer] = removal;
            unsent.Add(peer);
        }

        private void SendRemovals()
        {
            foreach (ushort peer in unsent)
            {
                if (removals.TryGetValue(peer, out object? removal))
                {
                    link!.SendControl(removal);
                }
            }

            unsent.Clear();
        }

        private void Read(RelayHeader header, ReadOnlySpan<byte> body)
        {
            if (header.Kind == RelayMessageKind.Data)
            {
                if (peers.TryGetValue(header.Peer, out RelayPeerTransport? peer))
                {
                    peer.Deliver(body);
                }
                else if (removals.ContainsKey(header.Peer))
                {
                    unsent.Add(header.Peer);
                }

                return;
            }

            RelayWire.TryReadControl(body, out object? control);
            switch (control)
            {
                case PeerJoined joined:
                    Join(joined);
                    break;
                case PeerLeft left:
                    Leave(left.Peer);
                    break;
            }
        }

        private void Join(PeerJoined joined)
        {
            if (peers.ContainsKey(joined.Peer) || removals.ContainsKey(joined.Peer) || gone.Contains(joined.Peer))
            {
                return;
            }

            if (banned.Contains(joined.DeviceId))
            {
                Remove(joined.Peer, new Ban { DeviceId = joined.DeviceId });
                return;
            }

            var peer = new RelayPeerTransport(this, joined);
            peers.Add(joined.Peer, peer);
            arrivals.Enqueue(peer);
        }

        private void Leave(ushort peer)
        {
            gone.Add(peer);
            removals.Remove(peer);
            if (peers.TryGetValue(peer, out RelayPeerTransport? left))
            {
                peers.Remove(peer);
                left.Leave();
            }
        }
    }
}
