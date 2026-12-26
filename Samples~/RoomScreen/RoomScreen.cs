using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Fomoxa.Networking;
using Fomoxa.Networking.Sessions;
using Fomoxa.Relay.Edge;
using Fomoxa.Relay.Transports;
using Fomoxa.Unity;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fomoxa.Relay.Samples
{
    [RequireComponent(typeof(UIDocument))]
    public sealed class RoomScreen : MonoBehaviour
    {
        private VisualElement menu;
        private VisualElement actions;
        private VisualElement bar;
        private TextField roomName;
        private TextField roomCode;
        private TextField playerName;
        private Button findMatch;
        private VisualElement newParty;
        private VisualElement partyPanel;
        private Label partyMembers;
        private ScrollView rooms;
        private Label roomsStatus;
        private Button more;
        private Button cancel;
        private Label waitStatus;
        private Label message;
        private Label openedCode;
        private Label barStatus;
        private Button follow;
        private FomoxaRelayTransport relay;
        private NetworkManager manager;
        private RelayMatchmaking search;
        private RelayHostChange hostChange;
        private RelayParty party;
        private RelayRoom room;
        private RelayInvitation invitation;
        private string nextPage;
        private int listing;

        private void OnEnable()
        {
            bool busy = actions != null && !actions.enabledSelf;
            string said = message == null ? "" : message.text;
            string status = barStatus == null ? "" : barStatus.text;
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            menu = root.Q("menu");
            actions = root.Q("actions");
            bar = root.Q("bar");
            roomName = root.Q<TextField>("room-name");
            roomCode = root.Q<TextField>("room-code");
            playerName = root.Q<TextField>("player-name");
            findMatch = root.Q<Button>("find-match");
            newParty = root.Q("new-party");
            partyPanel = root.Q("party");
            partyMembers = root.Q<Label>("party-members");
            rooms = root.Q<ScrollView>("rooms");
            roomsStatus = root.Q<Label>("rooms-status");
            more = root.Q<Button>("more");
            cancel = root.Q<Button>("cancel");
            waitStatus = root.Q<Label>("wait-status");
            message = root.Q<Label>("message");
            openedCode = root.Q<Label>("opened-code");
            barStatus = root.Q<Label>("bar-status");
            follow = root.Q<Button>("follow");
            root.Q<Button>("create").clicked += () => Enter(Create);
            root.Q<Button>("quick-join").clicked += () => Enter(QuickJoin);
            findMatch.clicked += FindMatch;
            root.Q<Button>("create-party").clicked += () => EnterParty(() => party.Create(playerName.value.Trim()));
            root.Q<Button>("invite-to-party").clicked += () => Copy(FomoxaRelay.InvitationTo(party));
            root.Q<Button>("leave-party").clicked += () => party.Leave();
            root.Q<Button>("join").clicked += Join;
            root.Q<Button>("refresh").clicked += Refresh;
            more.clicked += () => List(nextPage);
            cancel.clicked += FomoxaRelay.LeaveRoom;
            root.Q<Button>("copy").clicked += () => Copy(room.RoomCode);
            root.Q<Button>("invite").clicked += () => Copy(FomoxaRelay.InvitationTo(room));
            follow.clicked += Accept;
            root.Q<Button>("leave").clicked += Leave;
            bool inBrowser = Application.platform == RuntimePlatform.WebGLPlayer;
            Show(root.Q("new-room"), !inBrowser);
            SetBusy(busy);
            Say(said);
            Show(room);
            barStatus.text = status;
            if (room == null)
            {
                Refresh();
            }

            FomoxaRelay.InvitationReceived += Follow;
            WatchTheParty();
        }

        private void OnDisable()
        {
            FomoxaRelay.InvitationReceived -= Follow;
            if (party == null)
            {
                return;
            }

            party.Changed -= ShowTheParty;
            party.Lost -= ExplainTheLoss;
            party.SearchStarted -= EnterTheMatch;
        }

        private void Update()
        {
            MatchmakingState state = search == null ? MatchmakingState.Idle : search.State;
            Show(waitStatus, state != MatchmakingState.Idle);
            if (state == MatchmakingState.Searching)
            {
                waitStatus.text = $"Looking for players... {(int)search.Waited.TotalSeconds} s";
            }
            else if (state == MatchmakingState.Entering)
            {
                waitStatus.text = "Match found, entering the room...";
            }

            if (invitation != null && room == null && actions.enabledSelf)
            {
                EnterTheInvitedRoom();
            }
        }

        private void OnDestroy() => Unwatch();

        private string Explain(Exception failure) => failure switch
        {
            RelayException { Error: { Code: RelayErrorCode.PartySearchStopped } } => party.Search switch
            {
                PartySearchState.Cancelled => "A friend stopped the search",
                PartySearchState.PlayerLeft => "A friend left the party",
                PartySearchState.PlayerJoined => "A friend joined the party. Search again to take them along",
                PartySearchState.PlayerMissing => "A friend was not ready",
                _ => "",
            },
            RelayException refused => Explain(refused.Error),
            _ => failure.Message,
        };

        private static string Explain(RelayError error) =>
            error.Until == null ? error.Message : $"{error.Message} (until {error.Until.Value.LocalDateTime:g})";

        private static void Show(VisualElement element, bool visible) =>
            element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern void RoomScreenCopy(string text);
#else
        private static void RoomScreenCopy(string text) => GUIUtility.systemCopyBuffer = text;
#endif

        private static Task<RelayRoom> QuickJoin() => FomoxaRelay.QuickJoin(create: FomoxaRelay.Transport.Room);

        private Task<RelayRoom> Create()
        {
            RoomOptions options = FomoxaRelay.Transport.Room;
            options.Name = roomName.value.Trim();
            return FomoxaRelay.CreateRoom(options);
        }

        private void Join()
        {
            if (RelayInvitation.TryRead(roomCode.value, out RelayInvitation pasted))
            {
                Accept(pasted);
            }
            else
            {
                Enter(() => FomoxaRelay.JoinRoom(roomCode.value));
            }
        }

        private void Accept(RelayInvitation accepted)
        {
            if (accepted.IsToParty)
            {
                EnterParty(() => ChangeParty(accepted));
            }
            else
            {
                Enter(() => FomoxaRelay.JoinInvitation(accepted.Text));
            }
        }

        private async void FindMatch()
        {
            if (party == null || !party.IsInParty)
            {
                Enter(WaitForAMatch);
                return;
            }

            try
            {
                Say("");
                await party.StartSearch();
            }
            catch (Exception failure)
            {
                Say(Explain(failure));
            }
        }

        private Task<RelayRoom> WaitForAMatch()
        {
            search = FomoxaRelay.Matchmaking;
            return search.Enqueue();
        }

        private void EnterTheMatch(Task<RelayRoom> match)
        {
            search = FomoxaRelay.Matchmaking;
            Enter(() => match);
        }

        private Task ChangeParty(RelayInvitation accepted)
        {
            if (party.Invitation?.Text == accepted.Text)
            {
                return Task.CompletedTask;
            }

            _ = party.Leave();
            return party.Join(accepted.Text, playerName.value.Trim());
        }

        private async void EnterParty(Func<Task> call)
        {
            newParty.SetEnabled(false);
            Say("");
            try
            {
                await call();
                barStatus.text = room == null ? "" : "You are in the party now";
            }
            catch (Exception failure)
            {
                Say(Explain(failure));
            }

            newParty.SetEnabled(true);
        }

        private void WatchTheParty()
        {
            try
            {
                party = FomoxaRelay.Party;
            }
            catch (InvalidOperationException)
            {
                Show(newParty, false);
                Show(partyPanel, false);
                return;
            }

            party.Changed += ShowTheParty;
            party.Lost += ExplainTheLoss;
            party.SearchStarted += EnterTheMatch;
            ShowTheParty();
        }

        private void ShowTheParty()
        {
            Show(newParty, !party.IsInParty);
            Show(partyPanel, party.IsInParty);
            findMatch.SetEnabled(!party.IsInParty || party.IsLeader);
            partyMembers.text = "Party: " + string.Join(", ", party.Members.Select(Describe));
        }

        private static string Describe(RelayPartyMember member) =>
            (member.Name.Length > 0 ? member.Name : "Player") + (member.IsLeader ? " (leader)" : "") + (member.IsYou ? " (you)" : "");

        private void ExplainTheLoss(RelayError error) => Say(Explain(error));

        private async void Enter(Func<Task<RelayRoom>> call)
        {
            SetBusy(true);
            Say("");
            try
            {
                Watch(FomoxaRelay.Transport);
                room = await call();
                Show(room);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception failure)
            {
                Say(Explain(failure));
            }

            SetBusy(false);
        }

        private void Follow(RelayInvitation received)
        {
            if (received.IsToParty)
            {
                EnterParty(() => ChangeParty(received));
                return;
            }

            if (room != null && room.RoomId == received.RoomId)
            {
                return;
            }

            invitation = received;
            if (room != null)
            {
                Show(room);
            }
            else if (!actions.enabledSelf)
            {
                FomoxaRelay.LeaveRoom();
            }
        }

        private void Accept()
        {
            RelayInvitation accepted = invitation;
            Leave();
            invitation = accepted;
        }

        private void EnterTheInvitedRoom()
        {
            NetworkManager used = FomoxaRelay.Transport.NetworkManager;
            if (used.ClientManager.State != ConnectionState.Stopped || used.ServerManager.State != ServerState.Stopped)
            {
                return;
            }

            string accepted = invitation.Text;
            invitation = null;
            Enter(() => FomoxaRelay.JoinInvitation(accepted));
        }

        private void Leave()
        {
            FomoxaRelay.LeaveRoom();
            Close("");
        }

        private void Close(string reason)
        {
            if (room == null)
            {
                return;
            }

            room = null;
            invitation = null;
            Say(reason);
            Show(room);
            Refresh();
        }

        private void Copy(string text)
        {
            RoomScreenCopy(text);
            barStatus.text = "Copied";
        }

        private void Refresh()
        {
            rooms.Clear();
            List("");
        }

        private async void List(string after)
        {
            int listed = ++listing;
            Show(more, false);
            roomsStatus.text = "Loading...";
            string status;
            try
            {
                ListRoomsResponse page = await FomoxaRelay.ListRooms(after: after);
                if (listed != listing)
                {
                    return;
                }

                page.Rooms.ForEach(found => rooms.Add(Row(found)));
                nextPage = page.Next;
                Show(more, nextPage.Length > 0);
                status = rooms.childCount == 0 ? "No open rooms" : "";
            }
            catch (Exception failure)
            {
                status = Explain(failure);
            }

            if (listed == listing)
            {
                roomsStatus.text = status;
            }
        }

        private VisualElement Row(ListedRoom found)
        {
            var row = new VisualElement();
            row.AddToClassList("room");
            var title = new Label(found.Name.Length > 0 ? found.Name : "Unnamed room") { enableRichText = false };
            title.AddToClassList("room-title");
            row.Add(title);
            row.Add(new Label($"{found.Players}/{found.MaxPlayers}"));
            var join = new Button(() => Enter(() => FomoxaRelay.JoinRoom(found.RoomId))) { text = "Join" };
            join.SetEnabled(found.Open && found.Players < found.MaxPlayers);
            row.Add(join);
            return row;
        }

        private void Show(RelayRoom entered)
        {
            Show(menu, entered == null);
            Show(bar, entered != null);
            openedCode.text = entered == null ? "" : entered.RoomCode;
            barStatus.text = invitation == null ? "" : "You are invited to another room";
            Show(follow, invitation != null);
        }

        private void SetBusy(bool busy)
        {
            actions.SetEnabled(!busy);
            Show(cancel, busy);
        }

        private void Say(string text)
        {
            message.text = text;
            Show(message, text.Length > 0);
        }

        private void Watch(FomoxaRelayTransport used)
        {
            Unwatch();
            relay = used;
            manager = used.NetworkManager;
            hostChange = FomoxaRelay.HostChange;
            hostChange.HostLost += WaitForTheNextHost;
            hostChange.Returned += Return;
            relay.OnError += Follow;
            manager.ClientManager.OnClientConnectionState += Follow;
            manager.ServerManager.OnServerConnectionState += Follow;
        }

        private void Unwatch()
        {
            if (relay is null)
            {
                return;
            }

            hostChange.HostLost -= WaitForTheNextHost;
            hostChange.Returned -= Return;
            relay.OnError -= Follow;
            manager.ClientManager.OnClientConnectionState -= Follow;
            manager.ServerManager.OnServerConnectionState -= Follow;
        }

        private void WaitForTheNextHost() => barStatus.text = "The host left. Moving the room to another player...";

        private void Return(RelayRoom back)
        {
            room = back;
            Show(room);
        }

        private void Follow(RelayTransportError error)
        {
            if (error.IsFinal)
            {
                Close("");
                Say(Explain(error.Error));
            }
        }

        private void Follow(ServerConnectionStateArgs args)
        {
            if (room != null && room.IsHost && !hostChange.IsChanging && args.State == ServerState.Stopped)
            {
                Close("");
            }
        }

        private void Follow(ConnectionStateArgs args)
        {
            if (room == null || room.IsHost || hostChange.IsChanging)
            {
                return;
            }

            if (args.State == ConnectionState.Started)
            {
                barStatus.text = "";
            }

            if (args.WillRetry)
            {
                barStatus.text = "Reconnecting...";
            }

            if (args.State != ConnectionState.Stopped || args.WillRetry)
            {
                return;
            }

            Close(args.Reason switch
            {
                StopReason.LocalStop => "",
                StopReason.ServerClosed when args.CloseReason == SessionCloseReason.Kicked => "The host removed you from the room",
                _ => $"The connection to the room ended: {args.Reason}",
            });
        }
    }
}
