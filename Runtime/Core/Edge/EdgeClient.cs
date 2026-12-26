using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Fomoxa.Net;
using Fomoxa.Net.Transports;
using Fomoxa.Networking;
using Fomoxa.Networking.Transports;
using Fomoxa.Relay.Edge.Services;
using Fomoxa.Rpc;
using Fomoxa.Rpc.Net;
using FomoxaRelayEdgeCodecs;

namespace Fomoxa.Relay.Edge
{
    public sealed class EdgeClient : IDisposable
    {
        public const string AutoRegion = "Auto";
        private static readonly TimeSpan IdleTimeout = TimeSpan.FromSeconds(60);

        private readonly EdgeClientSettings settings;
        private readonly Schema schema = NetSchema.Build();
        private readonly Registry registry = Services.EdgeClient.Declare(EdgeAuthenticationClient.Registry()).Build();
        private readonly List<EdgeCall> calls = new List<EdgeCall>();
        private readonly RegionFinder regions;
        private EdgeCall<AboutRequest, AboutResponse>? about;
        private SignInCall? renewal;
        private string connectedUserId = "";
        private ITransportConnector? connector;
        private RpcConnection? connection;
        private TimeSpan connectingSince;
        private TimeSpan idleSince;
        private bool stalled;
        private bool disposed;

        public EdgeClient(EdgeClientSettings settings, IDeviceIdStore deviceIds)
            : this(settings, deviceIds, NetworkRuntime.Version)
        {
        }

        internal EdgeClient(EdgeClientSettings settings, IDeviceIdStore deviceIds, string projectCore)
        {
            RelayPackage.CheckCore(projectCore);
            this.settings = settings ?? throw new ArgumentNullException(nameof(settings));
            settings.Validate();
            DeviceId = Relay.DeviceId.LoadOrCreate(deviceIds);
            Player = settings.Player ?? new PlayerSession(settings.AppId);
            regions = new RegionFinder(settings);
        }

        public event Action<EdgeState>? OnStateChanged;

        public event Action<RelayError>? OnError;

        public EdgeState State { get; private set; } = EdgeState.Disconnected;

        public RelayError? LastError { get; private set; }

        public string DeviceId { get; }

        internal PlayerSession Player { get; }

        internal bool PingsOverUdp
        {
            get => regions.UsesUdp;
            set => regions.UsesUdp = value;
        }

        private TimeSpan Now => settings.Clock();

        public Task<AboutResponse> About(CancellationToken cancellation = default) =>
            Begin(EdgeMethods.About, new AboutRequest(), cancellation);

        public Task<RelayPlayer> SignIn(CancellationToken cancellation = default)
        {
            RequireOpen(Player);
            return NewSignIn(null, cancellation).Answer;
        }

        public Task<RelayPlayer> SignInWith(PlayerProof proof, CancellationToken cancellation = default)
        {
            RequireOpen(proof);
            return NewSignIn(proof, cancellation).Answer;
        }

        public Task<RelayPlayer> Link(PlayerProof proof, CancellationToken cancellation = default)
        {
            RequireOpen(proof);
            return Begin(new LinkCall(Player, proof, settings.Clock, Now + EdgeRetry.Patience, cancellation));
        }

        public Task<RelayPlayer> Unlink(string provider, CancellationToken cancellation = default)
        {
            RequireOpen(provider);
            return Begin(new LinkCall(Player, provider, settings.Clock, Now + EdgeRetry.Patience, cancellation));
        }

        public Task SignOutEverywhere(CancellationToken cancellation = default) =>
            Leave(EdgeMethods.SignOutEverywhere, new SignOutEverywhereRequest(), cancellation);

        public Task DeleteAccount(CancellationToken cancellation = default) =>
            Leave(EdgeMethods.DeleteAccount, new DeleteAccountRequest(), cancellation);

        public Task<CreateRoomResponse> CreateRoom(CreateRoomRequest request, CancellationToken cancellation = default) =>
            Begin(EdgeMethods.CreateRoom, request, cancellation, request?.Region, region => new CreateRoomRequest
            {
                RoomToken = request!.RoomToken,
                Region = region,
                Options = request.Options,
                HostChange = request.HostChange,
            });

        public Task<JoinRoomResponse> JoinRoom(JoinRoomRequest request, CancellationToken cancellation = default) =>
            Begin(EdgeMethods.JoinRoom, request, cancellation);

