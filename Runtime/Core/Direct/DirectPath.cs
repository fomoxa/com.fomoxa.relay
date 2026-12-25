using System;
using System.Net;
using Fomoxa.Relay.Wire;

namespace Fomoxa.Relay.Direct
{
    internal delegate bool DirectSend(byte[] datagram, int length, IPEndPoint to);

    internal sealed class DirectPath
    {
        public static readonly TimeSpan OpeningProbeInterval = TimeSpan.FromMilliseconds(100);
        public static readonly TimeSpan OpeningPatience = TimeSpan.FromSeconds(10);
        public static readonly TimeSpan ProbeInterval = TimeSpan.FromMilliseconds(500);
        public static readonly TimeSpan AnswerIsLateAfter = TimeSpan.FromMilliseconds(750);
        public static readonly TimeSpan DeadAfter = TimeSpan.FromMilliseconds(1500);
        public static readonly TimeSpan ProvenAfter = TimeSpan.FromSeconds(3);
        public static readonly TimeSpan AsFastAsRelay = TimeSpan.FromMilliseconds(5);
        public static readonly TimeSpan SlowerThanRelay = TimeSpan.FromMilliseconds(30);
        public static readonly TimeSpan SlowPatience = TimeSpan.FromSeconds(5);
        public static readonly TimeSpan FirstWait = TimeSpan.FromSeconds(10);
        public static readonly TimeSpan LongestWait = TimeSpan.FromMinutes(5);
        public static readonly TimeSpan LongestFrame = TimeSpan.FromMilliseconds(250);
        private const byte DirectFlag = 1 << 4;
        private const byte KindMask = 0x0F;
        private const uint RttIsUnknown = 0;
        private const uint EpochsBetweenLateRounds = 10;

        private readonly ushort peer;
        private readonly bool isHost;
        private readonly DirectSend send;
        private readonly DirectCipher cipher = new DirectCipher();
        private readonly byte[] outgoing = new byte[DirectPacket.MaxPlain];
        private readonly byte[] incoming = new byte[DirectPacket.MaxPlain];
        private readonly byte[] datagram = new byte[DirectPacket.MaxSize];
        private DirectKeys? current;
        private DirectKeys? previous;
        private IPEndPoint? published;
        private IPEndPoint? local;
        private IPEndPoint? reflected;
        private IPEndPoint? remote;
        private TimeSpan openingEnds;
        private TimeSpan nextProbe;
        private TimeSpan lastAnswer;
        private TimeSpan openSince;
        private TimeSpan usedSince;
        private TimeSpan usableFrom;
        private TimeSpan wait = FirstWait;
        private TimeSpan? slowSince;
        private TimeSpan? lastFrame;
        private TimeSpan stoodStillUntil;
        private TimeSpan? peerToNode;
        private SmoothedRtt rtt;
        private TimeSpan? lookingSince;
        private TimeSpan? openedIn;
        private TimeSpan directRtt;
        private TimeSpan? relayRtt;
        private bool wasUsed;
        private uint silentFalls;
        private uint slowFalls;

        public DirectPath(ushort peer, bool isHost, DirectSend send)
        {
            this.peer = peer;
            this.isHost = isHost;
            this.send = send;
        }

        public bool IsOpen => remote != null;

        public bool IsUsed { get; private set; }

        public TimeSpan? Rtt => IsOpen ? rtt.Value : null;

        public DirectReport? Report(TimeSpan now)
        {
            if (openedIn == null)
            {
                return lookingSince != null && now - lookingSince >= OpeningPatience ? new DirectReport { Result = RelayWire.WayNotFound } : null;
            }

            return relayRtt == null ? null : new DirectReport
            {
                Result = wasUsed ? RelayWire.WayUsed : RelayWire.WayOpen,
                OpeningMs = Milliseconds(openedIn.Value),
                DirectRttMs = Milliseconds(directRtt),
                RelayRttMs = Milliseconds(relayRtt.Value),
                SilentFalls = silentFalls,
                SlowFalls = slowFalls,
            };
        }

