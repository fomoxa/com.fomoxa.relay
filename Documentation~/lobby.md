# Room list and quick join

## List the rooms

The list holds the visible rooms of your app in one region. It comes in pages.

```csharp
public async Task ShowRooms()
{
    string after = "";
    do
    {
        ListRoomsResponse page = await FomoxaRelay.ListRooms(pageSize: 20, after: after);
        foreach (ListedRoom room in page.Rooms)
        {
            Debug.Log($"{room.Name}: {room.Players} of {room.MaxPlayers}");
        }

        after = page.Next;
    }
    while (after.Length > 0);
}

public Task Enter(ListedRoom room) => FomoxaRelay.JoinRoom(room.RoomId);
```

A page holds up to 100 rooms. A page may be shorter than you asked for and still have a next one, so go by `Next`, not by the number of rooms.

Read the list when the player opens the screen or asks for it again. Reading it every frame runs into the [limits](limits.md).

## Filter by properties

Give the room properties when you create it, and name the ones to filter by in `FilteredKeys`. Only those are shown in the list.

```csharp
public Task<RelayRoom> OpenRankedRoom() => FomoxaRelay.CreateRoom(new RoomOptions
{
    Properties =
    {
        new RoomProperty { Key = "mode", Kind = RoomProperty.Text, TextValue = "ranked" },
        new RoomProperty { Key = "level", Kind = RoomProperty.Number, NumberValue = 12 },
    },
    FilteredKeys = { "mode", "level" },
});

public Task<ListRoomsResponse> RankedRooms() => FomoxaRelay.ListRooms("mode == \"ranked\" && level >= 10");
```

A filter knows:

- text in double quotes, numbers, `true` and `false`;
- `==` and `!=` for all of them, and `<`, `<=`, `>`, `>=` for numbers;
- `&&`, `||`, `!` and parentheses.

The key `$hostGranted` is there for every room. It is `true` for a room that a player opened because you [let them host](players.md), and `false` for a room opened with the room token. Players cannot change it. `ListedRoom.HostGranted` says the same in the list:

```csharp
public Task<ListRoomsResponse> RoomsOfTheStudio() => FomoxaRelay.ListRooms("$hostGranted == false");
```

A comparison is false when the room does not have the property, when the property is not in its `FilteredKeys`, or when it has another type. An empty filter matches every room.

## Quick join

Quick join takes the fullest open room that matches. Pass options to create a room when there is none:

```csharp
public Task<RelayRoom> PlayNow() => FomoxaRelay.QuickJoin("mode == \"ranked\"", new RoomOptions
{
    Properties = { new RoomProperty { Key = "mode", Kind = RoomProperty.Text, TextValue = "ranked" } },
    FilteredKeys = { "mode" },
});
```

Without options, or in a build that cannot host, it answers `RoomNotFound` when no room matches.
