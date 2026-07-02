using System.Collections.Concurrent;
using OmoriRelay.Server.Contracts;

namespace OmoriRelay.Server.Rooms;

public class RoomState
{
    public required string Code { get; init; }
    public int Phase { get; set; } = 1;
    public ConcurrentDictionary<FairyRole, PlayerState> Players { get; } = new();
    public HashSet<string> CollectedCoinIds { get; } = new();
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime LastActivityUtc { get; set; } = DateTime.UtcNow;

    // General room-mutation lock: guards the "both players reached the gate" check
    // (so the phase transition fires exactly once) and any other shared, non-thread-safe
    // state (like CollectedCoinIds) that both players' connections can touch concurrently.
    public readonly object PhaseLock = new();

    public PlayerState? Get(FairyRole role) => Players.TryGetValue(role, out var p) ? p : null;

    public PlayerState? FindByConnection(string connectionId) =>
        Players.Values.FirstOrDefault(p => p.ConnectionId == connectionId);

    public bool BothPresent => Players.Count == 2;
}
