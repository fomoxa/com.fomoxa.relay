using System;
using System.Buffers.Binary;
using FomoxaRelayWireCodecs;

namespace Fomoxa.Relay.Wire
{
    internal enum RelayMessageKind : byte
    {
        Data = 0,
        Control = 1,
    }

    internal readonly struct RelayHeader
    {
        public RelayHeader(RelayMessageKind kind, ushort peer)
        {
            Kind = kind;
            Peer = peer;
        }

        public RelayMessageKind Kind { get; }

        public ushort Peer { get; }
    }

    internal static class RelayWire
    {
        public const int HeaderSize = 3;
        public const int FrameBudget = 1172;

        public const ushort PeerJoinedId = 1;
        public const ushort PeerLeftId = 2;
        public const ushort RoomClosedId = 3;
        public const ushort RefusedId = 4;
        public const ushort KickId = 5;
        public const ushort PingId = 6;
        public const ushort PongId = 7;
        public const ushort BanId = 8;
        public const ushort DirectOfferId = 9;
        public const ushort DirectReadyId = 10;
        public const ushort DirectKeyId = 11;
        public const ushort DirectKeyReceivedId = 12;
        public const ushort DirectClosedId = 13;
        public const ushort DirectProbeId = 14;
        public const ushort DirectProbeAnswerId = 15;
        public const ushort DirectReportId = 16;
        public const ushort BackupPartId = 17;
        public const ushort BackupPartReceivedId = 18;
        public const ushort BackupWantedId = 19;
        public const ushort RoomReadyId = 20;

        public const int BackupPartBytes = 1024;
        public const int MaxBackupParts = 64;
        public const int MaxBackupBytes = BackupPartBytes * MaxBackupParts;

        public const byte WayNotFound = 1;
        public const byte WayOpen = 2;
        public const byte WayUsed = 3;

        public const byte LeftTimedOut = 1;
        public const byte LeftKicked = 2;
        public const byte LeftDisconnected = 3;

        public const byte RoleHost = 1;
        public const byte RoleClient = 2;

        public static byte[] Data(ushort peer, ReadOnlySpan<byte> payload)
        {
            var message = new byte[HeaderSize + payload.Length];
            WriteDataHeader(message, peer);
            payload.CopyTo(message.AsSpan(HeaderSize));
            return message;
        }

        public static void WriteDataHeader(Span<byte> message, ushort peer)
        {
            message[0] = (byte)RelayMessageKind.Data;
            BinaryPrimitives.WriteUInt16LittleEndian(message.Slice(1, 2), peer);
        }

        public static byte[] Control(ushort peer, object control)
        {
            var writer = new Writer();
            writer.WriteU8((byte)RelayMessageKind.Control);
            writer.WriteU16(peer);
            switch (control)
            {
                case PeerJoined joined:
                    writer.WriteU16(PeerJoinedId);
                    PeerJoinedWireCodec.Encode(writer, joined);
                    break;
                case PeerLeft left:
                    writer.WriteU16(PeerLeftId);
                    PeerLeftWireCodec.Encode(writer, left);
                    break;
                case RoomClosed closed:
                    writer.WriteU16(RoomClosedId);
                    RoomClosedWireCodec.Encode(writer, closed);
                    break;
                case Refused refused:
                    writer.WriteU16(RefusedId);
                    RefusedWireCodec.Encode(writer, refused);
                    break;
                case Kick kick:
                    writer.WriteU16(KickId);
                    KickWireCodec.Encode(writer, kick);
                    break;
                case Ping ping:
                    writer.WriteU16(PingId);
                    PingWireCodec.Encode(writer, ping);
                    break;
                case Pong pong:
                    writer.WriteU16(PongId);
                    PongWireCodec.Encode(writer, pong);
                    break;
                case Ban ban:
                    writer.WriteU16(BanId);
                    BanWireCodec.Encode(writer, ban);
                    break;
                case DirectOffer directOffer:
                    writer.WriteU16(DirectOfferId);
                    DirectOfferWireCodec.Encode(writer, directOffer);
                    break;
                case DirectReady directReady:
                    writer.WriteU16(DirectReadyId);
                    DirectReadyWireCodec.Encode(writer, directReady);
                    break;
                case DirectKey directKey:
                    writer.WriteU16(DirectKeyId);
                    DirectKeyWireCodec.Encode(writer, directKey);
                    break;
                case DirectKeyReceived directKeyReceived:
                    writer.WriteU16(DirectKeyReceivedId);
                    DirectKeyReceivedWireCodec.Encode(writer, directKeyReceived);
                    break;
                case DirectClosed directClosed:
                    writer.WriteU16(DirectClosedId);
                    DirectClosedWireCodec.Encode(writer, directClosed);
                    break;
                case DirectProbe directProbe:
                    writer.WriteU16(DirectProbeId);
                    DirectProbeWireCodec.Encode(writer, directProbe);
                    break;
                case DirectProbeAnswer directProbeAnswer:
                    writer.WriteU16(DirectProbeAnswerId);
                    DirectProbeAnswerWireCodec.Encode(writer, directProbeAnswer);
                    break;
                case DirectReport directReport:
                    writer.WriteU16(DirectReportId);
                    DirectReportWireCodec.Encode(writer, directReport);
                    break;
                case BackupPart backupPart:
                    writer.WriteU16(BackupPartId);
                    BackupPartWireCodec.Encode(writer, backupPart);
                    break;
                case BackupPartReceived backupPartReceived:
                    writer.WriteU16(BackupPartReceivedId);
                    BackupPartReceivedWireCodec.Encode(writer, backupPartReceived);
                    break;
                case BackupWanted backupWanted:
                    writer.WriteU16(BackupWantedId);
                    BackupWantedWireCodec.Encode(writer, backupWanted);
                    break;
                case RoomReady roomReady:
                    writer.WriteU16(RoomReadyId);
                    RoomReadyWireCodec.Encode(writer, roomReady);
                    break;
                default:
                    throw new ArgumentException($"{control.GetType().Name} is not a Wire control message", nameof(control));
            }

            return writer.ToArray();
        }

