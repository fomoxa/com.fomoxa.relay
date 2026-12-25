# Matchmaking

Matchmaking puts waiting players together, picks a host among them and brings everyone into a new room.

```csharp
public async Task FindMatch()
{
    RelayRoom room = await FomoxaRelay.Matchmaking.Enqueue();
    Debug.Log(room.IsHost ? "This machine hosts the match" : "Joined the match");
}

private void Update()
{
    if (FomoxaRelay.Matchmaking.State == MatchmakingState.Searching)
    {
        Debug.Log($"Searching for {FomoxaRelay.Matchmaking.Waited.TotalSeconds:F0} s");
    }
}
```

`Enqueue` returns when the player is in the room of the match. `LeaveRoom` stops the search. `MatchFound` is raised when a match is made, just before the room is entered.

## Queues

Every app has the queue `default`: 2 to 16 players, no rule, and a wait of at most 120 seconds. Change it, or add others, on the **Matchmaking** tab of your app:

| Setting | Meaning |
|---|---|
| Fewest and most players | A match starts at once with the most, and after the fill time with the fewest |
| Fill time | How long to wait for more players once there are enough |
| Rule | Which players fit together |
| Longest wait | After it, `Enqueue` throws `NoMatchFound` |

Name the queue in the call: `Enqueue("duel")`.

## Rules

A rule compares two players: `mine` is one of them and `theirs` is the other. It has to hold for every pair in the match, both ways round. The players bring the values along:

```csharp
public Task<RelayRoom> FindRankedMatch(int level) => FomoxaRelay.Matchmaking.Enqueue("ranked", new[]
{
    new RoomProperty { Key = "mode", Kind = RoomProperty.Text, TextValue = "ranked" },
    new RoomProperty { Key = "level", Kind = RoomProperty.Number, NumberValue = level },
});
```

A rule for that queue could be:

```text
mine.mode == theirs.mode && mine.level - theirs.level <= 5 + waited
```

Rules use the language of the [room filters](lobby.md), and add `+`, `-` and `*` for numbers. `waited` is the number of seconds that the longest-waiting player of the match has waited, so this rule widens over time.

The values come from the player's own machine. A modified game can send any level it likes.

## Who hosts

Only a build with a room token can host, and never a browser. Computers and consoles come before phones and tablets, then the machine with the lowest ping. If no player in the queue can host, no match is made.
