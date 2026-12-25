using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Security.Cryptography;
using Fomoxa.Net.Transports;
using Fomoxa.Networking.Transports;

namespace Fomoxa.Relay.Edge
{
    internal sealed class NodePing : IDisposable
    {
        public const int Size = 17;
        public const int Attempts = 3;
        public static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(100);
        private const int KindOffset = 8;
        private const int StampOffset = 9;
        private const byte PingKind = 2;
        private const byte PongKind = 3;

        private readonly Func<TimeSpan> clock;
        private readonly Dictionary<ulong, TimeSpan> waiting = new Dictionary<ulong, TimeSpan>();
        private readonly byte[] buffer = new byte[Size];
        private ITransportConnector? connector;
        private ITransport? transport;
        private TimeSpan nextPing = TimeSpan.MinValue;
        private int sent;

        public NodePing(ITransportConnector connector, Func<TimeSpan> clock)
        {
            this.connector = connector;
            this.clock = clock;
        }

        public TimeSpan? Shortest { get; private set; }

        public bool IsOver => (connector == null && transport == null) || (sent == Attempts && waiting.Count == 0);

        public void Tick()
        {
            Connect();
            Receive();
            if (transport != null && sent < Attempts && clock() >= nextPing)
            {
                Send();
            }
        }

        public void Dispose()
        {
            connector?.Dispose();
            connector = null;
            transport?.Dispose();
            transport = null;
        }

        private void Connect()
        {
            if (connector == null)
            {
                return;
            }

            ConnectStatus status = connector.Poll(out ITransport opened);
            if (status == ConnectStatus.Pending)
            {
                return;
            }

            connector.Dispose();
            connector = null;
            if (status == ConnectStatus.Connected)
            {
                transport = opened;
            }
        }

        private void Send()
        {
            ulong stamp = NewStamp();
            Array.Clear(buffer, 0, Size);
            buffer[KindOffset] = PingKind;
            BinaryPrimitives.WriteUInt64LittleEndian(buffer.AsSpan(StampOffset), stamp);
            sent++;
            nextPing = clock() + Interval;
            waiting[stamp] = clock();
            transport!.Send(buffer);
        }

        private void Receive()
        {
            while (transport != null)
            {
                ReceiveOutcome received = transport.Receive(buffer);
                switch (received.Signal)
                {
                    case TransportSignal.Ok:
                        Read(received.Count);
                        break;
                    case TransportSignal.WouldBlock:
                        return;
                    default:
                        Dispose();
                        return;
                }
            }
        }

        private void Read(int length)
        {
            if (length != Size || buffer[KindOffset] != PongKind)
            {
                return;
            }

            ulong stamp = BinaryPrimitives.ReadUInt64LittleEndian(buffer.AsSpan(StampOffset));
            if (!waiting.TryGetValue(stamp, out TimeSpan sentAt))
            {
                return;
            }

            waiting.Remove(stamp);
            TimeSpan taken = clock() - sentAt;
            if (Shortest == null || taken < Shortest)
            {
                Shortest = taken;
            }
        }

        private static ulong NewStamp()
        {
            var bytes = new byte[sizeof(ulong)];
            using (var random = RandomNumberGenerator.Create())
            {
                random.GetBytes(bytes);
            }

            return BinaryPrimitives.ReadUInt64LittleEndian(bytes);
        }
    }
}
