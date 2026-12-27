using System;
using Fomoxa.Net.Transports;
using Fomoxa.Networking.Transports;
using Fomoxa.Relay.Direct;
using Fomoxa.Relay.Edge;
using Fomoxa.Relay.Wire;

namespace Fomoxa.Relay.Transports
{
    internal sealed class NodeLink : IDisposable
    {
        public static readonly TimeSpan OpenTimeout = TimeSpan.FromSeconds(5);
        public static readonly TimeSpan OpeningPingInterval = TimeSpan.FromSeconds(0.5);
        public static readonly TimeSpan PingInterval = TimeSpan.FromSeconds(5);
        public static readonly TimeSpan WatchedHostPingInterval = TimeSpan.FromSeconds(1);
        private const int LeaveAttempts = 3;

        private static readonly byte[] PingMessage = RelayWire.Control(0, new Ping());
        private readonly NodeDoors doors;
        private readonly NodeAddress node;
        private readonly RelayPlatform platform;
        private readonly Func<TimeSpan> clock;
        private readonly TimeSpan pingInterval;
        private readonly DirectDoor direct;
        private readonly byte[] outgoing = new byte[RelayWire.HeaderSize + RelayWire.FrameBudget];
        private byte[] incoming = new byte[RelayWire.HeaderSize + RelayWire.FrameBudget];
        private ITransportConnector? connector;
        private ITransport? transport;
        private TimeSpan lastHeard;
        private TimeSpan nextPing;
        private TimeSpan? pingedAt;
        private SmoothedRtt toNode;
        private bool overUdp;

        public NodeLink(NodeDoors doors, NodeAddress node, RelayRole role, RelayPlatform platform, OpenDirectSocket openDirect, Func<TimeSpan> clock, TimeSpan pingInterval)
        {
            this.doors = doors;
            this.node = node;
            this.platform = platform;
            this.clock = clock;
            this.pingInterval = pingInterval;
            Backup = new RoomBackup(clock, SendControl);
            direct = new DirectDoor(role == RelayRole.Host, node.Address, node.Port, openDirect, clock, SendControl);
            Connect(doors.UdpWorks);
        }

        public RoomBackup Backup { get; }

        public bool IsOpen { get; private set; }

        public RelayError? Error { get; private set; }

        public TimeSpan Silence => clock() - lastHeard;

        public void Tick()
        {
            if (Error != null)
            {
                return;
            }

            PollConnector();
            if (transport != null && clock() >= nextPing)
            {
                pingedAt = clock();
                nextPing = clock() + (IsOpen ? pingInterval : OpeningPingInterval);
                transport.Send(PingMessage);
                Report();
            }

            if (IsOpen)
            {
                Backup.Tick();
            }
        }

        public void GiveUpWhenSilent()
        {
            if (Error == null && !IsOpen && Silence >= OpenTimeout)
            {
                TryNextDoor();
            }
        }

        public SendOutcome Send(ushort peer, ReadOnlySpan<byte> payload)
        {
            if (transport == null)
            {
                return SendOutcome.Closed;
            }

            if (payload.Length > RelayWire.FrameBudget)
            {
                return SendOutcome.TooLarge;
            }

            if (direct.TrySend(peer, payload))
            {
                return SendOutcome.Ok;
            }

            RelayWire.WriteDataHeader(outgoing, peer);
            payload.CopyTo(outgoing.AsSpan(RelayWire.HeaderSize));
            return transport.Send(outgoing.AsSpan(0, RelayWire.HeaderSize + payload.Length));
        }

        public void SendControl(object control) => transport?.Send(RelayWire.Control(0, control));

        public bool TryReceive(out RelayHeader header, out ReadOnlySpan<byte> body)
        {
            header = default;
            body = default;
            while (transport != null)
            {
                ReceiveOutcome received = transport.Receive(incoming);
                switch (received.Signal)
                {
                    case TransportSignal.Ok:
                        lastHeard = clock();
                        ReadOnlySpan<byte> message = incoming.AsSpan(0, received.Count);
                        if (RelayWire.TryReadHeader(message, out header) && !Handled(header, message.Slice(RelayWire.HeaderSize)))
                        {
                            body = message.Slice(RelayWire.HeaderSize);
                            return true;
                        }

                        break;
                    case TransportSignal.NeedCapacity:
                        incoming = new byte[received.Count];
                        break;
                    case TransportSignal.WouldBlock:
                        return TryReceiveDirect(out header, out body);
                    default:
                        Break();
                        return false;
                }
            }

            return false;
        }

