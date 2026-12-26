using System;
using System.Collections.Generic;
using Fomoxa.Net.Transports;
using Fomoxa.Networking.Transports;
using Fomoxa.Relay.Wire;

namespace Fomoxa.Relay.Transports
{
    internal sealed class RelayPeerTransport : ITransport, IConnectionData
    {
        public const int MaxQueuedPackets = 1024;

        private readonly RelayListener listener;
        private readonly ushort peer;
        private readonly Queue<byte[]> inbound = new Queue<byte[]>();
        private bool closed;

        public RelayPeerTransport(RelayListener listener, PeerJoined joined)
        {
            this.listener = listener;
            peer = joined.Peer;
            DeviceId = joined.DeviceId;
            ConnectionData = RelayWire.Control(0, joined).AsMemory(RelayWire.HeaderSize);
        }

        public TransportKind Kind => TransportKind.Message;

        public string DeviceId { get; }

        public ReadOnlyMemory<byte> ConnectionData { get; }

        public bool HasLeft { get; private set; }

        public SendOutcome Send(ReadOnlySpan<byte> bytes)
        {
            if (closed || HasLeft)
            {
                return SendOutcome.Closed;
            }

            SendOutcome sent = listener.Send(peer, bytes);
            return sent.Signal == TransportSignal.Error ? SendOutcome.Ok : sent;
        }

        public ReceiveOutcome Receive(Span<byte> buffer)
        {
            if (closed)
            {
                return ReceiveOutcome.Closed;
            }

            if (inbound.Count == 0)
            {
                return HasLeft ? ReceiveOutcome.Closed : ReceiveOutcome.WouldBlock;
            }

            byte[] packet = inbound.Peek();
            if (packet.Length > buffer.Length)
            {
                return ReceiveOutcome.NeedCapacity(packet.Length);
            }

            inbound.Dequeue();
            packet.CopyTo(buffer);
            return ReceiveOutcome.Ok(packet.Length);
        }

        public void CloseGracefully() => Dispose();

        public void Dispose()
        {
            if (closed)
            {
                return;
            }

            closed = true;
            inbound.Clear();
            if (!HasLeft)
            {
                listener.Kick(peer);
            }
        }

        internal void Deliver(ReadOnlySpan<byte> body)
        {
            if (inbound.Count < MaxQueuedPackets)
            {
                inbound.Enqueue(body.ToArray());
            }
        }

        internal void Leave() => HasLeft = true;
    }
}
