using System.Collections.Concurrent;

namespace OmoriRelay.Server.Rooms;

public class RoomStore
{
    private readonly ConcurrentDictionary<string, RoomState> _rooms = new();

    public RoomState CreateRoom()
    {
        for (var attempt = 0; attempt < 20; attempt++)
        {
            var code = RoomCodeGenerator.Generate();
            var room = new RoomState { Code = code };
            if (_rooms.TryAdd(code, room))
            {
                return room;
            }
        }

        throw new InvalidOperationException("Could not generate a unique room code after 20 attempts.");
    }

    public bool TryGet(string code, out RoomState room) => _rooms.TryGetValue(code, out room!);

    public void Remove(string code) => _rooms.TryRemove(code, out _);

    public RoomState? FindByConnection(string connectionId) =>
        _rooms.Values.FirstOrDefault(r => r.FindByConnection(connectionId) is not null);
}
