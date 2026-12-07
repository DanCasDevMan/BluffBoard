using System.Collections.Concurrent;

namespace BluffBoard.Server.Game;

/// <summary>All open rooms, and which room and player each SignalR connection belongs to.</summary>
public sealed class RoomRegistry(PromptDeck prompts)
{
    // No I or O: easy to confuse with 1 and 0 when read off a screen across the room.
    private const string CodeLetters = "ABCDEFGHJKLMNPQRSTUVWXYZ";

    private readonly ConcurrentDictionary<string, Room> _rooms = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, (string Code, string PlayerId)> _connections = new();

    public int Count => _rooms.Count;

    public IEnumerable<Room> Rooms => _rooms.Values;

    public Room Create()
    {
        while (true)
        {
            var code = string.Concat(Enumerable.Range(0, 4).Select(_ => CodeLetters[Random.Shared.Next(CodeLetters.Length)]));
            var room = new Room(code, prompts.Shuffled(Random.Shared), Random.Shared);
            if (_rooms.TryAdd(code, room)) return room;
        }
    }

    public Room Get(string code) =>
        _rooms.TryGetValue(code.Trim(), out var room) ? room : throw new GameRuleException($"No room with code {code.ToUpperInvariant()}.");

    public void Remove(Room room) => _rooms.TryRemove(room.Code, out _);

    public void Bind(string connectionId, Room room, Player player) => _connections[connectionId] = (room.Code, player.Id);

    public (Room Room, Player Player)? Find(string connectionId)
    {
        if (!_connections.TryGetValue(connectionId, out var entry)) return null;
        if (!_rooms.TryGetValue(entry.Code, out var room)) return null;
        lock (room.Gate)
        {
            var player = room.Players.FirstOrDefault(p => p.Id == entry.PlayerId);
            return player is null ? null : (room, player);
        }
    }

    public void Unbind(string connectionId) => _connections.TryRemove(connectionId, out _);
}

/// <summary>Removes rooms nobody has touched for a while.</summary>
public sealed class IdleRoomCleaner(RoomRegistry rooms, TimeProvider time) : BackgroundService
{
    private static readonly TimeSpan MaxIdle = TimeSpan.FromMinutes(45);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(5), time);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            var now = time.GetUtcNow();
            foreach (var room in rooms.Rooms)
            {
                lock (room.Gate)
                {
                    if (now - room.LastActivity > MaxIdle) rooms.Remove(room);
                }
            }
        }
    }
}
