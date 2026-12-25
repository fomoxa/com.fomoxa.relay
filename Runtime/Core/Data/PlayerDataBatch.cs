using System;
using System.Collections.Generic;

namespace Fomoxa.Relay
{
    public sealed class PlayerDataBatch
    {
        private readonly List<PlayerDataWrite> writes = new List<PlayerDataWrite>();

        internal IReadOnlyList<PlayerDataWrite> Writes => writes;

        public PlayerDataBatch Create(string userId, string group, string name, byte[] value) =>
            Add(new PlayerDataWrite(userId, group, name, Required(value), null, mustBeAbsent: true));

        public PlayerDataBatch Create<T>(string userId, string group, string name, T value)
            where T : class, new() =>
            Add(new PlayerDataWrite(userId, group, name, null, null, mustBeAbsent: true, Required(value)));

        public PlayerDataBatch Save(PlayerDataItem read, byte[] value)
        {
            Require(read);
            return Add(new PlayerDataWrite(read.UserId, read.Group, read.Name, Required(value), read.Version, mustBeAbsent: false));
        }

        public PlayerDataBatch Save<T>(PlayerDataItem read, T value)
            where T : class, new()
        {
            Require(read);
            return Add(new PlayerDataWrite(read.UserId, read.Group, read.Name, null, read.Version, mustBeAbsent: false, Required(value)));
        }

        public PlayerDataBatch Overwrite(string userId, string group, string name, byte[] value) =>
            Add(new PlayerDataWrite(userId, group, name, Required(value), null, mustBeAbsent: false));

        public PlayerDataBatch Overwrite<T>(string userId, string group, string name, T value)
            where T : class, new() =>
            Add(new PlayerDataWrite(userId, group, name, null, null, mustBeAbsent: false, Required(value)));

        public PlayerDataBatch Delete(PlayerDataItem read)
        {
            Require(read);
            return Add(new PlayerDataWrite(read.UserId, read.Group, read.Name, null, read.Version, mustBeAbsent: false));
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

        public PlayerDataWrite(string userId, string group, string name, byte[]? value, long? version, bool mustBeAbsent, object? model = null)
        {
            UserId = PlayerDataPath.Name(userId, nameof(userId));
            Group = PlayerDataPath.Name(group, nameof(group));
            Name = PlayerDataPath.Name(name, nameof(name));
            Value = value == null ? null : (byte[])value.Clone();
            Version = version;
            MustBeAbsent = mustBeAbsent;
            this.model = model;
        }

        public string UserId { get; }

        public string Group { get; }

        public string Name { get; }

        public byte[]? Value { get; }

        public long? Version { get; }

        public bool MustBeAbsent { get; }

        public PlayerDataWrite InBytes(IPlayerDataFormat? format) =>
            model == null ? this : new PlayerDataWrite(UserId, Group, Name, PlayerDataFormat.Write(format, model), Version, MustBeAbsent);
    }

    internal static class PlayerDataPath
    {
        public static string Name(string name, string parameter)
        {
            if (string.IsNullOrEmpty(name) || name == "." || name == "..")
            {
                throw new ArgumentException("a name is not empty and not . or ..", parameter);
            }

            return name;
        }

        public static string Item(string userId, string group, string name) =>
            $"players/{Uri.EscapeDataString(userId)}/data/{Uri.EscapeDataString(group)}/{Uri.EscapeDataString(name)}";
    }
}