        public bool Renew(DirectKey key, TimeSpan now)
        {
            if (key.Key.Length != DirectCipher.KeyLength || !TryReadAddress(key.Address, out IPEndPoint? address))
            {
                return false;
            }

            previous = current;
            current = new DirectKeys(key.Key, key.Epoch, peer, isHost, now);
            TryReadAddress(key.LocalAddress, out IPEndPoint? inside);
            bool moved = !address!.Equals(published) || !Equals(inside, local);
            published = address;
            local = inside;
            if (!IsOpen && (moved || BeginsARound(key.Epoch)))
            {
                LookForAWay(now);
            }

            return true;
        }

        public void Tick(TimeSpan now, TimeSpan? toNode)
        {
            Notice(now);
            previous = previous?.IsOver(now) == true ? null : previous;
            current = current?.IsOver(now) == true ? null : current;
            if (IsOpen && (current == null || now - lastAnswer >= DeadAfter))
            {
                Fall(now);
            }

            if (current == null)
            {
                return;
            }

            Probe(now, toNode);
            Choose(now, toNode);
        }

        public bool TrySend(ReadOnlySpan<byte> payload)
        {
            DirectKeys? shared = current?.PeerHasIt == true ? current : previous?.PeerHasIt == true ? previous : null;
            if (!IsUsed || shared == null || payload.Length > RelayWire.FrameBudget)
            {
                return false;
            }

            RelayWire.WriteDataHeader(outgoing, peer);
            outgoing[0] |= DirectFlag;
            payload.CopyTo(outgoing.AsSpan(RelayWire.HeaderSize));
            return Send(shared, RelayWire.HeaderSize + payload.Length, remote!);
        }

        public bool TryRead(byte[] received, int length, IPEndPoint from, TimeSpan now, out ReadOnlySpan<byte> payload)
        {
            Notice(now);
            payload = default;
            if (!DirectPacket.TryReadHeader(received.AsSpan(0, length), out uint epoch, out _, out ulong sequence))
            {
                return false;
            }

            DirectKeys? keys = epoch == current?.Epoch ? current : epoch == previous?.Epoch ? previous : null;
            if (keys == null || !keys.TryOpen(cipher, sequence, received, length, incoming, out int plainLength))
            {
                return false;
            }

            Span<byte> message = incoming.AsSpan(0, plainLength);
            if (message.Length == 0 || (message[0] & ~KindMask) != DirectFlag)
            {
                return false;
            }

            message[0] &= KindMask;
            if (!RelayWire.TryReadHeader(message, out RelayHeader header))
            {
                return false;
            }

            payload = message.Slice(RelayWire.HeaderSize);
            if (header.Kind == RelayMessageKind.Data)
            {
                return true;
            }

            ReadControl(keys, payload, from, now);
            payload = default;
            return false;
        }

        private static bool TryReadAddress(string text, out IPEndPoint? address)
        {
            address = null;
            int colon = text.LastIndexOf(':');
            if (colon <= 0
                || !IPAddress.TryParse(text.Substring(0, colon), out IPAddress? ip)
                || !ushort.TryParse(text.Substring(colon + 1), out ushort port)
                || port == 0)
            {
                return false;
            }

            address = new IPEndPoint(ip, port);
            return true;
        }

        private static bool BeginsARound(uint epoch) => (epoch & (epoch - 1)) == 0 && epoch < EpochsBetweenLateRounds || epoch % EpochsBetweenLateRounds == 0;

        private void Notice(TimeSpan now)
        {
            TimeSpan stoodStill = now - (lastFrame ?? now) - LongestFrame;
            lastFrame = now;
            if (stoodStill > TimeSpan.Zero)
            {
                lastAnswer += stoodStill;
                stoodStillUntil = now;
            }
        }

        private void LookForAWay(TimeSpan now)
        {
            lookingSince ??= now;
            openingEnds = now + OpeningPatience;
            nextProbe = now;
        }

        private void Fall(TimeSpan now)
        {
            remote = null;
            rtt = default;
            if (IsUsed)
            {
                silentFalls++;
                BackToRelay(now);
            }

            LookForAWay(now);
        }

        private void BackToRelay(TimeSpan now)
        {
            IsUsed = false;
            slowSince = null;
            if (now - usedSince >= LongestWait)
            {
                wait = FirstWait;
            }

            usableFrom = now + wait;
            wait = wait + wait < LongestWait ? wait + wait : LongestWait;
        }

