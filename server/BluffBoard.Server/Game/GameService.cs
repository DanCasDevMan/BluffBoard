using BluffBoard.Server.Contracts;
using BluffBoard.Server.Hubs;
using Microsoft.AspNetCore.SignalR;

namespace BluffBoard.Server.Game;

/// <summary>Runs rooms: applies player actions under the room's lock, starts phase timers, and sends every
/// connected player their own view after each change.</summary>
public sealed class GameService(RoomRegistry rooms, IHubContext<GameHub> hub, TimeProvider time, ILogger<GameService> logger)
{
    public async Task<JoinResult> CreateAsync(string connectionId, string name)
    {
        var room = rooms.Create();
        Player player;
        lock (room.Gate) player = room.AddPlayer(name, connectionId, time.GetUtcNow());
        rooms.Bind(connectionId, room, player);
        await BroadcastAsync(room);
        return new JoinResult(room.Code, player.Token);
    }

    public async Task<JoinResult> JoinAsync(string connectionId, string code, string name)
    {
        var room = rooms.Get(code);
        Player player;
        lock (room.Gate) player = room.AddPlayer(name, connectionId, time.GetUtcNow());
        rooms.Bind(connectionId, room, player);
        await BroadcastAsync(room);
        return new JoinResult(room.Code, player.Token);
    }

    /// <summary>Back after a refresh or a dropped connection.</summary>
    public async Task RejoinAsync(string connectionId, string code, string token)
    {
        var room = rooms.Get(code);
        string? oldConnection;
        Player player;
        lock (room.Gate)
        {
            player = room.Players.FirstOrDefault(p => p.Token == token)
                     ?? throw new GameRuleException("You're no longer in this room. Join it again.");
            oldConnection = player.ConnectionId;
            room.Connect(player, connectionId, time.GetUtcNow());
        }

        if (oldConnection is not null && oldConnection != connectionId) rooms.Unbind(oldConnection);
        rooms.Bind(connectionId, room, player);
        await BroadcastAsync(room);
    }

    public async Task DisconnectAsync(string connectionId, bool leaving)
    {
        if (rooms.Find(connectionId) is not var (room, player)) return;
        rooms.Unbind(connectionId);
        lock (room.Gate)
        {
            // A newer tab of the same player may have taken over already: leave that one alone.
            if (player.ConnectionId != connectionId && !leaving) return;
            var version = room.Version;
            if (leaving) room.Leave(player, time.GetUtcNow());
            else room.Disconnect(player, time.GetUtcNow());
            if (room.Version != version) ScheduleTimeout(room);
        }

        await BroadcastAsync(room);
    }

    /// <summary>Runs a player's action on their room, then updates everyone.</summary>
    public async Task ActAsync(string connectionId, Action<Room, Player, DateTimeOffset> action)
    {
        if (rooms.Find(connectionId) is not var (room, player))
            throw new GameRuleException("You're not in a room.");

        lock (room.Gate)
        {
            var version = room.Version;
            action(room, player, time.GetUtcNow());
            if (room.Version != version) ScheduleTimeout(room);
        }

        await BroadcastAsync(room);
    }

    /// <summary>Call with the room's lock held, right after a phase change.</summary>
    private void ScheduleTimeout(Room room)
    {
        if (room.Deadline is not { } deadline) return;
        var version = room.Version;
        var delay = deadline - time.GetUtcNow();
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(delay < TimeSpan.Zero ? TimeSpan.Zero : delay, time);
                lock (room.Gate)
                {
                    if (!room.Timeout(version, time.GetUtcNow())) return;
                    ScheduleTimeout(room);
                }

                await BroadcastAsync(room);
            }
            catch (Exception e)
            {
                logger.LogError(e, "Timer failed in room {Code}", room.Code);
            }
        });
    }

    private Task BroadcastAsync(Room room)
    {
        List<(string ConnectionId, RoomView View)> views;
        lock (room.Gate)
        {
            var now = time.GetUtcNow();
            views = room.Players
                .Where(p => p.Connected)
                .Select(p => (p.ConnectionId!, room.ViewFor(p, now)))
                .ToList();
        }

        return Task.WhenAll(views.Select(v => hub.Clients.Client(v.ConnectionId).SendAsync("state", v.View)));
    }
}
