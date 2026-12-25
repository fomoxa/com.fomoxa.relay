using System;
using System.Buffers.Binary;
using System.Text;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Digests;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Modes;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Security;

namespace Fomoxa.Relay.Data
{
    internal static class PlayerDataCipher
    {
        public const int NonceLength = 12;
        private const int MarkLength = 4;
        private const int BoundLength = MarkLength + sizeof(uint);
        private const int HeaderLength = BoundLength + NonceLength;
        private const int TagLength = 16;
        private const string KeyPurpose = "fomoxa player data key 1";

        private static readonly byte[] Mark = Encoding.ASCII.GetBytes("FPD1");
        private static readonly SecureRandom Random = new SecureRandom();

        public static byte[] KeyOf(byte[] rootKey, string appId, string userId, string group)
        {
            var hkdf = new HkdfBytesGenerator(new Sha256Digest());
            hkdf.Init(new HkdfParameters(rootKey, null, Joined(KeyPurpose, appId, userId, group)));
            var key = new byte[PlayerDataKeys.KeyLength];
            hkdf.GenerateBytes(key, 0, key.Length);
            return key;
        }

        public static byte[] Seal(PlayerDataKeys keys, string appId, string userId, string group, string name, byte[] plain)
        {
            var nonce = new byte[NonceLength];
            Random.NextBytes(nonce);
            return Seal(keys, appId, userId, group, name, plain, nonce);
        }

        public static byte[] Seal(PlayerDataKeys keys, string appId, string userId, string group, string name, byte[] plain, byte[] nonce)
        {
            var sealedValue = new byte[HeaderLength + plain.Length + TagLength];
            Mark.CopyTo(sealedValue, 0);
            BinaryPrimitives.WriteUInt32LittleEndian(sealedValue.AsSpan(MarkLength), keys.Number);
            nonce.CopyTo(sealedValue, BoundLength);
            ChaCha20Poly1305 aead = Start(true, keys.KeyOf(appId, userId, group), sealedValue, Joined(appId, userId, group, name));
            int written = aead.ProcessBytes(plain, 0, plain.Length, sealedValue, HeaderLength);
            aead.DoFinal(sealedValue, HeaderLength + written);
            return sealedValue;
        }

        public static bool IsSealed(byte[] value) => value.Length >= HeaderLength + TagLength && value.AsSpan(0, MarkLength).SequenceEqual(Mark);

        public static bool TryOpen(PlayerDataKeys keys, string appId, string userId, string group, string name, byte[] value, out byte[] plain)
        {
            plain = Array.Empty<byte>();
            if (!IsSealed(value) || !keys.TryRoot(BinaryPrimitives.ReadUInt32LittleEndian(value.AsSpan(MarkLength)), out byte[] rootKey))
            {
                return false;
            }

            ChaCha20Poly1305 aead = Start(false, KeyOf(rootKey, appId, userId, group), value, Joined(appId, userId, group, name));
            var opened = new byte[value.Length - HeaderLength - TagLength];
            try
            {
                int written = aead.ProcessBytes(value, HeaderLength, value.Length - HeaderLength, opened, 0);
                aead.DoFinal(opened, written);
            }
            catch (InvalidCipherTextException)
            {
                return false;
            }

            plain = opened;
            return true;
        }

        private static ChaCha20Poly1305 Start(bool isSealing, byte[] key, byte[] value, byte[] place)
        {
            var nonce = new byte[NonceLength];
            Array.Copy(value, BoundLength, nonce, 0, NonceLength);
            var aead = new ChaCha20Poly1305();
            aead.Init(isSealing, new AeadParameters(new KeyParameter(key), TagLength * 8, nonce));
            aead.ProcessAadBytes(value, 0, BoundLength);
            aead.ProcessAadBytes(place, 0, place.Length);
            return aead;
        }

        private static byte[] Joined(params string[] parts) => Encoding.UTF8.GetBytes(string.Join("\0", parts));
    }
}
