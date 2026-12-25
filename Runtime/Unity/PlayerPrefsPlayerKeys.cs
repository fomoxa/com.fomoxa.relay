using System;
using UnityEngine;

namespace Fomoxa.Relay
{
    public sealed class PlayerPrefsPlayerKeys : IPlayerKeyStore
    {
        public const string KeyPrefix = "com.fomoxa.relay.player.";

        public byte[]? Load(string appId)
        {
            string saved = PlayerPrefs.GetString(KeyPrefix + appId, "");
            var key = new byte[saved.Length];
            return Convert.TryFromBase64String(saved, key, out int length) ? key[..length] : null;
        }

        public void Save(string appId, byte[] key)
        {
            PlayerPrefs.SetString(KeyPrefix + appId, Convert.ToBase64String(key));
            PlayerPrefs.Save();
        }

        public void Delete(string appId)
        {
            PlayerPrefs.DeleteKey(KeyPrefix + appId);
            PlayerPrefs.Save();
        }
    }
}
