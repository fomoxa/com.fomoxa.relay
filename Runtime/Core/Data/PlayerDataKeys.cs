using System;
using System.Collections.Generic;
using Fomoxa.Relay.Data;
using Org.BouncyCastle.Security;

namespace Fomoxa.Relay
{
    public sealed class PlayerDataKeys
    {
        public const int KeyLength = 32;
        private const string AnyName = "any";
        private readonly Dictionary<uint, byte[]> roots = new Dictionary<uint, byte[]>();

        public PlayerDataKeys(uint number, byte[] rootKey)
        {
            Number = number;
            Add(number, rootKey);
        }

        public uint Number { get; }

        public static byte[] NewRootKey()
        {
            var key = new byte[KeyLength];
            new SecureRandom().NextBytes(key);
            return key;
        }

        public PlayerDataKeys AlsoReads(uint number, byte[] rootKey)
        {
            Add(number, rootKey);
            return this;
        }

        public byte[] KeyOf(string appId, string userId, string group) =>
            PlayerDataCipher.KeyOf(Root, appId, new PlayerDataSlot(userId, group, AnyName));

        public byte[] SharedKeyOf(string appId, string spaceId, string group) =>
            PlayerDataCipher.KeyOf(Root, appId, PlayerDataSlot.Shared(spaceId, group, AnyName));

        public override string ToString() => $"key {Number} of {roots.Count}";

        internal byte[] Root => roots[Number];

        internal bool TryRoot(uint number, out byte[] rootKey) => roots.TryGetValue(number, out rootKey!);

        private void Add(uint number, byte[] rootKey)
        {
            if (rootKey == null || rootKey.Length != KeyLength)
            {
                throw new ArgumentException($"a root key has {KeyLength} bytes; make one with PlayerDataKeys.NewRootKey()", nameof(rootKey));
            }

            if (roots.ContainsKey(number))
            {
                throw new ArgumentException($"there is a key {number} already", nameof(number));
            }

            roots.Add(number, (byte[])rootKey.Clone());
        }
    }
}
