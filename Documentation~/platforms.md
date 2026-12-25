# Browsers, blocked networks and direct play

## Browsers

A WebGL build works like any other client, with two differences:

- **It cannot host.** `CreateRoom` is refused, and quick join only finds rooms that exist. Create the rooms in a build for another platform. In matchmaking a browser is never chosen as the host.
- **It carries no room token.** Anyone can download a web build and read it, so the SDK leaves the token out of the build. The asset in your project keeps it, and builds for other platforms are not changed. This happens when Unity builds the player. If you put the settings asset into an AssetBundle or an Addressables group yourself, use a separate asset without a token there.

## A host without a screen

A host can run on a Linux machine that nobody plays on, for example a rented server. Build it for the **Dedicated Server** platform of Unity.

An ordinary Linux build does not start on a machine without a display, not even with `-batchmode -nographics`. If you cannot make a dedicated server build, start the game through a virtual display:

```text
xvfb-run -a ./MyGame.x86_64 -batchmode -nographics
```

The machine needs no open port: the host reaches the relay the same way a player does.

## Networks that block games

The SDK plays over UDP. If a network lets no UDP through, the SDK notices after 5 seconds and uses an encrypted WebSocket on port 443 until the game is closed. You do not have to do anything.

Everything between the game and the relay is encrypted. There is no switch for it.

## Regions

The settings say `Auto`, so the SDK measures the regions and takes the closest one. Players only see and join by list the rooms of their own region. A code works everywhere. Enter the name of a region instead when all players should meet in one place.

## Direct play (beta)

When two players can reach each other, their data may skip the relay and go straight from machine to machine. This is off until you turn it on for the app, on its **Settings** tab.

- Players who play directly do not count towards the relay players of your plan during the beta.
- The SDK keeps the relay connection open the whole time. When the direct way breaks or becomes slow, the game goes on over the relay.
- **The players of a room can then learn each other's IP address.** Over the relay they cannot. Leave it off if your players do not know each other.

Browsers always play over the relay.
