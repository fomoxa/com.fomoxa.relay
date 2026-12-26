using Fomoxa.Relay.Transports;
using UnityEngine;
#if UNITY_STANDALONE
using Steamworks;
#endif

namespace Fomoxa.Relay.Samples
{
    public sealed class SteamInvites : MonoBehaviour
    {
        [SerializeField] private FomoxaRelayTransport relay;

        private string shown = "";

        public bool CanInvite => relay != null && shown.Length > 0;

#if UNITY_STANDALONE
        private const string Connect = "connect";
        private const int LongestCommandLine = 1024;

        private Callback<GameRichPresenceJoinRequested_t> joinRequested;
        private Callback<NewUrlLaunchParameters_t> linkOpened;

        public void Invite()
        {
            if (CanInvite)
            {
                SteamFriends.ActivateGameOverlayInviteDialogConnectString(shown);
            }
        }

        private void Start()
        {
            joinRequested = Callback<GameRichPresenceJoinRequested_t>.Create(asked => FomoxaRelay.ReceiveInvitation(asked.m_rgchConnect));
            linkOpened = Callback<NewUrlLaunchParameters_t>.Create(_ => ReadTheCommandLineOfSteam());
            ReadTheCommandLineOfSteam();
        }

        private void Update()
        {
            RelayInvitation invitation = relay.Party?.Invitation ?? relay.CurrentRoom?.Invitation;
            Show(invitation == null ? "" : invitation.Text);
        }

        private void OnApplicationQuit() => shown = "";

        private void OnDestroy()
        {
            joinRequested?.Dispose();
            linkOpened?.Dispose();
            Show("");
        }

        private static void ReadTheCommandLineOfSteam()
        {
            if (SteamApps.GetLaunchCommandLine(out string commandLine, LongestCommandLine) > 0)
            {
                FomoxaRelay.ReceiveInvitation(commandLine);
            }
        }

        private void Show(string invitation)
        {
            if (invitation == shown)
            {
                return;
            }

            shown = invitation;
            SteamFriends.SetRichPresence(Connect, invitation);
        }
#else
        public void Invite()
        {
        }
#endif
    }
}
