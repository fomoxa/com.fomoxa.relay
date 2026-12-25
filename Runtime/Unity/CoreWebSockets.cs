using System;
using Fomoxa.Networking;
using Fomoxa.Networking.Transports;
using Fomoxa.Unity;
using UnityEngine;

namespace Fomoxa.Relay
{
    internal static class CoreWebSockets
    {
        public static ITransportFactory ToEdge(TlsSettings tls) =>
            From<WebSocketNetworkTransport>(transport => transport.Tls.CertificateCheck = tls.CertificateCheck);

        public static IConnectionTransportFactory ToNode(TlsSettings tls, FomoxaRegistry registry) =>
            (IConnectionTransportFactory)From<EncryptedWebSocketNetworkTransport>(transport =>
            {
                transport.Registry = registry;
                transport.Tls.CertificateCheck = tls.CertificateCheck;
            });

        private static ITransportFactory From<T>(Action<T> configure)
            where T : NetworkTransport
        {
            var holder = new GameObject(typeof(T).Name) { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                T transport = holder.AddComponent<T>();
                configure(transport);
                return transport.CreateFactory();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(holder);
            }
        }
    }
}