        public static bool TryReadHeader(ReadOnlySpan<byte> message, out RelayHeader header)
        {
            header = default;
            if (message.Length < HeaderSize || message[0] > (byte)RelayMessageKind.Control)
            {
                return false;
            }

            header = new RelayHeader((RelayMessageKind)message[0], BinaryPrimitives.ReadUInt16LittleEndian(message.Slice(1, 2)));
            return true;
        }

        public static bool TryReadControl(ReadOnlySpan<byte> body, out object? control)
        {
            control = null;
            if (body.Length < 2)
            {
                return false;
            }

            var reader = new Reader(body.Slice(2));
            try
            {
                switch (BinaryPrimitives.ReadUInt16LittleEndian(body))
                {
                    case PeerJoinedId:
                        var joined = new PeerJoined();
                        PeerJoinedWireCodec.Decode(ref reader, ref joined);
                        control = joined;
                        return true;
                    case PeerLeftId:
                        var left = new PeerLeft();
                        PeerLeftWireCodec.Decode(ref reader, ref left);
                        control = left;
                        return true;
                    case RoomClosedId:
                        var closed = new RoomClosed();
                        RoomClosedWireCodec.Decode(ref reader, ref closed);
                        control = closed;
                        return true;
                    case RefusedId:
                        var refused = new Refused();
                        RefusedWireCodec.Decode(ref reader, ref refused);
                        control = refused;
                        return true;
                    case KickId:
                        var kick = new Kick();
                        KickWireCodec.Decode(ref reader, ref kick);
                        control = kick;
                        return true;
                    case PingId:
                        var ping = new Ping();
                        PingWireCodec.Decode(ref reader, ref ping);
                        control = ping;
                        return true;
                    case PongId:
                        var pong = new Pong();
                        PongWireCodec.Decode(ref reader, ref pong);
                        control = pong;
                        return true;
                    case BanId:
                        var ban = new Ban();
                        BanWireCodec.Decode(ref reader, ref ban);
                        control = ban;
                        return true;
                    case DirectOfferId:
                        var directOffer = new DirectOffer();
                        DirectOfferWireCodec.Decode(ref reader, ref directOffer);
                        control = directOffer;
                        return true;
                    case DirectReadyId:
                        var directReady = new DirectReady();
                        DirectReadyWireCodec.Decode(ref reader, ref directReady);
                        control = directReady;
                        return true;
                    case DirectKeyId:
                        var directKey = new DirectKey();
                        DirectKeyWireCodec.Decode(ref reader, ref directKey);
                        control = directKey;
                        return true;
                    case DirectKeyReceivedId:
                        var directKeyReceived = new DirectKeyReceived();
                        DirectKeyReceivedWireCodec.Decode(ref reader, ref directKeyReceived);
                        control = directKeyReceived;
                        return true;
                    case DirectClosedId:
                        var directClosed = new DirectClosed();
                        DirectClosedWireCodec.Decode(ref reader, ref directClosed);
                        control = directClosed;
                        return true;
                    case DirectProbeId:
                        var directProbe = new DirectProbe();
                        DirectProbeWireCodec.Decode(ref reader, ref directProbe);
                        control = directProbe;
                        return true;
                    case DirectProbeAnswerId:
                        var directProbeAnswer = new DirectProbeAnswer();
                        DirectProbeAnswerWireCodec.Decode(ref reader, ref directProbeAnswer);
                        control = directProbeAnswer;
                        return true;
                    case DirectReportId:
                        var directReport = new DirectReport();
                        DirectReportWireCodec.Decode(ref reader, ref directReport);
                        control = directReport;
                        return true;
                    case BackupPartId:
                        var backupPart = new BackupPart();
                        BackupPartWireCodec.Decode(ref reader, ref backupPart);
                        control = backupPart;
                        return true;
                    case BackupPartReceivedId:
                        var backupPartReceived = new BackupPartReceived();
                        BackupPartReceivedWireCodec.Decode(ref reader, ref backupPartReceived);
                        control = backupPartReceived;
                        return true;
                    case BackupWantedId:
                        var backupWanted = new BackupWanted();
                        BackupWantedWireCodec.Decode(ref reader, ref backupWanted);
                        control = backupWanted;
                        return true;
                    case RoomReadyId:
                        var roomReady = new RoomReady();
                        RoomReadyWireCodec.Decode(ref reader, ref roomReady);
                        control = roomReady;
                        return true;
                    default:
                        return false;
                }
            }
            catch (DecodeException)
            {
                control = null;
                return false;
            }
        }

        public static byte[] Grant(RelayGrantData grant)
        {
            var writer = new Writer();
            RelayGrantDataWireCodec.Encode(writer, grant);
            return writer.ToArray();
        }

        public static bool TryReadGrant(ReadOnlySpan<byte> data, out RelayGrantData? grant)
        {
            var read = new RelayGrantData();
            var reader = new Reader(data);
            try
            {
                RelayGrantDataWireCodec.Decode(ref reader, ref read);
            }
            catch (DecodeException)
            {
                grant = null;
                return false;
            }

            grant = read;
            return true;
        }
    }
}
