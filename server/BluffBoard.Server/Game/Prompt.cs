namespace BluffBoard.Server.Game;

/// <summary>A question with one true answer. Players invent fake answers to fool each other.</summary>
public sealed record Prompt(string Category, string Text, string Answer, string[]? Alternates = null)
{
    /// <summary>The answer and its accepted variants: a lie matching any of these is rejected.</summary>
    public IEnumerable<string> AcceptedAnswers => [Answer, .. Alternates ?? []];
}
