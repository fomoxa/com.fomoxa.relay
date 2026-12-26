using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Fomoxa.Relay.Edge;
using Fomoxa.Relay.Transports;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Fomoxa.Relay
{
    public static class FomoxaRelay
    {
        private static FomoxaRelayTransport? transport;
        private static RelayInvitation? received;

        public static event Action<RelayInvitation>? InvitationReceived;

        public static FomoxaRelayTransport Transport
        {
            get => transport != null ? transport : FindTransport();
            set => transport = value;
        }

        public static RelayMatchmaking Matchmaking => Transport.Rooms.Matchmaking;

        public static RelayHostChange HostChange => Transport.Rooms.HostChange;

        public static RelayParty Party => Transport.Rooms.Party;

        public static RelayPlayers Players => Transport.Players;

        public static Task<RelayRoom> CreateRoom(RoomOptions? options = null, bool asPlayer = true, CancellationToken cancellation = default) =>
            Transport.Rooms.CreateRoom(options, asPlayer, cancellation);

        public static Task<RelayRoom> JoinRoom(string roomCode, CancellationToken cancellation = default) =>
            Transport.Rooms.JoinRoom(roomCode, cancellation);

        public static Task<RelayRoom> JoinInvitation(string invitation, CancellationToken cancellation = default) =>
            Transport.Rooms.JoinInvitation(invitation, cancellation);

        public static Task<RelayRoom> QuickJoin(string filter = "", RoomOptions? create = null, bool asPlayer = true, CancellationToken cancellation = default) =>
            Transport.Rooms.QuickJoin(filter, create, asPlayer, cancellation);

        public static Task<ListRoomsResponse> ListRooms(string filter = "", ushort pageSize = 0, string after = "", CancellationToken cancellation = default) =>
            Transport.Rooms.ListRooms(filter, pageSize, after, cancellation);

        public static Task SetRoomProperties(RoomOptions options, CancellationToken cancellation = default) =>
            Transport.Rooms.SetRoomProperties(options, cancellation);

        public static void LeaveRoom() => Transport.Rooms.LeaveRoom();

        public static void CloseRoom() => Transport.Rooms.CloseRoom();

        public static bool Ban(ulong peerId) => Transport.Rooms.Ban(peerId);

        public static string InvitationTo(RelayRoom room)
        {
            if (room == null)
            {
                throw new ArgumentNullException(nameof(room));
            }

            return ToShare(room.Invitation);
        }

        public static string InvitationTo(RelayParty party)
        {
            if (party == null)
            {
                throw new ArgumentNullException(nameof(party));
            }

            return ToShare(party.Invitation ?? throw new InvalidOperationException("this game is not in a party; call Create or Join first"));
        }

        private static string ToShare(RelayInvitation invitation)
        {
            FomoxaRelaySettings? settings = Transport.Settings;
            string page = settings == null ? "" : settings.InvitePage;
            if (page.Length == 0 && FomoxaRelayTransport.RunsInBrowser)
            {
                page = Application.absoluteURL.Split('?', '#')[0];
            }

            return page.Length == 0 ? invitation.Text : invitation.LinkOn(page);
        }

        public static bool ReceiveInvitation(string text)
        {
            if (!RelayInvitation.TryRead(text, out RelayInvitation? invitation))
            {
                return false;
            }

            received = invitation;
            return true;
        }

        internal static void DeliverInvitation()
        {
            if (received == null || InvitationReceived == null)
            {
                return;
            }

            RelayInvitation invitation = received;
            received = null;
            InvitationReceived(invitation);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void StartAfresh()
        {
            transport = null;
            received = null;
            InvitationReceived = null;
            ReceiveInvitation(LaunchText());
        }

        private static string LaunchText()
        {
            if (Application.platform == RuntimePlatform.WebGLPlayer)
            {
                return Application.absoluteURL;
            }

            return Application.isMobilePlatform || Application.isConsolePlatform ? "" : string.Join(" ", Environment.GetCommandLineArgs());
        }

        private static FomoxaRelayTransport FindTransport()
        {
            var enabled = new List<FomoxaRelayTransport>();
            foreach (FomoxaRelayTransport found in Object.FindObjectsByType<FomoxaRelayTransport>(FindObjectsInactive.Exclude))
            {
                if (found.enabled)
                {
                    enabled.Add(found);
                }
            }

            return enabled.Count switch
            {
                1 => enabled[0],
                0 => throw new InvalidOperationException($"the scene has no enabled {nameof(FomoxaRelayTransport)}; add one to the GameObject of the NetworkManager"),
                _ => throw new InvalidOperationException($"the scene has {enabled.Count} enabled {nameof(FomoxaRelayTransport)}; assign the one to use to {nameof(FomoxaRelay)}.{nameof(Transport)}"),
            };
        }
    }
}
