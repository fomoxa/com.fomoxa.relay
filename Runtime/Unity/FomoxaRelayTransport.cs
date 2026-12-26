using System;
using System.IO;
using Fomoxa.Networking;
using Fomoxa.Networking.Transports;
using Fomoxa.Relay.Edge;
using Fomoxa.Relay.Transports;
using Fomoxa.Unity;
using UnityEngine;

namespace Fomoxa.Relay
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-1000)]
    public sealed class FomoxaRelayTransport : NetworkTransport
    {
        private const int FewestPlayers = 2;
        private const int MostPlayers = 256;

        [SerializeField] private FomoxaRelaySettings? settings;
        [SerializeField] private NetworkManager? networkManager;
        [SerializeField, Range(FewestPlayers, MostPlayers)] private int maxPlayers = RoomOptions.DefaultMaxPlayers;
        [SerializeField] private bool visibleInLobby = true;
        [SerializeField] private bool reopenLostRoom;
        [SerializeField] private bool keepRoomWhenHostLeaves;

        private RoomOptions? room;
        private RelayTransportSettings? transportSettings;
        private RelayTransportFactory? factory;
        private RelayTransportRunner? runner;
        private RelayRooms? rooms;
        private RelayPlayers? players;

        public event Action<RelayRoom>? OnRoomOpened;

        public event Action<RelayTransportError>? OnError;

        internal static bool? BrowserOverride { get; set; }

        internal static bool UdpBlocked { get; set; }

        internal static RegionCache Regions { get; set; } = new RegionCache();

        internal static PlayerSession? Player { get; set; }

        public FomoxaRelaySettings? Settings
        {
            get => settings;
            set => settings = value;
        }

        public NetworkManager? NetworkManager
        {
            get => networkManager != null ? networkManager : FindNetworkManager();
            set => networkManager = value;
        }

        public FomoxaRegistry? Registry { get; set; }

        public RoomOptions Room
        {
            get => room ??= new RoomOptions { MaxPlayers = (ushort)maxPlayers, Visible = visibleInLobby };
            set
            {
                room = value ?? throw new ArgumentNullException(nameof(value));
                if (transportSettings != null)
                {
                    transportSettings.Room = room;
                }
            }
        }

        public bool ReopenLostRoom
        {
            get => reopenLostRoom;
            set
            {
                reopenLostRoom = value;
                if (transportSettings != null)
                {
                    transportSettings.ReopenLostRoom = value;
                }
            }
        }

        public bool KeepRoomWhenHostLeaves
        {
            get => keepRoomWhenHostLeaves;
            set
            {
                keepRoomWhenHostLeaves = value;
                if (transportSettings != null)
                {
                    transportSettings.KeepRoomWhenHostLeaves = value;
                }
            }
        }

        public RelayRoom? OpenedRoom => factory?.Room;

        public RelayRoom? CurrentRoom => rooms?.CurrentRoom;

        public RelayParty? Party => rooms?.Party;

        internal RelayRooms Rooms
        {
            get
            {
                CreateFactory();
                return rooms!;
            }
        }

        internal RelayPlayers Players
        {
            get
            {
                CreateFactory();
                return players!;
            }
        }

        internal static bool RunsInBrowser => BrowserOverride ?? Application.platform == RuntimePlatform.WebGLPlayer;

        public override ITransportFactory CreateFactory()
        {
            if (factory != null)
            {
                return factory;
            }

            if (settings == null)
            {
                throw new InvalidOperationException($"{name} has no FomoxaRelaySettings; create one with Assets > Create > Fomoxa > Relay Settings and assign it to {nameof(FomoxaRelayTransport)}");
            }

            FomoxaRegistry registry = Registry ?? FomoxaRegistry.Default;
            EdgeClientSettings edgeSettings = settings.CreateEdgeClientSettings();
            edgeSettings.Regions = Regions;
            edgeSettings.Player = SessionOf(edgeSettings.AppId);
            if (RunsInBrowser)
            {
                edgeSettings.WebSocket = CoreWebSockets.ToEdge(edgeSettings.Tls);
            }

            transportSettings = new RelayTransportSettings
            {
                RoomToken = settings.RoomToken,
                Region = settings.Region,
                Room = Room,
                ReopenLostRoom = reopenLostRoom,
                KeepRoomWhenHostLeaves = keepRoomWhenHostLeaves,
                UseUdp = !RunsInBrowser && !UdpBlocked,
                CanHost = !RunsInBrowser,
                Device = (RelayDevice)SystemInfo.deviceType,
                Platform = PlatformOf(Application.platform),
                WebSocket = CoreWebSockets.ToNode(edgeSettings.Tls, registry),
            };
            var edge = new EdgeClient(edgeSettings, new PlayerPrefsDeviceIdStore());
            factory = new RelayTransportFactory(edge, registry, transportSettings);
            runner = new RelayTransportRunner(edge, factory, StopConnection);
            rooms = new RelayRooms(factory, runner, FindManagers);
            players = new RelayPlayers(edge);
            runner.OnRoomOpened += Announce;
            runner.OnError += Announce;
            return factory;
        }

        internal static RelayPlatform PlatformOf(RuntimePlatform platform) => platform switch
        {
            RuntimePlatform.WindowsPlayer or RuntimePlatform.WindowsEditor or RuntimePlatform.WindowsServer => RelayPlatform.Windows,
            RuntimePlatform.OSXPlayer or RuntimePlatform.OSXEditor or RuntimePlatform.OSXServer => RelayPlatform.MacOS,
            RuntimePlatform.LinuxPlayer or RuntimePlatform.LinuxEditor or RuntimePlatform.LinuxServer => RelayPlatform.Linux,
            RuntimePlatform.Android => RelayPlatform.Android,
            RuntimePlatform.IPhonePlayer => RelayPlatform.IOS,
            _ => RelayPlatform.Other,
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ForgetTheNetwork()
        {
            UdpBlocked = false;
            Regions = new RegionCache();
            Player = null;
        }

        private static PlayerSession SessionOf(string appId)
        {
            if (Player?.AppId != appId)
            {
                IPlayerKeyStore keys = Application.platform == RuntimePlatform.WebGLPlayer
                    ? new PlayerPrefsPlayerKeys()
                    : new PlayerKeyFiles(Path.Combine(Application.persistentDataPath, "fomoxa-relay"));
                Player = new PlayerSession(appId, keys);
            }

            return Player;
        }

        private void Update()
        {
            runner?.Tick();
            rooms?.Tick();
            FomoxaRelay.DeliverInvitation();
            UdpBlocked |= factory != null && factory.UdpBlocked;
        }

        private void OnDestroy()
        {
            rooms?.Dispose();
            runner?.Dispose();
        }

        private void Announce(RelayRoom opened)
        {
            Debug.Log($"[Fomoxa Relay] room {opened.RoomCode} is open", this);
            OnRoomOpened?.Invoke(opened);
        }

        private void Announce(RelayTransportError error)
        {
            Debug.LogWarning($"[Fomoxa Relay] {error}", this);
            OnError?.Invoke(error);
        }

        private void StopConnection(RelayRole role)
        {
            NetworkManager? manager = NetworkManager;
            if (manager == null)
            {
                Debug.LogError($"[Fomoxa Relay] {name} found no NetworkManager to stop; assign it to {nameof(FomoxaRelayTransport)}", this);
                return;
            }

            if (role == RelayRole.Host)
            {
                manager.ServerManager.StopConnection();
            }
            else
            {
                manager.ClientManager.StopConnection();
            }
        }

        private (ServerManager Server, ClientManager Client) FindManagers()
        {
            NetworkManager? manager = NetworkManager;
            if (manager == null)
            {
                throw new InvalidOperationException($"{name} found no NetworkManager; assign it to {nameof(FomoxaRelayTransport)}");
            }

            return (manager.ServerManager, manager.ClientManager);
        }

        private NetworkManager? FindNetworkManager()
        {
            foreach (NetworkManager manager in FindObjectsByType<NetworkManager>(FindObjectsInactive.Exclude))
            {
                if (manager.TransportManager != null && manager.TransportManager.Transport == this)
                {
                    return manager;
                }
            }

            return GetComponentInParent<NetworkManager>();
        }
    }
}
