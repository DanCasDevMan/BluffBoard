using BluffBoard.Server.Contracts;
using BluffBoard.Server.Game;
using Microsoft.AspNetCore.SignalR;

namespace BluffBoard.Server.Hubs;

/// <summary>What the client can call. State comes back as a "state" message with a <see cref="RoomView"/>.</summary>
public sealed class GameHub(GameService game) : Hub
{
    public Task<JoinResult> CreateRoom(string name) => Guard(() => game.CreateAsync(Context.ConnectionId, name));

    public Task<JoinResult> JoinRoom(string code, string name) => Guard(() => game.JoinAsync(Context.ConnectionId, code, name));

    public Task Rejoin(string code, string token) => Guard(() => game.RejoinAsync(Context.ConnectionId, code, token));

    public Task Leave() => game.DisconnectAsync(Context.ConnectionId, leaving: true);

    public Task AddCustomPrompt(string text, string answer) =>
        Act((room, me, now) => room.AddCustomPrompt(me, text, answer, now));

    public Task StartGame(int rounds) => Act((room, me, now) => room.Start(me, rounds, now));

    public Task SubmitLie(string text) => Act((room, me, now) => room.SubmitLie(me, text, now));

    public Task Vote(string choiceId) => Act((room, me, now) => room.Vote(me, choiceId, now));

    public Task Next() => Act((room, me, now) => room.Next(me, now));

    public Task BackToLobby() => Act((room, me, now) => room.BackToLobby(me, now));

    public override Task OnDisconnectedAsync(Exception? exception) =>
        game.DisconnectAsync(Context.ConnectionId, leaving: false);

    private Task Act(Action<Room, Player, DateTimeOffset> action) => Guard(() => game.ActAsync(Context.ConnectionId, action));

    /// <summary>Rule errors reach the player as a readable message; anything else stays a generic server error.</summary>
    private static async Task<T> Guard<T>(Func<Task<T>> call)
    {
        try { return await call(); }
        catch (GameRuleException e) { throw new HubException(e.Message); }
    }

    private static async Task Guard(Func<Task> call)
    {
        try { await call(); }
        catch (GameRuleException e) { throw new HubException(e.Message); }
    }
}
