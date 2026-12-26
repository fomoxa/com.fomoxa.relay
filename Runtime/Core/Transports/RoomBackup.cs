using System;
using Fomoxa.Relay.Wire;

namespace Fomoxa.Relay.Transports
{
    internal sealed class RoomBackup
    {
        private readonly Func<TimeSpan> clock;
        private readonly Action<object> send;
        private uint number;
        private byte[] saving = Array.Empty<byte>();
        private byte[]? nextToSave;
        private PartWindow? unsaved;
        private PartWindow? unloaded;
        private byte[][] loading = Array.Empty<byte[]>();
        private PartWindow? unanswered;

        public RoomBackup(Func<TimeSpan> clock, Action<object> send)
        {
            this.clock = clock;
            this.send = send;
        }

        public bool IsSaved => unsaved == null;

        public bool IsLoaded { get; private set; }

        public byte[]? Loaded { get; private set; }

        public bool IsReady { get; private set; }

        public void Save(ReadOnlySpan<byte> state)
        {
            if (state.Length > RelayWire.MaxBackupBytes)
            {
                throw new ArgumentOutOfRangeException(nameof(state), state.Length, $"A backup is at most {RelayWire.MaxBackupBytes} bytes");
            }

            if (unsaved == null)
            {
                Begin(state.ToArray());
            }
            else
            {
                nextToSave = state.ToArray();
            }
        }

        public void Load()
        {
            if (!IsLoaded && unloaded == null)
            {
                unloaded = new PartWindow(1);
            }
        }

        public void SayReady()
        {
            if (!IsReady && unanswered == null)
            {
                unanswered = new PartWindow(1);
            }
        }

        public void Tick()
        {
            TimeSpan now = clock();
            unsaved?.AskForDue(now, SendPart);
            unloaded?.AskForDue(now, index => send(new BackupWanted { Index = (ushort)index }));
            unanswered?.AskForDue(now, _ => send(new RoomReady()));
        }

        public void Take(BackupPartReceived received)
        {
            if (unsaved == null || received.Number != number)
            {
                return;
            }

            unsaved.Done(received.Index);
            if (!unsaved.IsWhole)
            {
                return;
            }

            unsaved = null;
            if (nextToSave != null)
            {
                Begin(nextToSave);
                nextToSave = null;
            }
        }

        public void Take(BackupPart part)
        {
            if (unloaded == null)
            {
                return;
            }

            if (part.Count == 0)
            {
                EndLoading(null);
                return;
            }

            if (part.Index >= part.Count || part.Count > RelayWire.MaxBackupParts)
            {
                return;
            }

            if (loading.Length == 0)
            {
                loading = new byte[part.Count][];
                unloaded = new PartWindow(part.Count);
            }

            if (part.Count != loading.Length)
            {
                return;
            }

            loading[part.Index] = part.Data;
            unloaded.Done(part.Index);
            if (unloaded.IsWhole)
            {
                EndLoading(Joined(loading));
            }
        }

        public void Take(RoomReady _)
        {
            IsReady = true;
            unanswered = null;
        }

        private static byte[] Joined(byte[][] parts)
        {
            int length = 0;
            foreach (byte[] part in parts)
            {
                length += part.Length;
            }

            var whole = new byte[length];
            int at = 0;
            foreach (byte[] part in parts)
            {
                part.CopyTo(whole, at);
                at += part.Length;
            }

            return whole;
        }

        private void Begin(byte[] state)
        {
            number++;
            saving = state;
            unsaved = new PartWindow(Math.Max(1, (state.Length + RelayWire.BackupPartBytes - 1) / RelayWire.BackupPartBytes));
        }

        private void SendPart(int index)
        {
            int start = index * RelayWire.BackupPartBytes;
            int length = Math.Min(RelayWire.BackupPartBytes, saving.Length - start);
            send(new BackupPart
            {
                Number = number,
                Index = (ushort)index,
                Count = (ushort)unsaved!.Count,
                Data = saving.AsSpan(start, length).ToArray(),
            });
        }

        private void EndLoading(byte[]? state)
        {
            IsLoaded = true;
            Loaded = state;
            unloaded = null;
            loading = Array.Empty<byte[]>();
        }
    }
}