        public Task<JoinRoomResponse> JoinRoomById(JoinRoomByIdRequest request, CancellationToken cancellation = default) =>
            Begin(EdgeMethods.JoinRoomById, request, cancellation);

        public Task<ListRoomsResponse> ListRooms(ListRoomsRequest request, CancellationToken cancellation = default) =>
            Begin(EdgeMethods.ListRooms, request, cancellation, request?.Region, region => new ListRoomsRequest
            {
                Region = region,
                Filter = request!.Filter,
                PageSize = request.PageSize,
                After = request.After,
            });

        public Task<QuickJoinResponse> QuickJoin(QuickJoinRequest request, CancellationToken cancellation = default) =>
            Begin(EdgeMethods.QuickJoin, request, cancellation, request?.Region, region => new QuickJoinRequest
            {
                Region = region,
                Filter = request!.Filter,
                Create = request.Create,
                RoomToken = request.RoomToken,
                Options = request.Options,
                HostChange = request.HostChange,
            });

        public Task<SetRoomPropertiesResponse> SetRoomProperties(SetRoomPropertiesRequest request, CancellationToken cancellation = default) =>
            Begin(EdgeMethods.SetRoomProperties, request, cancellation);

        public Task<MatchFound> FindMatch(EnqueueRequest request, string region, CancellationToken cancellation = default)
        {
            RequireOpen(request);
            var call = new MatchCall(request, region, settings.WatchTimeout, Now + EdgeRetry.Patience, cancellation);
            calls.Add(call);
            return call.Answer;
        }

        internal Task<CreateRoomResponse> TakeOverRoom(string roomId, string roomToken, CancellationToken cancellation) =>
            AskOnce(EdgeMethods.TakeOverRoom, new TakeOverRoomRequest { RoomId = roomId, RoomToken = roomToken }, cancellation);

        internal Task<JoinRoomResponse> ReturnToRoom(string roomId, CancellationToken cancellation) =>
            AskOnce(EdgeMethods.JoinRoomById, new JoinRoomByIdRequest { RoomId = roomId }, cancellation);

        internal Task<PartyJoined> CreateParty(CreatePartyRequest request, CancellationToken cancellation) =>
            Begin(EdgeMethods.CreateParty, request, cancellation);

        internal Task<PartyJoined> JoinParty(JoinPartyRequest request, CancellationToken cancellation) =>
            Begin(EdgeMethods.JoinParty, request, cancellation);

        internal Task LeaveParty(LeavePartyRequest request) =>
            Begin(EdgeMethods.LeaveParty, request, CancellationToken.None);

        internal Task WatchParty(WatchPartyRequest request, Action<PartyState> seen, CancellationToken cancellation)
        {
            RequireOpen(request);
            var watch = new PartyWatch(request, seen, settings.WatchTimeout, Now + EdgeRetry.Patience, cancellation);
            calls.Add(watch);
            return watch.Lost;
        }

        internal Task StartPartySearch(StartPartySearchRequest request, string region, CancellationToken cancellation)
        {
            RequireOpen(request);
            var search = new PartySearchCall(request, region, Now + EdgeRetry.Patience, cancellation);
            calls.Add(search);
            return search.Answer;
        }

        internal Task StopPartySearch(StopPartySearchRequest request, CancellationToken cancellation) =>
            Begin(EdgeMethods.StopPartySearch, request, cancellation);

        public void Tick()
        {
            if (disposed)
            {
                return;
            }

            Follow(regions.Tick());
            LeaveThePlayerWhoSignedOut();
            Advance();
            switch (State)
            {
                case EdgeState.Connecting:
                    PollConnector();
                    break;
                case EdgeState.Opening:
                    connection!.Tick(MonotonicClock.Now);
                    PollOpened();
                    break;
                case EdgeState.Connected:
                    connection!.Tick(MonotonicClock.Now);
                    CloseWhenOver();
                    break;
            }
        }

        public void Dispose()
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            Disconnect();
            regions.Dispose();
            foreach (EdgeCall call in calls.ToArray())
            {
                if (calls.Contains(call))
                {
                    GiveUp(call, new RelayError(RelayErrorCode.Disconnected));
                }
            }
        }

