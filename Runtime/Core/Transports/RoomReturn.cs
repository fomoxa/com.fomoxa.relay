using System;
using System.Threading;
using System.Threading.Tasks;
using Fomoxa.Relay.Edge;

namespace Fomoxa.Relay.Transports
{
    internal sealed class RoomReturn
    {
        public static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);
        public static readonly TimeSpan AskInterval = TimeSpan.FromSeconds(0.5);
        public static readonly TimeSpan HandheldDelay = TimeSpan.FromSeconds(1);
        public static readonly TimeSpan ClaimLifetime = TimeSpan.FromSeconds(5);

        private readonly RelayTransportFactory factory;
        private readonly string roomId;
        private readonly CancellationToken cancellation;
        private readonly TimeSpan endsAt;
        private readonly TimeSpan claimsAt;
        private bool mayHost;
        private TimeSpan asksAt;
        private Task<CreateRoomResponse>? claim;
        private Task<JoinRoomResponse>? join;

        public RoomReturn(RelayTransportFactory factory, string roomId, bool mayHost, CancellationToken cancellation)
        {
            this.factory = factory;
            this.roomId = roomId;
            this.mayHost = mayHost;
            this.cancellation = cancellation;
            asksAt = factory.Now;
            endsAt = asksAt + Patience;
            claimsAt = asksAt + (factory.Settings.Device == RelayDevice.Handheld ? HandheldDelay : TimeSpan.Zero);
        }

        public CreateRoomResponse? Claimed { get; private set; }

        public JoinRoomResponse? Joined { get; private set; }

        public RelayError? Error { get; private set; }

        public void Tick()
        {
            if (claim != null)
            {
                ReadClaim(claim);
            }
            else if (join != null)
            {
                ReadJoin(join);
            }
            else if (factory.Now >= endsAt)
            {
                Error = new RelayError(RelayErrorCode.RoomClosed);
            }
            else if (factory.Now >= asksAt)
            {
                Ask();
            }
        }

        public void AskAgain()
        {
            Claimed = null;
            Joined = null;
            asksAt = factory.Now + AskInterval;
        }

        public void StopHosting() => mayHost = false;

        private void Ask()
        {
            if (mayHost && factory.Now >= claimsAt)
            {
                claim = factory.Edge.TakeOverRoom(roomId, factory.Settings.RoomToken, cancellation);
            }
            else
            {
                join = factory.Edge.ReturnToRoom(roomId, cancellation);
            }
        }

        private void ReadClaim(Task<CreateRoomResponse> asked)
        {
            if (!asked.IsCompleted)
            {
                return;
            }

            claim = null;
            if (asked.Status == TaskStatus.RanToCompletion)
            {
                Claimed = asked.Result;
                return;
            }

            mayHost = EdgeRetry.Allows(RelayErrors.Of(asked).Code);
            join = factory.Edge.ReturnToRoom(roomId, cancellation);
        }

        private void ReadJoin(Task<JoinRoomResponse> asked)
        {
            if (!asked.IsCompleted)
            {
                return;
            }

            join = null;
            if (asked.Status == TaskStatus.RanToCompletion)
            {
                Joined = asked.Result;
                return;
            }

            RelayError refused = RelayErrors.Of(asked);
            if (!EdgeRetry.Allows(refused.Code))
            {
                Error = refused;
                return;
            }

            asksAt = factory.Now + (refused.RetryAfter > AskInterval ? refused.RetryAfter.Value : AskInterval);
        }
    }
}
