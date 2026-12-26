using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Fomoxa.Networking;
using Fomoxa.Networking.Sessions;
using Fomoxa.Relay.Edge;

namespace Fomoxa.Relay.Transports
{
    public sealed class RelayRooms : IDisposable
    {
        internal static readonly TimeSpan MatchGrantLifetime = TimeSpan.FromSeconds(15);
        internal static readonly TimeSpan ReasonPatience = TimeSpan.FromSeconds(2);

        private readonly RelayTransportFactory factory;
        private readonly RelayTransportRunner runner;
        private readonly Func<(ServerManager Server, ClientManager Client)> managers;
        private RoomEntry? pending;
        private RelayRoom? joined;

        public RelayRooms(RelayTransportFactory factory, RelayTransportRunner runner, Func<(ServerManager Server, ClientManager Client)> managers)
        {
            this.factory = factory ?? throw new ArgumentNullException(nameof(factory));
            this.runner = runner ?? throw new ArgumentNullException(nameof(runner));
            this.managers = managers ?? throw new ArgumentNullException(nameof(managers));
            Matchmaking = new RelayMatchmaking(this);
            HostChange = new RelayHostChange(factory, managers);
            Party = new RelayParty(factory, this);
            runner.Settles = Settle;
            runner.OnRoomOpened += room => Enter(RelayRole.Host, room);
            runner.OnRoomEntered += room =>
            {
                joined = room;
                Enter(RelayRole.Client, room);
            };
            runner.OnError += Follow;
        }

        public RelayMatchmaking Matchmaking { get; }

        public RelayHostChange HostChange { get; }

        public RelayParty Party { get; }

        public RelayRoom? CurrentRoom => factory.Room ?? (managers() is { Server: { State: ServerState.Stopped }, Client: { State: ConnectionState.Started } } ? joined : null);

        internal RoomEntry? Match => pending?.IsMatch == true ? pending : null;

        internal TimeSpan Now => factory.Now;

        internal bool IsFree
        {
            get
            {
                (ServerManager server, ClientManager client) = managers();
                return pending == null && server.State == ServerState.Stopped && client.State == ConnectionState.Stopped;
            }
        }

        public Task<RelayRoom> CreateRoom(RoomOptions? options = null, bool asPlayer = true, CancellationToken cancellation = default)
        {
            if (!factory.Settings.CanHost)
            {
                throw new PlatformNotSupportedException("a game in a browser cannot host a room; create the room in another build of the game and join it here");
            }

            HostChange.RequireFunctions();
            RoomOptions wanted = options ?? factory.Settings.Room;
            var request = new CreateRoomRequest { RoomToken = factory.Settings.RoomToken, Region = factory.Settings.Region, Options = wanted, HostChange = factory.Settings.KeepRoomWhenHostLeaves };
            return Begin(
                RelayRole.Host,
                asPlayer,
                cancellation,
                token => factory.Edge.CreateRoom(request, token),
                (entry, created) => StartHost(entry, created, wanted));
        }

        public Task<RelayRoom> JoinRoom(string roomCode, CancellationToken cancellation = default)
        {
            if (string.IsNullOrEmpty(roomCode))
            {
                throw new ArgumentException("joining a room needs its room code", nameof(roomCode));
            }

            return Begin(RelayRole.Client, true, cancellation, token => factory.Join(roomCode, token), StartClient);
        }

        public Task<RelayRoom> JoinInvitation(string text, CancellationToken cancellation = default)
        {
            bool isInvitation = RelayInvitation.TryRead(text, out RelayInvitation? invitation);
            if (isInvitation && !invitation!.IsToParty)
            {
                return JoinRoom(invitation.RoomId, cancellation);
            }

            string reason = isInvitation ? "this invitation is to a party, not to a room" : "the invitation is not valid";
            return Task.FromException<RelayRoom>(new RelayException(new RelayError(RelayErrorCode.InvalidRequest, reason)));
        }

        public Task<RelayRoom> QuickJoin(string filter = "", RoomOptions? create = null, bool asPlayer = true, CancellationToken cancellation = default)
        {
            RoomOptions? wanted = factory.Settings.CanHost ? create : null;
            if (wanted != null)
            {
                HostChange.RequireFunctions();
            }

            var request = new QuickJoinRequest
            {
                Region = factory.Settings.Region,
                Filter = filter,
                Create = wanted != null,
                RoomToken = wanted == null ? "" : factory.Settings.RoomToken,
                Options = wanted ?? new RoomOptions(),
                HostChange = wanted != null && factory.Settings.KeepRoomWhenHostLeaves,
            };
            return Begin(
                RelayRole.Client,
                asPlayer,
                cancellation,
                token => factory.Edge.QuickJoin(request, token),
                (entry, found) => StartFound(entry, found, request.Options));
        }