        internal static RelayError ToError(Status status, IReadOnlyList<DetailCodec> details)
        {
            RelayFailure? failure = status.Details as RelayFailure ?? Decoded(status, details);
            if (failure != null)
            {
                return FromFailure(failure);
            }

            return status.Code switch
            {
                StatusCode.Unavailable => new RelayError(RelayErrorCode.Disconnected),
                StatusCode.DeadlineExceeded => new RelayError(RelayErrorCode.Unreachable),
                _ => new RelayError(RelayErrorCode.Unknown, status.Message),
            };
        }

        internal static RelayError FromFailure(RelayFailure failure)
        {
            var code = (RelayErrorCode)failure.Code;
            if (failure.Code == 0 || failure.Code > (ushort)RelayErrorCode.PartyTooLarge)
            {
                code = RelayErrorCode.Unknown;
            }

            TimeSpan? retryAfter = failure.RetryAfterMs > 0 ? TimeSpan.FromMilliseconds(failure.RetryAfterMs) : (TimeSpan?)null;
            DateTimeOffset? until = failure.UntilUnixMs > 0 ? DateTimeOffset.FromUnixTimeMilliseconds((long)Math.Min(failure.UntilUnixMs, long.MaxValue)) : (DateTimeOffset?)null;
            return new RelayError(code, failure.Message, retryAfter, until);
        }

        private static RelayFailure? Decoded(Status status, IReadOnlyList<DetailCodec> details)
        {
            if (status.DetailsId == 0)
            {
                return null;
            }

            foreach (DetailCodec codec in details)
            {
                if (codec.MessageId != status.DetailsId)
                {
                    continue;
                }

                try
                {
                    return codec.Decode(status.RawDetails) as RelayFailure;
                }
                catch (Exception)
                {
                    return null;
                }
            }

            return null;
        }

        private Task<TResponse> Begin<TRequest, TResponse>(UnaryMethod<TRequest, TResponse> method, TRequest request, CancellationToken cancellation, string? region = null, Func<string, TRequest>? requestIn = null)
        {
            RequireOpen(request);
            var call = new EdgeCall<TRequest, TResponse>(method, request, region == AutoRegion ? requestIn : null, Now + EdgeRetry.Patience, cancellation);
            calls.Add(call);
            return call.Answer;
        }

        private Task<TResponse> AskOnce<TRequest, TResponse>(UnaryMethod<TRequest, TResponse> method, TRequest request, CancellationToken cancellation)
        {
            RequireOpen(request);
            var call = new EdgeCall<TRequest, TResponse>(method, request, null, Now + EdgeRetry.Patience, cancellation) { WaitsForHost = false };
            calls.Add(call);
            return call.Answer;
        }

