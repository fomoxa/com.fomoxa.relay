using System;
using System.Collections.Generic;
using System.Net;
using System.Security.Cryptography;
using Fomoxa.Networking.Transports;
using Fomoxa.Relay.Wire;

namespace Fomoxa.Relay.Direct
{
    internal delegate IDirectSocket? OpenDirectSocket(IPAddress[] node, ushort port);

    internal sealed class DirectDoor : IDisposable
    {
        public static readonly TimeSpan AskAgain = TimeSpan.FromMilliseconds(500);
        public static readonly TimeSpan KeepOpen = TimeSpan.FromSeconds(15);
        public static readonly TimeSpan AnswerPatience = TimeSpan.FromSeconds(5);

        private readonly bool isHost;
        private readonly string address;
        private readonly ushort port;
        private readonly OpenDirectSocket open;
        private readonly Func<TimeSpan> clock;
        private readonly Action<object> tellNode;
        private readonly Dictionary<ushort, DirectPath> paths = new Dictionary<ushort, DirectPath>();
        private readonly Dictionary<ushort, uint> takenEpochs = new Dictionary<ushort, uint>();
        private readonly byte[] incoming = new byte[DirectPacket.MaxSize + 1];
        private HostResolver? resolver;
        private IDirectSocket? socket;
        private byte[] question = Array.Empty<byte>();
        private ulong sessionId;
        private ulong stamp;
        private IPEndPoint? natPort;
        private ushort natPortNumber;
        private TimeSpan nextQuestion;
        private TimeSpan? askingSince;

        public DirectDoor(bool isHost, string address, ushort port, OpenDirectSocket open, Func<TimeSpan> clock, Action<object> tellNode)
        {
            this.isHost = isHost;
            this.address = address;
            this.port = port;
            this.open = open;
            this.clock = clock;
            this.tellNode = tellNode;
        }

        public TimeSpan? ToNode { get; set; }

        public DirectReport? Report() => isHost ? null : Only()?.Report(clock());

        public bool IsUsedFor(ushort peer) => paths.TryGetValue(peer, out DirectPath? path) && path.IsUsed;

        public void Take(DirectOffer offer)
        {
            sessionId = offer.SessionId;
            natPortNumber = offer.NatPort;
            if (socket == null)
            {
                resolver ??= new HostResolver(address);
            }
            else
            {
                TellReady();
            }
        }

        public void Take(DirectKey key)
        {
            if (socket == null)
            {
                return;
            }

            if (!takenEpochs.TryGetValue(key.Peer, out uint taken) || key.Epoch > taken)
            {
                if (!paths.TryGetValue(key.Peer, out DirectPath? path))
                {
                    path = new DirectPath(key.Peer, isHost, Send);
                }

                if (!path.Renew(key, clock()))
                {
                    return;
                }

                paths[key.Peer] = path;
                takenEpochs[key.Peer] = key.Epoch;
            }

            tellNode(new DirectKeyReceived { Peer = key.Peer, Epoch = key.Epoch });
        }

        public void Close(ushort peer) => paths.Remove(peer);

        public bool TrySend(ushort peer, ReadOnlySpan<byte> payload)
        {
            if (paths.Count == 0)
            {
                return false;
            }

            DirectPath? path = isHost ? paths.GetValueOrDefault(peer) : Only();
            return path != null && path.TrySend(payload);
        }

        public bool TryReceive(out ushort peer, out ReadOnlySpan<byte> payload)
        {
            peer = 0;
            payload = default;
            if (socket == null)
            {
                OpenSocket();
                return false;
            }

            while (socket.TryReceive(incoming, out int length, out IPEndPoint from))
            {
                if (DirectPacket.TryReadHeader(incoming.AsSpan(0, length), out _, out peer, out _))
                {
                    if (paths.TryGetValue(peer, out DirectPath? path) && path.TryRead(incoming, length, from, clock(), out payload))
                    {
                        return true;
                    }
                }
                else if (from.Equals(socket.Node) && DirectPacket.IsAnswerTo(question, incoming.AsSpan(0, length)))
                {
                    askingSince = null;
                    nextQuestion = clock() + KeepOpen;
                }
            }

            Tick();
            return false;
        }

        public void Dispose()
        {
            socket?.Dispose();
            socket = null;
            resolver = null;
            paths.Clear();
        }

        private DirectPath? Only()
        {
            foreach (DirectPath path in paths.Values)
            {
                return path;
            }

            return null;
        }

        private bool Send(byte[] datagram, int length, IPEndPoint to) => socket?.Send(datagram, length, to) == true;

        private void OpenSocket()
        {
            if (resolver == null)
            {
                return;
            }

            ResolveStatus status = resolver.Poll(out IPAddress[] addresses);
            if (status == ResolveStatus.Pending)
            {
                return;
            }

            resolver = null;
            socket = status == ResolveStatus.Resolved ? open(addresses, port) : null;
            if (socket != null)
            {
                stamp = NewStamp();
                question = DirectPacket.Question(sessionId, stamp);
                natPort = natPortNumber == 0 ? null : new IPEndPoint(socket.Node.Address, natPortNumber);
                askingSince = null;
                nextQuestion = clock();
                TellReady();
            }
        }

        private void TellReady() => tellNode(new DirectReady { Stamp = stamp, LocalAddress = socket!.Local.ToString() });

        private void Tick()
        {
            TimeSpan now = clock();
            foreach (DirectPath path in paths.Values)
            {
                path.Tick(now, ToNode);
            }

            if (now < nextQuestion)
            {
                return;
            }

            askingSince ??= now;
            if (now - askingSince >= AnswerPatience)
            {
                Reopen();
                return;
            }

            nextQuestion = now + AskAgain;
            socket!.Send(question, question.Length, socket.Node);
            if (natPort != null)
            {
                socket.Send(question, question.Length, natPort);
            }
        }

        private void Reopen()
        {
            socket!.Dispose();
            socket = null;
            resolver = new HostResolver(address);
        }

        private static ulong NewStamp()
        {
            var random = new byte[sizeof(ulong)];
            using RandomNumberGenerator source = RandomNumberGenerator.Create();
            source.GetBytes(random);
            return BitConverter.ToUInt64(random, 0);
        }
    }
}
