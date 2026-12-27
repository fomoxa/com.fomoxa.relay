using System;
using System.Threading;
using System.Threading.Tasks;
using Fomoxa.Net.Transports;
using Fomoxa.Networking.Transports;
using Fomoxa.Relay.Edge;

namespace Fomoxa.Relay.Transports
{
    internal sealed class RelayConnector : ITransportConnector
    {
        private readonly RelayTransportFactory factory;
        private readonly string address;
        private readonly RelayRoom? left;
        private readonly TimeSpan rejoinEnds;
        private readonly CancellationTokenSource cancellation = new CancellationTokenSource();
        private Task<JoinRoomResponse>? call;
        private NodeLink? link;
        private RelayRoom? room;
        private TimeSpan nextTry;
        private int failures;
        private bool finished;

        public RelayConnector(RelayTransportFactory factory, string address, RelayRoom? left, JoinRoomResponse? prepared)
        {
            this.factory = factory;
            call = prepared == null ? null : Task.FromResult(prepared);
            this.address = address;
            this.left = left;
            nextTry = factory.Now;
            rejoinEnds = nextTry + EdgeRetry.Patience;
        }

        public ConnectStatus Poll(out ITransport transport)
        {
            transport = null!;
            if (finished)
            {
                return ConnectStatus.Pending;
            }

            if (link == null)
            {
                return Ask();
            }

            link.Tick();
            while (link.TryReceive(out _, out _))
            {
            }

            link.GiveUpWhenSilent();
            if (link.Error != null)
            {
                RelayError error = link.Error;
                link = null;
                return Refuse(error);
            }

            if (!link.IsOpen)
            {
                return ConnectStatus.Pending;
            }

            factory.Enter(address, room!);
            transport = new RelayClientTransport(factory, address, link, room!);
            link = null;
            finished = true;
            return ConnectStatus.Connected;
        }

        public void Dispose()
        {
            finished = true;
            cancellation.Cancel();
            link?.Dispose();
            link = null;
        }

        private ConnectStatus Ask()
        {
            if (call == null)
            {
                if (factory.Now < nextTry)
                {
                    return ConnectStatus.Pending;
                }

                call = left == null ? factory.Join(address, cancellation.Token) : factory.Edge.ReturnToRoom(left.RoomId, cancellation.Token);
            }

            if (!call.IsCompleted)
            {
                return ConnectStatus.Pending;
            }

            Task<JoinRoomResponse> answered = call;
            call = null;
            if (answered.Status != TaskStatus.RanToCompletion)
            {
                return Refuse(RelayErrors.Of(answered));
            }

            JoinRoomResponse joined = answered.Result;
            room = new RelayRoom(joined.RoomId, joined.RoomCode, "");
            link = factory.Link(new NodeAddress(joined.NodeAddress, joined.NodePort, joined.NodeWebSocketUrl, joined.Grant), RelayRole.Client, NodeLink.PingInterval);
            return ConnectStatus.Pending;
        }

        private static bool WaitsForTheOldPlace(RelayErrorCode code) => code switch
        {
            RelayErrorCode.RoomFull => true,
            RelayErrorCode.RoomNotFound => true,
            RelayErrorCode.QuotaExceeded => true,
            RelayErrorCode.AppLocked => true,
            _ => false,
        };

        private ConnectStatus Refuse(RelayError error)
        {
            if (left != null && WaitsForTheOldPlace(error.Code))
            {
                TimeSpan next = factory.Now + EdgeRetry.Delay(failures++, factory.Settings.Jitter(), error.RetryAfter);
                if (next < rejoinEnds)
                {
                    nextTry = next;
                    return ConnectStatus.Pending;
                }
            }

            finished = true;
            bool isFinal = !EdgeRetry.Allows(error.Code) || (left != null && error.Code == RelayErrorCode.HostChanging);
            if (isFinal)
            {
                factory.Forget(address);
            }

            factory.Report(RelayRole.Client, error, isFinal, left);
            return isFinal ? ConnectStatus.Pending : ConnectStatus.Failed;
        }
    }
}
