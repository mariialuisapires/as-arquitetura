using Microsoft.AspNetCore.SignalR;
using OmoriRelay.Server.Contracts;
using OmoriRelay.Server.Rooms;

namespace OmoriRelay.Server.Hubs;

public class GameHub(RoomStore rooms) : Hub
{
    public async Task<CreateRoomResult> CreateRoom()
    {
        var room = rooms.CreateRoom();
        var player = new PlayerState { ConnectionId = Context.ConnectionId, Role = FairyRole.Lumia };
        room.Players[FairyRole.Lumia] = player;

        await Groups.AddToGroupAsync(Context.ConnectionId, room.Code);
        return new CreateRoomResult(room.Code, FairyRole.Lumia);
    }

    public async Task<JoinRoomResult> JoinRoom(string roomCode)
    {
        roomCode = roomCode.Trim().ToUpperInvariant();

        if (!rooms.TryGet(roomCode, out var room))
        {
            return new JoinRoomResult(false, null, "NotFound");
        }

        if (room.BothPresent)
        {
            return new JoinRoomResult(false, null, "RoomFull");
        }

        var player = new PlayerState { ConnectionId = Context.ConnectionId, Role = FairyRole.Kuraya };
        room.Players[FairyRole.Kuraya] = player;
        room.LastActivityUtc = DateTime.UtcNow;

        await Groups.AddToGroupAsync(Context.ConnectionId, roomCode);
        await Clients.Group(roomCode).SendAsync("BothPlayersReady");

        return new JoinRoomResult(true, FairyRole.Kuraya, null);
    }

    public async Task SendPosition(string roomCode, PositionUpdateDto pos)
    {
        var (room, player) = await RequireSession(roomCode);
        if (room is null || player is null) return;

        player.X = pos.X;
        player.Y = pos.Y;
        player.FacingLeft = pos.FacingLeft;
        room.LastActivityUtc = DateTime.UtcNow;

        var broadcast = new PositionBroadcastDto(player.Role, pos.X, pos.Y, pos.VelX, pos.VelY, pos.FacingLeft, pos.IsGrounded);
        await Clients.OthersInGroup(roomCode).SendAsync("PositionUpdate", broadcast);
    }

    public async Task CollectCoin(string roomCode, string coinId)
    {
        var (room, player) = await RequireSession(roomCode);
        if (room is null || player is null) return;

        // room.CollectedCoinIds is a plain HashSet, not thread-safe: the two players'
        // connections run their hub invocations concurrently, so both fairies grabbing
        // coins around the same moment could corrupt it without this lock, silently
        // dropping or duplicating a collection (and the broadcast that depends on it).
        bool alreadyCollected;
        lock (room.PhaseLock)
        {
            alreadyCollected = !room.CollectedCoinIds.Add(coinId);
        }
        if (alreadyCollected) return;

        player.Coins++;
        await Clients.Group(roomCode).SendAsync("CoinCollected", new CoinCollectedDto(player.Role, coinId, player.Coins));
    }

    public async Task SetSwitchState(string roomCode, bool isOnSwitch)
    {
        var (room, player) = await RequireSession(roomCode);
        if (room is null || player is null) return;

        player.OnSwitch = isOnSwitch;
        await Clients.OthersInGroup(roomCode).SendAsync("SwitchStateChanged", new SwitchStateChangedDto(player.Role, isOnSwitch));
    }

    public async Task ArriveAtGate(string roomCode)
    {
        var (room, player) = await RequireSession(roomCode);
        if (room is null || player is null) return;

        bool bothPresent;
        int newPhase = 0;

        lock (room.PhaseLock)
        {
            player.AtGate = true;
            bothPresent = room.Players.Count == 2 && room.Players.Values.All(p => p.AtGate);

            if (bothPresent)
            {
                room.Phase++;
                newPhase = room.Phase;
                foreach (var p in room.Players.Values)
                {
                    p.AtGate = false;
                }
            }
        }

        if (bothPresent)
        {
            await Clients.Group(roomCode).SendAsync("PhaseTransition", new PhaseTransitionDto(newPhase));
        }
        else
        {
            var playersPresent = room.Players.Values.Count(p => p.AtGate);
            await Clients.Group(roomCode).SendAsync("GateStatus", new GateStatusDto(playersPresent));
        }
    }

    // Hidden dev/demo shortcut: lets either player jump the whole room straight to
    // the festival ending without playing through all 3 phases (e.g. for a remote
    // demo where both just want to see the ending together).
    public async Task SkipToEnd(string roomCode)
    {
        var (room, player) = await RequireSession(roomCode);
        if (room is null || player is null) return;

        await Clients.Group(roomCode).SendAsync("PhaseTransition", new PhaseTransitionDto(4));
    }

    // Fell into a pit: relay to the other player so their screen shows the sparkle
    // death effect too, instead of the fairy just silently teleporting on respawn.
    public async Task PlayerDied(string roomCode, float x, float y)
    {
        var (room, player) = await RequireSession(roomCode);
        if (room is null || player is null) return;

        await Clients.OthersInGroup(roomCode).SendAsync("PlayerDied", new PlayerDiedDto(player.Role, x, y));
    }

    public async Task LeaveGate(string roomCode)
    {
        var (room, player) = await RequireSession(roomCode);
        if (room is null || player is null) return;

        lock (room.PhaseLock)
        {
            player.AtGate = false;
        }

        var playersPresent = room.Players.Values.Count(p => p.AtGate);
        await Clients.Group(roomCode).SendAsync("GateStatus", new GateStatusDto(playersPresent));
    }

    // Every gameplay method funnels through here first. If the room is gone (e.g. the
    // server restarted and lost its in-memory state) or this connection isn't a
    // recognized player in it (e.g. a silent SignalR auto-reconnect handed out a new
    // connection id), every subsequent call would otherwise just silently no-op —
    // which looks exactly like "nothing syncs" from the client's perspective. Instead
    // we tell the caller immediately so it can surface a clear error and bail out to
    // the menu rather than sit in a session that can never work again.
    private async Task<(RoomState? room, PlayerState? player)> RequireSession(string roomCode)
    {
        if (!rooms.TryGet(roomCode, out var room) || room.FindByConnection(Context.ConnectionId) is not { } player)
        {
            await Clients.Caller.SendAsync("SessionInvalid");
            return (null, null);
        }

        return (room, player);
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var room = rooms.FindByConnection(Context.ConnectionId);
        if (room is not null)
        {
            var player = room.FindByConnection(Context.ConnectionId);
            if (player is not null)
            {
                await Clients.Group(room.Code).SendAsync("PlayerLeft", new PlayerLeftDto(player.Role));
            }

            // This is a 2-player co-op room: it can't continue with only one player
            // left, so tear it down entirely rather than leaving the other player
            // stranded in a room that can never be completed.
            rooms.Remove(room.Code);
        }

        await base.OnDisconnectedAsync(exception);
    }
}