        public Task<ListRoomsResponse> ListRooms(string filter = "", ushort pageSize = 0, string after = "", CancellationToken cancellation = default)
        {
            var request = new ListRoomsRequest { Region = factory.Settings.Region, Filter = filter, PageSize = pageSize, After = after };
            return factory.Edge.ListRooms(request, cancellation);
        }

        public Task SetRoomProperties(RoomOptions options, CancellationToken cancellation = default)
        {
            if (options == null)
            {
                throw new ArgumentNullException(nameof(options));
            }

            RelayRoom room = factory.Room ?? throw NoOpenRoom();
            var request = new SetRoomPropertiesRequest
            {
                RoomId = room.RoomId,
                HostKey = room.HostKey,
                Name = options.Name,
                Visible = options.Visible,
                Open = options.Open,
                Properties = options.Properties,
                FilteredKeys = options.FilteredKeys,
            };
            Task<SetRoomPropertiesResponse> change = factory.Edge.SetRoomProperties(request, cancellation);
            factory.Host?.Follow(change, options);
            return change;
        }

        public void LeaveRoom()
        {
            (ServerManager server, ClientManager client) = managers();
            RoomEntry? entry = pending;
            pending = null;
            client.StopConnection();
            server.StopConnection();
            entry?.Cancel();
            HostChange.End(null);
        }

        public void CloseRoom()
        {
            RelayListener host = factory.Host ?? throw NoOpenRoom();
            host.EndWithItsHost();
            LeaveRoom();
        }

        public bool Ban(ulong peerId)
        {
            RelayListener host = factory.Host ?? throw NoOpenRoom();
            (ServerManager server, ClientManager client) = managers();
            return peerId != client.LocalPeerId && host.Ban(() => server.Disconnect(peerId));
        }

        public void Tick()
        {
            HostChange.Tick();
            Party.Tick();
            RoomEntry? entry = pending;
            if (entry == null)
            {
                return;
            }

            if (entry.Return != null)
            {
                Tick(entry, entry.Return);
            }
            else if (entry.Cancellation.IsCancellationRequested)
            {
                Abandon(entry);
            }
            else if (!entry.Started)
            {
                StartWhenAnswered(entry);
            }
            else if (entry.WasStoppedByCore && entry.LastError == null)
            {
                Abandon(entry);
            }
            else if (entry.WasStoppedByCore || entry.IsOverdue(factory.Now))
            {
                runner.Raise(new RelayTransportError(entry.Role, entry.LastError!, true));
            }
        }

        public void Dispose()
        {
            Party.Dispose();
            RoomEntry? entry = pending;
            pending = null;
            entry?.Cancel();
        }

        internal void RequireReadyForMatch(Task<RelayRoom>? replaced)
        {
            if (factory.Settings.CanHost)
            {
                HostChange.RequireFunctions();
            }

            if (pending != null && (pending.Started || pending.Entered != replaced))
            {
                throw AlreadyEntering();
            }

            (ServerManager server, ClientManager client) = managers();
            RequireNoRoom(server, client);
        }

        internal void StopMatch(Task<RelayRoom> match, RelayError reason)
        {
            RoomEntry? entry = pending;
            if (entry == null || entry.Started || entry.Entered != match)
            {
                return;
            }

            pending = null;
            entry.Stop(new RelayException(reason));
        }

        internal Task<RelayRoom> FindMatch(EnqueueRequest request, bool asPlayer, string partyId, CancellationToken cancellation)
        {
            RelayTransportSettings settings = factory.Settings;
            if (settings.CanHost)
            {
                HostChange.RequireFunctions();
            }

            request.RoomToken = settings.CanHost ? settings.RoomToken : "";
            request.CanHost = settings.CanHost;
            request.HostChange = settings.CanHost && settings.KeepRoomWhenHostLeaves;
            request.Device = (byte)settings.Device;
            Task<RelayRoom> entered = Begin(
                RelayRole.Client,
                asPlayer,
                cancellation,
                token => factory.Edge.FindMatch(request, settings.Region, token),
                StartMatch);
            pending!.IsMatch = true;
            pending.PartyId = partyId;
            return entered;
        }

        private static InvalidOperationException AlreadyEntering() =>
            new InvalidOperationException("the game is already entering a room; wait for that call or call LeaveRoom first");

        private static InvalidOperationException NoOpenRoom() =>
            new InvalidOperationException("this game is not the host of an open room");

