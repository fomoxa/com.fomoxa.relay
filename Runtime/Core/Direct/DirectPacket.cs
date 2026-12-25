using System;
using System.Buffers.Binary;
using Fomoxa.Relay.Wire;

namespace Fomoxa.Relay.Direct
{
    internal static class DirectPacket
    {
        public const int HeaderSize = 17;
        public const int MaxPlain = RelayWire.HeaderSize + RelayWire.FrameBudget;
        public const int MaxSize = HeaderSize + MaxPlain + DirectCipher.TagLength;
        public const byte SeenFromKind = 4;
        public const byte SeenKind = 5;
        public const byte PeerKind = 6;
        private const int PeerOffset = 4;
        private const int KindOffset = 8;
        private const int SequenceOffset = 9;

        public static void WriteHeader(Span<byte> datagram, uint epoch, ushort peer, ulong sequence)
        {
            datagram.Slice(0, HeaderSize).Clear();
            BinaryPrimitives.WriteUInt32LittleEndian(datagram, epoch);
            BinaryPrimitives.WriteUInt16LittleEndian(datagram.Slice(PeerOffset), peer);
            datagram[KindOffset] = PeerKind;
            BinaryPrimitives.WriteUInt64LittleEndian(datagram.Slice(SequenceOffset), sequence);
        }

        public static bool TryReadHeader(ReadOnlySpan<byte> datagram, out uint epoch, out ushort peer, out ulong sequence)
        {
            epoch = 0;
            peer = 0;
            sequence = 0;
            if (datagram.Length < HeaderSize + DirectCipher.TagLength || datagram.Length > MaxSize || datagram[KindOffset] != PeerKind)
            {
                return false;
            }

            epoch = BinaryPrimitives.ReadUInt32LittleEndian(datagram);
            peer = BinaryPrimitives.ReadUInt16LittleEndian(datagram.Slice(PeerOffset));
            sequence = BinaryPrimitives.ReadUInt64LittleEndian(datagram.Slice(SequenceOffset));
            return true;
        }

        public static byte[] Question(ulong sessionId, ulong stamp)
        {
            var question = new byte[HeaderSize];
            BinaryPrimitives.WriteUInt64LittleEndian(question, sessionId);
            question[KindOffset] = SeenFromKind;
            BinaryPrimitives.WriteUInt64LittleEndian(question.AsSpan(SequenceOffset), stamp);
            return question;
        }

        public static bool IsAnswerTo(ReadOnlySpan<byte> question, ReadOnlySpan<byte> datagram) =>
            datagram.Length == HeaderSize
            && datagram[KindOffset] == SeenKind
            && datagram.Slice(0, KindOffset).SequenceEqual(question.Slice(0, KindOffset))
            && datagram.Slice(SequenceOffset).SequenceEqual(question.Slice(SequenceOffset));
    }
}
