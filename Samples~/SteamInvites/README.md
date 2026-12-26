# Steam Invites

Lets Steam players invite each other into a room or a party of the relay. While a player is in one, friends see **Join game** next to their name in Steam. In a party, the invitation leads to the party. `Invite` opens the invite window of the Steam overlay. An accepted invitation arrives in `FomoxaRelay.InvitationReceived`, whether the game was running or not.

## You need

- [Steamworks.NET](https://steamworks.github.io), 2025.165.0 or later. The sample does not compile without it, so install it first.
- A script that calls `SteamAPI.Init` in `Awake`, `SteamAPI.RunCallbacks` every frame and `SteamAPI.Shutdown` at the end. `SteamManager` of Steamworks.NET does this.

## Use it

1. Add `SteamInvites` to an object in the scene of your menu and drag your `FomoxaRelayTransport` into **Relay**.
2. Call `Invite` from a button. `CanInvite` tells whether the player is in a room or a party.
3. Listen to `FomoxaRelay.InvitationReceived` and call `FomoxaRelay.Party.Join` when `IsToParty` is set, and `FomoxaRelay.JoinInvitation` otherwise. The Room Screen sample already does.
4. In Steamworks, open **Installation > General** of your app and turn on **Use launch command line**. Steam then hands the invitation to the game directly and shows no warning about launch arguments.

## Good to know

- Two people have to test this with two Steam accounts on two machines. One account cannot invite itself.
- On phones and in browsers the component does nothing, so it can stay in a scene that you also build for them.
- The overlay does not appear in the Editor. Use a build that Steam has started, or one next to a `steam_appid.txt`.
- When the room and the party are over, **Join game** disappears.