        public void Leave(RelayErrorCode code)
        {
            for (int attempt = 0; attempt < LeaveAttempts; attempt++)
            {
                SendControl(new RoomClosed { Code = (ushort)code });
            }
        }

        public void CloseGracefully()
        {
            if (transport == null || overUdp)
            {
                transport?.CloseGracefully();
                return;
            }

            doors.SeeOut(transport, clock());
            transport = null;
        }

        public void Dispose()
        {
            direct.Dispose();
            connector?.Dispose();
            connector = null;
            transport?.Dispose();
            transport = null;
        }

        private bool TryReceiveDirect(out RelayHeader header, out ReadOnlySpan<byte> body)
        {
            bool received = direct.TryReceive(out ushort peer, out body);
            header = new RelayHeader(RelayMessageKind.Data, peer);
            return received;
        }

        private bool Handled(RelayHeader header, ReadOnlySpan<byte> body)
        {
            if (header.Kind != RelayMessageKind.Control)
            {
                return false;
            }

            if (!RelayWire.TryReadControl(body, out object? control))
            {
                return true;
            }

            switch (control)
            {
                case Pong _:
                    Measure();
                    Open();
                    return true;
                case DirectOffer offer:
                    direct.Take(offer);
                    return true;
                case DirectKey key:
                    direct.Take(key);
                    return true;
                case DirectClosed _:
                    direct.Dispose();
                    return true;
                case BackupPart part:
                    Backup.Take(part);
                    return true;
                case BackupPartReceived received:
                    Backup.Take(received);
                    return true;
                case RoomReady ready:
                    Backup.Take(ready);
                    return true;
                case PeerLeft left:
                    direct.Close(left.Peer);
                    return false;
                case Refused refused:
                    Fail(RelayErrors.OfNode(refused.Code));
                    return true;
                case RoomClosed closed:
                    Fail(RelayErrors.OfNode(closed.Code));
                    return true;
                default:
                    return false;
            }
        }

        private void Report()
        {
            DirectReport? report = direct.Report();
            if (report != null)
            {
                report.Platform = (byte)platform;
                SendControl(report);
            }
        }

        private void Measure()
        {
            if (pingedAt != null)
            {
                toNode.Add(clock() - pingedAt.Value);
                direct.ToNode = toNode.Value;
                pingedAt = null;
            }
        }

        private void Open()
        {
            if (IsOpen)
            {
                return;
            }

            IsOpen = true;
            nextPing = clock() + pingInterval;
            if (!overUdp)
            {
                doors.StayOnWebSocket();
            }
        }

        private void PollConnector()
        {
            if (connector == null)
            {
                return;
            }

            ConnectStatus status = connector.Poll(out ITransport opened);
            switch (status)
            {
                case ConnectStatus.Pending:
                    return;
                case ConnectStatus.Connected:
                    connector.Dispose();
                    connector = null;
                    transport = opened;
                    nextPing = clock();
                    return;
                case ConnectStatus.TlsRejected:
                    Fail(new RelayError(RelayErrorCode.TlsRejected));
                    return;
                default:
                    TryNextDoor();
                    return;
            }
        }

        private void Break()
        {
            if (IsOpen)
            {
                Fail(new RelayError(RelayErrorCode.Disconnected));
            }
            else
            {
                TryNextDoor();
            }
        }

        private void TryNextDoor()
        {
            if (overUdp)
            {
                Dispose();
                Connect(false);
            }
            else
            {
                Fail(new RelayError(RelayErrorCode.Unreachable));
            }
        }

        private void Connect(bool udp)
        {
            overUdp = udp;
            lastHeard = clock();
            if (!udp && node.WebSocketUrl.Length == 0)
            {
                Fail(new RelayError(RelayErrorCode.Unreachable));
                return;
            }

            connector = udp ? doors.OpenUdp(node) : doors.OpenWebSocket(node);
        }

        private void Fail(RelayError error)
        {
            Error = error;
            Dispose();
        }
    }
}
