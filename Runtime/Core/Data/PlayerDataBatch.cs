using System;
using System.Collections.Generic;

namespace Fomoxa.Relay
{
    public sealed class PlayerDataBatch
    {
        private readonly List<PlayerDataWrite> writes = new List<PlayerDataWrite>();

        internal IReadOnlyList<PlayerDataWrite> Writes => writes;

        public PlayerDataBatch Create(string userId, string group, string name, byte[] value) =>
            Create(new PlayerDataSlot(userId, group, name), value);

        public PlayerDataBatch Create(PlayerDataSlot slot, byte[] value) =>
            Add(new PlayerDataWrite(slot, Required(value), null, mustBeAbsent: true));

        public PlayerDataBatch Create<T>(string userId, string group, string name, T value)
            where T : class, new() =>
            Create(new PlayerDataSlot(userId, group, name), value);

        public PlayerDataBatch Create<T>(PlayerDataSlot slot, T value)
            where T : class, new() =>
            Add(new PlayerDataWrite(slot, null, null, mustBeAbsent: true, Required(value)));

        public PlayerDataBatch Save(PlayerDataItem read, byte[] value)
        {
            Require(read);
            return Add(new PlayerDataWrite(read.Slot, Required(value), read.Version, mustBeAbsent: false));
        }

        public PlayerDataBatch Save<T>(PlayerDataItem read, T value)
            where T : class, new()
        {
            Require(read);
            return Add(new PlayerDataWrite(read.Slot, null, read.Version, mustBeAbsent: false, Required(value)));
        }

        public PlayerDataBatch Overwrite(string userId, string group, string name, byte[] value) =>
            Overwrite(new PlayerDataSlot(userId, group, name), value);

        public PlayerDataBatch Overwrite(PlayerDataSlot slot, byte[] value) =>
            Add(new PlayerDataWrite(slot, Required(value), null, mustBeAbsent: false));

        public PlayerDataBatch Overwrite<T>(string userId, string group, string name, T value)
            where T : class, new() =>
            Overwrite(new PlayerDataSlot(userId, group, name), value);

        public PlayerDataBatch Overwrite<T>(PlayerDataSlot slot, T value)
            where T : class, new() =>
            Add(new PlayerDataWrite(slot, null, null, mustBeAbsent: false, Required(value)));

        public PlayerDataBatch Delete(PlayerDataItem read)
        {
            Require(read);
            return Add(new PlayerDataWrite(read.Slot, null, read.Version, mustBeAbsent: false));
        }

        private static T Required<T>(T value)
            where T : class => value ?? throw new ArgumentNullException(nameof(value));

        private static void Require(PlayerDataItem read)
        {
            if (read == null)
            {
                throw new ArgumentNullException(nameof(read), "read the item first, or create it");
            }
        }

        private PlayerDataBatch Add(PlayerDataWrite write)
        {
            writes.Add(write);
            return this;
        }
    }

    internal sealed class PlayerDataWrite
    {
        private readonly object? model;

        public PlayerDataWrite(PlayerDataSlot slot, byte[]? value, long? version, bool mustBeAbsent, object? model = null)
        {
            Slot = slot ?? throw new ArgumentNullException(nameof(slot));
            Value = value == null ? null : (byte[])value.Clone();
            Version = version;
            MustBeAbsent = mustBeAbsent;
            this.model = model;
        }

        public PlayerDataSlot Slot { get; }

        public byte[]? Value { get; }

        public long? Version { get; }

        public bool MustBeAbsent { get; }

        public PlayerDataWrite InBytes(IPlayerDataFormat? format) =>
            model == null ? this : new PlayerDataWrite(Slot, PlayerDataFormat.Write(format, model), Version, MustBeAbsent);
    }
}
