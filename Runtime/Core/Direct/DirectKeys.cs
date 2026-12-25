using System;
using Org.BouncyCastle.Crypto.Parameters;

namespace Fomoxa.Relay.Direct
{
    internal sealed class DirectKeys
    {
        public static readonly TimeSpan Life = TimeSpan.FromSeconds(60);
        private const int WindowWidth = 64;

        private readonly KeyParameter sealing;
        private readonly KeyParameter opening;
        private readonly ushort peer;
        private readonly TimeSpan ends;
        private ulong sent;
        private ulong highest;
        private ulong seen;

        public DirectKeys(byte[] pairKey, uint epoch, ushort peer, bool isHost, TimeSpan now)
        {
            sealing = DirectCipher.Derive(pairKey, isHost);
            opening = DirectCipher.Derive(pairKey, !isHost);
            Epoch = epoch;
            this.peer = peer;
            ends = now + Life;
        }

        public uint Epoch { get; }

        public bool PeerHasIt { get; private set; }

        public bool IsOver(TimeSpan now) => now >= ends;

        public int Seal(DirectCipher cipher, byte[] plain, int length, byte[] datagram)
        {
            sent++;
            DirectPacket.WriteHeader(datagram, Epoch, peer, sent);
            return cipher.Seal(sealing, sent, plain, length, datagram, DirectPacket.HeaderSize);
        }

        public bool TryOpen(DirectCipher cipher, ulong sequence, byte[] datagram, int length, byte[] plain, out int plainLength)
        {
            plainLength = 0;
            if (!IsFresh(sequence) || !cipher.TryOpen(opening, sequence, datagram, DirectPacket.HeaderSize, length, plain, out plainLength))
            {
                return false;
            }

            Mark(sequence);
            PeerHasIt = true;
            return true;
        }

        private bool IsFresh(ulong sequence)
        {
            if (sequence > highest)
            {
                return true;
            }

            ulong behind = highest - sequence;
            return sequence != 0 && behind < WindowWidth && (seen & (1UL << (int)behind)) == 0;
        }

        private void Mark(ulong sequence)
        {
            if (sequence > highest)
            {
                ulong ahead = sequence - highest;
                seen = ahead >= WindowWidth ? 1 : (seen << (int)ahead) | 1;
                highest = sequence;
                return;
            }

            seen |= 1UL << (int)(highest - sequence);
        }
    }
}
