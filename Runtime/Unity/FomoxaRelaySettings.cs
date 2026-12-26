using System;
using Fomoxa.Networking.Transports;
using Fomoxa.Relay.Edge;
using UnityEngine;

namespace Fomoxa.Relay
{
    [CreateAssetMenu(fileName = "FomoxaRelaySettings", menuName = "Fomoxa/Relay Settings")]
    public sealed class FomoxaRelaySettings : ScriptableObject, ISerializationCallbackReceiver
    {
        public const string AutoRegion = EdgeClient.AutoRegion;

        [SerializeField] private string appId = "";
        [SerializeField] private string roomToken = "";
        [SerializeField] private string region = AutoRegion;
        [SerializeField] private string invitePage = "";
        [SerializeField] private string cloudAddress = "";
        [SerializeField] private ushort cloudPort = EdgeClientSettings.DefaultCloudPort;
        [SerializeField] private bool cloudTls = true;
        [SerializeField] private TextAsset? extraRootCertificates;
        [NonSerialized] private string? keptRoomToken;

        internal static bool LeavesOutRoomToken { get; set; }

        public string AppId
        {
            get => appId;
            set => appId = value ?? "";
        }

        public string RoomToken
        {
            get => keptRoomToken ?? roomToken;
            set
            {
                roomToken = value ?? "";
                keptRoomToken = null;
            }
        }

        public string Region
        {
            get => string.IsNullOrEmpty(region) ? AutoRegion : region;
            set => region = value ?? AutoRegion;
        }

        public string InvitePage
        {
            get => invitePage;
            set => invitePage = value ?? "";
        }

        public string CloudAddress
        {
            get => cloudAddress;
            set => cloudAddress = value ?? "";
        }

        public ushort CloudPort
        {
            get => cloudPort;
            set => cloudPort = value;
        }

        public bool CloudTls
        {
            get => cloudTls;
            set => cloudTls = value;
        }

        public TextAsset? ExtraRootCertificates
        {
            get => extraRootCertificates;
            set => extraRootCertificates = value;
        }

        void ISerializationCallbackReceiver.OnBeforeSerialize()
        {
            if (LeavesOutRoomToken)
            {
                keptRoomToken ??= roomToken;
                roomToken = "";
            }
            else if (keptRoomToken != null)
            {
                roomToken = keptRoomToken;
                keptRoomToken = null;
            }
        }

        void ISerializationCallbackReceiver.OnAfterDeserialize()
        {
        }

        public EdgeClientSettings CreateEdgeClientSettings()
        {
            var tls = new TlsSettings();
            if (extraRootCertificates != null)
            {
                tls.CertificateCheck = new TlsCertificateCheck(TlsRoots.Mozilla.With(TlsRoots.FromPem(extraRootCertificates.text)));
            }

            return new EdgeClientSettings
            {
                AppId = AppId,
                CloudAddress = CloudAddress,
                CloudPort = CloudPort,
                CloudTls = CloudTls,
                Tls = tls,
            };
        }
    }
}