        private static void RequireNoRoom(ServerManager server, ClientManager client)
        {
            if (server.State != ServerState.Stopped || client.State != ConnectionState.Stopped)
            {
                throw new InvalidOperationException("the game is already in a room or connected; call LeaveRoom first");
            }
        }

        private Task<RelayRoom> Begin<T>(RelayRole role, bool asPlayer, CancellationToken cancellation, Func<CancellationToken, Task<T>> ask, Action<RoomEntry, T> start)
        {
            if (pending != null)
            {
                throw AlreadyEntering();
            }

            (ServerManager server, ClientManager client) = managers();
            RequireNoRoom(server, client);
            client.StopConnection();
            var entry = new RoomEntry(role, server, client, asPlayer, factory.Now, cancellation);
            Task<T> answer = ask(entry.Cancellation);
            entry.Answer = answer;
            entry.Start = () => start(entry, answer.Result);
            pending = entry;
            return entry.Entered;
        }

        private void StartWhenAnswered(RoomEntry entry)
        {
            if (!entry.Answer.IsCompleted)
            {
                return;
            }

            RelayError? refused = entry.Answer.Status == TaskStatus.RanToCompletion ? null : RelayErrors.Of(entry.Answer);
            if (refused?.Code == RelayErrorCode.PartySearchStopped)
            {
                StopWhenThePartyKnowsWhy(entry, refused);
                return;
            }

            entry.Started = true;
            if (refused != null)
            {
                runner.Raise(new RelayTransportError(entry.Role, refused, true));
                return;
            }

            try
            {
                entry.Start();
            }
            catch (Exception error)
            {
                pending = null;
                entry.Fail(error);
            }
            finally
            {
                factory.ForgetPrepared();
            }
        }

        private void StopWhenThePartyKnowsWhy(RoomEntry entry, RelayError refused)
        {
            entry.RefusedAt ??= factory.Now;
            if (Party.IsSearchingFor(entry.Entered) && factory.Now < entry.RefusedAt + ReasonPatience)
            {
                return;
            }

            pending = null;
            entry.Fail(new RelayException(refused));
        }

        private void StartFound(RoomEntry entry, QuickJoinResponse found, RoomOptions options)
        {
            if (found.Created)
            {
                entry.Role = RelayRole.Host;
                var created = new CreateRoomResponse
                {
                    RoomId = found.RoomId,
                    RoomCode = found.RoomCode,
                    NodeAddress = found.NodeAddress,
                    NodePort = found.NodePort,
                    NodeWebSocketUrl = found.NodeWebSocketUrl,
                    Grant = found.Grant,
                    HostKey = found.HostKey,
                };
                StartHost(entry, created, options);
                return;
            }

            StartClient(entry, new JoinRoomResponse
            {
                RoomId = found.RoomId,
                RoomCode = found.RoomCode,
                NodeAddress = found.NodeAddress,
                NodePort = found.NodePort,
                NodeWebSocketUrl = found.NodeWebSocketUrl,
                Grant = found.Grant,
            });
        }

        private void StartMatch(RoomEntry entry, MatchFound found)
        {
            entry.Renew(factory.Now);
            entry.Role = found.Host ? RelayRole.Host : RelayRole.Client;
            HostChange.Remember(found.RoomId, entry.PartyId);
            Matchmaking.Announce(new RelayRoom(found.RoomId, found.RoomCode, found.HostKey));
            if (pending != entry)
            {
                return;
            }

            RequireNoRoom(entry.Server, entry.Client);
            if (found.Host)
            {
                var created = new CreateRoomResponse
                {
                    RoomId = found.RoomId,
                    RoomCode = found.RoomCode,
                    NodeAddress = found.NodeAddress,
                    NodePort = found.NodePort,
                    NodeWebSocketUrl = found.NodeWebSocketUrl,
                    Grant = found.Grant,
                    HostKey = found.HostKey,
                };
                StartHost(entry, created, null, factory.Now + MatchGrantLifetime);
                return;
            }

            StartClient(entry, new JoinRoomResponse
            {
                RoomId = found.RoomId,
                RoomCode = found.RoomCode,
                NodeAddress = found.NodeAddress,
                NodePort = found.NodePort,
                NodeWebSocketUrl = found.NodeWebSocketUrl,
                Grant = found.Grant,
            });
        }

        private void StartHost(RoomEntry entry, CreateRoomResponse created, RoomOptions? options, TimeSpan? grantEndsAt = null, bool isTakenOver = false)
        {
            factory.Prepare(created, options, grantEndsAt, isTakenOver);
            entry.Server.StartConnection(0);
        }

        private void StartClient(RoomEntry entry, JoinRoomResponse joined)
        {
            RequireNoRoom(entry.Server, entry.Client);
            factory.Prepare(joined);
            entry.Client.StartConnection(joined.RoomId, 0);
        }

