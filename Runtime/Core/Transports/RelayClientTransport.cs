using System;
using Fomoxa.Net.Transports;
using Fomoxa.Relay.Wire;

namespace Fomoxa.Relay.Transports
{
    internal sealed class RelayClientTransport : ITransport
    {
        private readonly RelayTransportFactory factory;
        private readonly string address;
        private readonly NodeLink link;
        private readonly RelayRoom room;
        private byte[]? held;
        private bool roomGone;
        private bool closed;

        public RelayClientTransport(RelayTransportFactory factory, string address, NodeLink link, RelayRoom room)
        {
            this.factory = factory;
            this.address = address;
            this.link = link;
            this.room = room;
        }

        public TransportKind Kind => TransportKind.Message;

        public SendOutcome Send(ReadOnlySpan<byte> bytes) => roomGone ? SendOutcome.Ok : link.Send(0, bytes);

        public ReceiveOutcome Receive(Span<byte> buffer)
        {
            if (closed)
            {
                return ReceiveOutcome.Closed;
            }

            if (roomGone)
            {
                return ReceiveOutcome.WouldBlock;
            }

            if (held != null)
            {
                return Deliver(held, buffer);
            }

            link.Tick();
            while (link.TryReceive(out RelayHeader header, out ReadOnlySpan<byte> body))
            {
                if (header.Kind == RelayMessageKind.Data)
                {
                    return Deliver(body, buffer);
                }
            }

            return link.Error == null ? ReceiveOutcome.WouldBlock : End(link.Error);
        }

        public void CloseGracefully()
        {
            link.CloseGracefully();
            Dispose();
        }

        public void Dispose()
        {
            closed = true;
            link.Dispose();
        }

        private ReceiveOutcome Deliver(ReadOnlySpan<byte> body, Span<byte> buffer)
        {
            if (body.Length > buffer.Length)
            {
                held ??= body.ToArray();
                return ReceiveOutcome.NeedCapacity(body.Length);
            }

            body.CopyTo(buffer);
            held = null;
            return ReceiveOutcome.Ok(body.Length);
        }

        private ReceiveOutcome End(RelayError error)
        {
            if (error.Code == RelayErrorCode.Disconnected)
            {
                return ReceiveOutcome.Closed;
            }

            roomGone = true;
            factory.Forget(address);
            factory.Report(RelayRole.Client, error, true, room);
            return ReceiveOutcome.WouldBlock;
        }
    }
}
