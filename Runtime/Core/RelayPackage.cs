using System;

namespace Fomoxa.Relay
{
    public static class RelayPackage
    {
        public const string Version = "0.1.0";

        public const string CoreVersion = "0.12.1";

        internal static void CheckCore(string projectCore)
        {
            if (projectCore != CoreVersion)
            {
                throw new InvalidOperationException($"com.fomoxa.relay needs com.fomoxa.networking {CoreVersion}; the project has {projectCore}");
            }
        }
    }
}
