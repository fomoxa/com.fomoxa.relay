using System;
using System.Collections;
using System.Text;
using UnityEngine;

namespace Fomoxa.Relay
{
    internal sealed class JsonUtilityFormat : IPlayerDataFormat
    {
        public byte[] Write(object value)
        {
            Require(value.GetType());
            return Encoding.UTF8.GetBytes(JsonUtility.ToJson(value));
        }

        public object? Read(byte[] value, Type type)
        {
            Require(type);
            return JsonUtility.FromJson(Encoding.UTF8.GetString(value), type);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
#endif
        private static void BecomeTheDefault() => PlayerDataFormat.Default = new JsonUtilityFormat();

        private static void Require(Type type)
        {
            if (!type.IsSerializable || typeof(IEnumerable).IsAssignableFrom(type))
            {
                throw new InvalidOperationException($"JsonUtility cannot save a {type.Name}; use a class of your own that is marked [Serializable], and put lists into its fields");
            }
        }
    }
}