        private void Probe(TimeSpan now, TimeSpan? toNode)
        {
            if (now < nextProbe)
            {
                return;
            }

            if (remote != null)
            {
                nextProbe = now + (now - lastAnswer >= AnswerIsLateAfter ? OpeningProbeInterval : ProbeInterval);
                DirectProbe heartbeat = ProbeAt(now, toNode);
                SendControl(current!, heartbeat, remote);
                if (!current!.PeerHasIt && previous != null)
                {
                    SendControl(previous, heartbeat, remote);
                }

                return;
            }

            if (now >= openingEnds)
            {
                return;
            }

            nextProbe = now + OpeningProbeInterval;
            DirectProbe probe = ProbeAt(now, toNode);
            probe.Padding = new byte[DirectPacket.MaxPlain - RelayWire.Control(peer, probe).Length];
            SendControl(current!, probe, published!);
            if (local != null)
            {
                SendControl(current!, probe, local);
            }

            if (reflected != null)
            {
                SendControl(current!, probe, reflected);
            }
        }

        private static uint Milliseconds(TimeSpan time) => (uint)Math.Max(1, Math.Round(time.TotalMilliseconds));

        private static DirectProbe ProbeAt(TimeSpan now, TimeSpan? toNode) => new DirectProbe
        {
            Stamp = unchecked((ulong)now.Ticks),
            NodeRttMs = toNode == null ? RttIsUnknown : Milliseconds(toNode.Value),
        };

        private void SendControl(DirectKeys keys, object control, IPEndPoint to)
        {
            byte[] message = RelayWire.Control(peer, control);
            message[0] |= DirectFlag;
            message.CopyTo(outgoing, 0);
            Send(keys, message.Length, to);
        }

        private bool Send(DirectKeys keys, int length, IPEndPoint to) =>
            send(datagram, keys.Seal(cipher, outgoing, length, datagram), to);

        private void Choose(TimeSpan now, TimeSpan? toNode)
        {
            if (rtt.Value == null || toNode == null || peerToNode == null)
            {
                return;
            }

            directRtt = rtt.Value.Value;
            relayRtt = toNode.Value + peerToNode.Value;
            TimeSpan slower = directRtt - relayRtt.Value;
            if (!IsUsed)
            {
                if (now - openSince >= ProvenAfter && now >= usableFrom && slower <= AsFastAsRelay)
                {
                    IsUsed = true;
                    wasUsed = true;
                    usedSince = now;
                }

                return;
            }

            if (slower <= SlowerThanRelay)
            {
                slowSince = null;
                return;
            }

            slowSince ??= now;
            if (now - slowSince >= SlowPatience)
            {
                slowFalls++;
                BackToRelay(now);
            }
        }

        private void ReadControl(DirectKeys keys, ReadOnlySpan<byte> body, IPEndPoint from, TimeSpan now)
        {
            RelayWire.TryReadControl(body, out object? control);
            switch (control)
            {
                case DirectProbe probe:
                    peerToNode = probe.NodeRttMs == RttIsUnknown ? (TimeSpan?)null : TimeSpan.FromMilliseconds(probe.NodeRttMs);
                    if (!from.Equals(published) && !from.Equals(local))
                    {
                        reflected = from;
                    }

                    SendControl(keys, new DirectProbeAnswer { Stamp = probe.Stamp }, from);
                    break;
                case DirectProbeAnswer answer:
                    HearAnswer(answer, from, now);
                    break;
            }
        }

        private void HearAnswer(DirectProbeAnswer answer, IPEndPoint from, TimeSpan now)
        {
            TimeSpan asked = TimeSpan.FromTicks(unchecked((long)answer.Stamp));
            TimeSpan sample = now - asked;
            if (sample < TimeSpan.Zero || sample >= DeadAfter || (remote != null && !from.Equals(remote)))
            {
                return;
            }

            if (remote == null)
            {
                remote = from;
                openSince = now;
                openedIn ??= now - lookingSince;
                nextProbe = now + ProbeInterval;
            }

            lastAnswer = now;
            if (asked >= stoodStillUntil)
            {
                rtt.Add(sample);
            }
        }
    }
}