        private void RequireOpen(object? request)
        {
            if (disposed)
            {
                throw new ObjectDisposedException(nameof(EdgeClient));
            }

            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }
        }

        private void Advance()
        {
            if (calls.Count == 0)
            {
                return;
            }

            foreach (EdgeCall call in calls.ToArray())
            {
                if (!calls.Contains(call))
                {
                    continue;
                }

                if (call.Cancellation.IsCancellationRequested)
                {
                    Finish(call);
                    call.Cancel();
                }
                else if (!call.InFlight)
                {
                    Advance(call);
                }
            }
        }

        private void Advance(EdgeCall call)
        {
            if (Now >= call.GivesUpAt)
            {
                GiveUp(call, call.LastError ?? new RelayError(RelayErrorCode.Unreachable));
            }
            else if (call.WaitsForRegion)
            {
                FindRegion(call);
            }
            else if (Now < call.NotBefore)
            {
                return;
            }
            else if (State == EdgeState.Connected && !(call is SignInCall) && connectedUserId != Player.UserId)
            {
                renewal ??= NewSignIn(null, CancellationToken.None);
            }
            else if (State == EdgeState.Connected)
            {
                Send(call);
            }
            else if (State == EdgeState.Disconnected)
            {
                BeginConnect();
            }
        }

        private Task Leave<TRequest>(UnaryMethod<TRequest, FRpcVoid> method, TRequest request, CancellationToken cancellation)
        {
            RequireOpen(request);
            var call = new LeaveCall<TRequest>(Player, method, request, Now + EdgeRetry.Patience, cancellation);
            calls.Add(call);
            return call.Answer;
        }

        private Task<RelayPlayer> Begin(LinkCall call)
        {
            calls.Add(call);
            return call.Answer;
        }

        private SignInCall NewSignIn(PlayerProof? proof, CancellationToken cancellation)
        {
            var call = new SignInCall(Player, proof, settings.Clock, Now + EdgeRetry.Patience, cancellation);
            calls.Add(call);
            return call;
        }

        private void LeaveThePlayerWhoSignedOut()
        {
            if (State == EdgeState.Connected && Player.UserId.Length == 0 && connectedUserId.Length > 0)
            {
                Disconnect();
            }
        }

        private void FindRegion(EdgeCall call)
        {
            RegionRoute? known = regions.Known(call.NeedsPings);
            if (known != null)
            {
                call.Follow(known);
            }
            else if (about == null && !regions.IsMeasuring)
            {
                about = new EdgeCall<AboutRequest, AboutResponse>(EdgeMethods.About, new AboutRequest(), null, Now + EdgeRetry.Patience, CancellationToken.None);
                calls.Add(about);
            }
        }

        private void Follow(RegionRoute? route)
        {
            if (route == null)
            {
                return;
            }

            foreach (EdgeCall call in calls)
            {
                if (call.WaitsForRegion)
                {
                    call.Follow(route);
                }
            }
        }

        private void Send(EdgeCall call)
        {
            call.InFlight = true;
            TimeSpan left = call.GivesUpAt - Now;
            TimeSpan deadline = call.WaitsForProvider || left < settings.AttemptTimeout ? left : settings.AttemptTimeout;
            call.Send(connection!, deadline, error =>
            {
                if (calls.Contains(call))
                {
                    Settle(call, error);
                }
            });
        }

        private void Settle(EdgeCall call, RelayError? error)
        {
            if (error == null)
            {
                LastError = null;
                if (!call.IsOver)
                {
                    Renew(call);
                    return;
                }

                Finish(call);
                if (call is SignInCall signIn)
                {
                    connectedUserId = signIn.UserId;
                    renewal = call == renewal ? null : renewal;
                }

                call.Complete();
                if (call == about)
                {
                    about = null;
                    bool withPings = calls.Any(waiting => waiting.WaitsForRegion && waiting.NeedsPings);
                    Follow(regions.Start(((EdgeCall<AboutRequest, AboutResponse>)call).Answer.Result, withPings));
                }

                return;
            }

            if (error.Code == RelayErrorCode.RegionFull && call.MoveToNextRegion())
            {
                call.InFlight = false;
                call.LastError = error;
                return;
            }

            if (call.StartsOver(error))
            {
                Renew(call);
                call.NotBefore = Now + EdgeRetry.Delay(call.Failures++, settings.Jitter(), error.RetryAfter);
                return;
            }

            if (error.Code == RelayErrorCode.HostChanging && !call.WaitsForHost)
            {
                Finish(call);
                call.Refuse(error);
                return;
            }

            stalled |= error.Code == RelayErrorCode.Unreachable;
            Postpone(call, error);
        }

        private void Renew(EdgeCall call)
        {
            call.InFlight = false;
            call.LastError = null;
            call.GivesUpAt = Now + EdgeRetry.Patience;
        }

        private void Postpone(EdgeCall call, RelayError error)
        {
            call.InFlight = false;
            call.LastError = error;
            TimeSpan next = Now + EdgeRetry.Delay(call.Failures++, settings.Jitter(), error.RetryAfter);
            if (!EdgeRetry.Allows(error.Code) || next >= call.GivesUpAt)
            {
                GiveUp(call, error);
                return;
            }

            call.NotBefore = next;
        }

        private void GiveUp(EdgeCall call, RelayError error)
        {
            Finish(call);
            if (call == about)
            {
                about = null;
                foreach (EdgeCall waiting in calls.ToArray())
                {
                    if (calls.Contains(waiting) && waiting.WaitsForRegion)
                    {
                        GiveUp(waiting, error);
                    }
                }

                return;
            }

            if (call == renewal)
            {
                renewal = null;
                call.Refuse(error);
                foreach (EdgeCall waiting in calls.ToArray())
                {
                    if (calls.Contains(waiting) && !waiting.InFlight)
                    {
                        GiveUp(waiting, error);
                    }
                }

                return;
            }

            if (call.IsDoneBy(error))
            {
                call.Complete();
                return;
            }

            LastError = error;
            call.Refuse(error);
            OnError?.Invoke(error);
        }

        private void Finish(EdgeCall call)
        {
            calls.Remove(call);
            idleSince = Now;
        }

        private void CloseWhenOver()
        {
            if (State != EdgeState.Connected)
            {
                return;
            }

            if (stalled || !connection!.IsOpen)
            {
                Lose(new RelayError(RelayErrorCode.Disconnected));
            }
            else if (calls.Count == 0 && Now - idleSince >= IdleTimeout)
            {
                Disconnect();
            }
        }

        private void Lose(RelayError error)
        {
            Disconnect();
            foreach (EdgeCall call in calls.ToArray())
            {
                if (calls.Contains(call) && !call.WaitsForRegion && (call.InFlight || Now >= call.NotBefore))
                {
                    Postpone(call, error);
                }
            }
        }

        private void BeginConnect()
        {
            try
            {
                connector = settings.CreateConnector();
            }
            catch (Exception exception)
            {
                Lose(new RelayError(RelayErrorCode.Unreachable, exception.Message));
                return;
            }

            connectingSince = Now;
            SetState(EdgeState.Connecting);
        }

        private void PollConnector()
        {
            ConnectStatus status;
            ITransport opened;
            try
            {
                status = connector!.Poll(out opened);
            }
            catch (Exception exception)
            {
                Lose(new RelayError(RelayErrorCode.Unreachable, exception.Message));
                return;
            }

            switch (status)
            {
                case ConnectStatus.Connected:
                    connector!.Dispose();
                    connector = null;
                    Open(opened);
                    break;
                case ConnectStatus.Pending:
                    if (Now - connectingSince > settings.ConnectTimeout)
                    {
                        Lose(new RelayError(RelayErrorCode.Unreachable));
                    }

                    break;
                case ConnectStatus.TlsRejected:
                    Lose(new RelayError(RelayErrorCode.TlsRejected));
                    break;
                default:
                    Lose(new RelayError(RelayErrorCode.Unreachable));
                    break;
            }
        }

        private void Open(ITransport opened)
        {
            var credential = new EdgeAuth
            {
                AppId = settings.AppId,
                SdkVersion = RelayPackage.Version,
                DeviceId = DeviceId,
                PlayerTicket = Player.TicketAt(Now),
            };
            connectedUserId = credential.PlayerTicket.Length > 0 ? Player.UserId : "";
            var options = new ConnectOptions
            {
                Timeout = settings.ConnectTimeout,
                Credential = Credential.Of(EdgeAuthenticationMethods.Authenticate, credential),
            };
            try
            {
                connection = RpcConnection.Driven(opened, schema, registry, options);
            }
            catch (Exception exception)
            {
                opened.Dispose();
                Lose(new RelayError(RelayErrorCode.Unknown, exception.Message));
                return;
            }

            SetState(EdgeState.Opening);
        }

        private void PollOpened()
        {
            Task<RpcConnection> opened = connection!.Opened;
            if (!opened.IsCompleted)
            {
                return;
            }

            if (opened.Status != TaskStatus.RanToCompletion)
            {
                RelayError error = FromConnect(opened.Exception?.InnerException);
                if (error.Code == RelayErrorCode.SignedOut && connectedUserId.Length > 0)
                {
                    Player.ForgetTicket();
                    Disconnect();
                    return;
                }

                Lose(error);
                return;
            }

            SetState(EdgeState.Connected);
        }

        internal static RelayError FromConnect(Exception? failure)
        {
            if (failure is ConnectException refused)
            {
                switch (refused.Failure)
                {
                    case ConnectFailure.Rejected when refused.Status != null:
                        return ToError(refused.Status, EdgeAuthenticationMethods.Authenticate.Details);
                    case ConnectFailure.Refused when refused.Refusal != HandshakeFailure.Timeout:
                        return new RelayError(RelayErrorCode.Incompatible, refused.Message);
                    case ConnectFailure.Refused:
                    case ConnectFailure.TimedOut:
                        return new RelayError(RelayErrorCode.Unreachable);
                    default:
                        return new RelayError(RelayErrorCode.Disconnected);
                }
            }

            return new RelayError(RelayErrorCode.Unknown, failure?.Message);
        }

        private void Disconnect()
        {
            connector?.Dispose();
            connector = null;
            connection?.Dispose();
            connection = null;
            stalled = false;
            SetState(EdgeState.Disconnected);
        }

        private void SetState(EdgeState state)
        {
            if (State == state)
            {
                return;
            }

            State = state;
            OnStateChanged?.Invoke(state);
        }
    }
}
