using BluffBoard.Server.Game;

namespace BluffBoard.Server.Contracts;

/// <summary>Everything one player's screen needs. Each player gets their own copy: nobody sees who wrote which lie
/// until the reveal.</summary>
public sealed record RoomView(
    string Code,
    Phase Phase,
    int Round,
    int TotalRounds,
    bool DoublePoints,
    long? DeadlineMs,
    long ServerNowMs,
    string MeId,
    bool IsHost,
    IReadOnlyList<PlayerView> Players,
    PromptView? Prompt,
    string? MyLie,
    IReadOnlyList<ChoiceView>? Choices,
    string? MyVote,
    IReadOnlyList<RevealView>? Reveal,
    int CustomPromptCount);

/// <param name="Done">Has written a lie (writing) or voted (voting).</param>
/// <param name="Gained">Points won in the last revealed round.</param>
public sealed record PlayerView(string Id, string Name, int Score, int Gained, bool IsHost, bool Connected, bool Done);

public sealed record PromptView(string Category, string Text);

public sealed record ChoiceView(string Id, string Text, bool Mine);

/// <param name="Points">What each author got from this choice (lies), or what each voter got (truth).</param>
public sealed record RevealView(string Id, string Text, bool IsTruth, IReadOnlyList<string> Authors, IReadOnlyList<string> Voters, int Points);

public sealed record JoinResult(string Code, string Token);