        private void Enter(RelayRole role, RelayRoom room)
        {
            RoomEntry? entry = pending;
            if (entry == null || !entry.Started || entry.Role != role || entry.WasStoppedByCore)
            {
                return;
            }

            if (role == RelayRole.Host && entry.AsPlayer && entry.Client.State == ConnectionState.Stopped)
            {
                entry.Client.StartConnection(room.RoomId, 0);
            }

            pending = null;
            entry.Complete(room);
            if (entry.Return != null)
            {
                HostChange.End(room);
            }
        }

        private bool Settle(RelayTransportError error)
        {
            RoomEntry? entry = pending;
            if (entry?.Return != null)
            {
                Settle(entry, error);
                return true;
            }

            bool lostItsHost = error.Role == RelayRole.Client
                ? error.Error.Code == RelayErrorCode.HostChanging
                : error.Error.Code == RelayErrorCode.Disconnected && factory.Settings.KeepRoomWhenHostLeaves;
            if (entry != null || error.Room == null || !error.IsFinal || !lostItsHost)
            {
                return false;
            }

            (ServerManager server, ClientManager client) = managers();
            entry = new RoomEntry(RelayRole.Client, server, client, true, factory.Now, CancellationToken.None);
            entry.Return = new RoomReturn(factory, error.Room.RoomId, error.Role == RelayRole.Client && HostChange.MayTakeOver, entry.Cancellation);
            pending = entry;
            HostChange.Begin();
            client.StopConnection();
            server.StopConnection();
            return true;
        }

        private void Settle(RoomEntry entry, RelayTransportError error)
        {
            bool isOver = error.IsFinal || error.Error.Code == RelayErrorCode.HostChanging;
            if (!entry.Started || !isOver)
            {
                return;
            }

            if (error.Role == RelayRole.Client && !EdgeRetry.Allows(error.Error.Code))
            {
                GiveUp(entry, error.Error);
            }
            else
            {
                AskAgain(entry);
            }
        }

        private void Tick(RoomEntry entry, RoomReturn way)
        {
            if (!entry.Started)
            {
                way.Tick();
                if (way.Error != null)
                {
                    GiveUp(entry, way.Error);
                }
                else if (way.Claimed != null || way.Joined != null)
                {
                    Start(entry, way);
                }
            }
            else if (entry.WasStoppedByCore)
            {
                AskAgain(entry);
            }
            else if (entry.Role == RelayRole.Host && factory.Listener!.TryTakeState(out byte[]? state))
            {
                RestoreGame(entry, way, state);
            }
        }

        private void Start(RoomEntry entry, RoomReturn way)
        {
            entry.Started = true;
            entry.Role = way.Claimed != null ? RelayRole.Host : RelayRole.Client;
            try
            {
                if (way.Claimed != null)
                {
                    StartHost(entry, way.Claimed, null, factory.Now + RoomReturn.ClaimLifetime, true);
                }
                else
                {
                    StartClient(entry, way.Joined!);
                }
            }
            finally
            {
                factory.ForgetPrepared();
            }
        }

        private void RestoreGame(RoomEntry entry, RoomReturn way, byte[]? state)
        {
            try
            {
                if (state != null)
                {
                    HostChange.Restore!(state);
                }

                factory.Listener!.FinishRestoring();
            }
            catch
            {
                way.StopHosting();
                AskAgain(entry);
                throw;
            }
        }

        private void AskAgain(RoomEntry entry)
        {
            entry.Started = false;
            entry.Client.StopConnection();
            entry.Server.StopConnection();
            entry.Return!.AskAgain();
        }

        private void GiveUp(RoomEntry entry, RelayError error)
        {
            pending = null;
            entry.Client.StopConnection();
            entry.Server.StopConnection();
            entry.Fail(new RelayException(error));
            HostChange.End(null);
            runner.Raise(new RelayTransportError(RelayRole.Client, error, true));
        }

        private void Follow(RelayTransportError error)
        {
            RoomEntry? entry = pending;
            if (entry == null || !entry.Started || entry.Role != error.Role)
            {
                return;
            }

            entry.LastError = error.Error;
            if (error.IsFinal)
            {
                pending = null;
                entry.Fail(new RelayException(error.Error));
            }
        }

        private void Abandon(RoomEntry entry)
        {
            pending = null;
            if (entry.Started && entry.Role == RelayRole.Host)
            {
                entry.Server.StopConnection();
            }
            else if (entry.Started)
            {
                entry.Client.StopConnection();
            }

            entry.Cancel();
        }
    }
}
