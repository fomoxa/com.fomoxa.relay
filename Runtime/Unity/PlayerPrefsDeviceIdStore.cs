using UnityEngine;

namespace Fomoxa.Relay
{
    public sealed class PlayerPrefsDeviceIdStore : IDeviceIdStore
    {
        public const string Key = "com.fomoxa.relay.device-id";

        public string? Load()
        {
            string saved = PlayerPrefs.GetString(Key, "");
            return saved.Length == 0 ? null : saved;
        }

        public void Save(string deviceId)
        {
            PlayerPrefs.SetString(Key, deviceId);
            PlayerPrefs.Save();
        }
    }
}
