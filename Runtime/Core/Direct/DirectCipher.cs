using System;
using System.Buffers.Binary;
using System.Text;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Digests;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Modes;
using Org.BouncyCastle.Crypto.Parameters;

namespace Fomoxa.Relay.Direct
{
    internal sealed class DirectCipher
    {
        public const int KeyLength = 32;
        public const int TagLength = 16;
        private const int NonceLength = 12;

        private static readonly byte[] HostToClient = Encoding.ASCII.GetBytes("fomoxa direct host to client");
        private static readonly byte[] ClientToHost = Encoding.ASCII.GetBytes("fomoxa direct client to host");

        private readonly ChaCha20Poly1305 aead = new ChaCha20Poly1305();
        private readonly byte[] nonce = new byte[NonceLength];

        public static KeyParameter Derive(byte[] pairKey, bool fromHost)
        {
            var hkdf = new HkdfBytesGenerator(new Sha256Digest());
            hkdf.Init(new HkdfParameters(pairKey, null, fromHost ? HostToClient : ClientToHost));
            var key = new byte[KeyLength];
            hkdf.GenerateBytes(key, 0, KeyLength);
            return new KeyParameter(key);
        }

        public int Seal(KeyParameter key, ulong sequence, byte[] plain, int plainLength, byte[] datagram, int headerLength)
        {
            Start(true, key, sequence, datagram, headerLength);
            int written = aead.ProcessBytes(plain, 0, plainLength, datagram, headerLength);
            return headerLength + written + aead.DoFinal(datagram, headerLength + written);
        }

        public bool TryOpen(KeyParameter key, ulong sequence, byte[] datagram, int headerLength, int length, byte[] plain, out int plainLength)
        {
            plainLength = 0;
            if (length < headerLength + TagLength)
            {
                return false;
            }

            Start(false, key, sequence, datagram, headerLength);
            try
            {
                int written = aead.ProcessBytes(datagram, headerLength, length - headerLength, plain, 0);
                plainLength = written + aead.DoFinal(plain, written);
                return true;
            }
            catch (InvalidCipherTextException)
            {
                return false;
            }
        }

        private void Start(bool seals, KeyParameter key, ulong sequence, byte[] associated, int associatedLength)
        {
            BinaryPrimitives.WriteUInt64LittleEndian(nonce.AsSpan(NonceLength - sizeof(ulong)), sequence);
            aead.Init(seals, new AeadParameters(key, TagLength * 8, nonce));
            aead.ProcessAadBytes(associated, 0, associatedLength);
        }
    }
}
