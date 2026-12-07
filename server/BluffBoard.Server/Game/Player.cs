namespace BluffBoard.Server.Game;

public sealed class Player(string id, string token, string name)
{
    public string Id { get; } = id;

    /// <summary>Secret kept by the player's browser, used to rejoin after a refresh or a dropped connection.</summary>
    public string Token { get; } = token;

    public string Name { get; } = name;
    public int Score { get; set; }
    public bool IsHost { get; set; }
    public string? ConnectionId { get; set; }
    public bool Connected => ConnectionId is not null;
}

public enum Phase
{
    Lobby,
    Writing,
    Voting,
    Reveal,
    Final,
}

/// <summary>One answer on the voting screen: the truth, or a lie written by one or more players.</summary>
public sealed record Choice(string Id, string Text, bool IsTruth, List<string> AuthorIds);

public sealed class GameRuleException(string message) : Exception(message);
