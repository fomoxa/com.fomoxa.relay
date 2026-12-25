using System;
using System.Security.Cryptography;
using System.Text;

namespace Fomoxa.Relay
{
    public interface IDeviceIdStore
    {
        string? Load();

        void Save(string deviceId);
    }

    public static class DeviceId
    {
        public const string Prefix = "dev_";
        private const string Crockford = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
        private const int RandomBytes = 16;

        public static string LoadOrCreate(IDeviceIdStore store)
        {
            if (store == null)
            {
                throw new ArgumentNullException(nameof(store));
            }

            string? saved = store.Load();
            if (IsValid(saved))
            {
                return saved!;
            }

            string created = Create();
            store.Save(created);
            return created;
        }

        public static string Create()
        {
            var bytes = new byte[RandomBytes];
            using (var random = RandomNumberGenerator.Create())
            {
                random.GetBytes(bytes);
            }

            return Prefix + Base32(bytes);
        }

        public static bool IsValid(string? deviceId)
        {
            if (deviceId == null || !deviceId.StartsWith(Prefix, StringComparison.Ordinal))
            {
                return false;
            }

            string body = deviceId.Substring(Prefix.Length);
            if (body.Length != (RandomBytes * 8 + 4) / 5)
            {
                return false;
            }

            foreach (char symbol in body)
            {
                if (Crockford.IndexOf(symbol) < 0)
                {
                    return false;
                }
            }

            return true;
        }

        private static string Base32(byte[] bytes)
        {
            var text = new StringBuilder((bytes.Length * 8 + 4) / 5);
            int buffer = 0;
            int bits = 0;
            foreach (byte value in bytes)
            {
                buffer = (buffer << 8) | value;
                bits += 8;
                while (bits >= 5)
                {
                    bits -= 5;
                    text.Append(Crockford[(buffer >> bits) & 31]);
                }
            }

            if (bits > 0)
            {
                text.Append(Crockford[(buffer << (5 - bits)) & 31]);
            }

            return text.ToString();
        }
    }
}
