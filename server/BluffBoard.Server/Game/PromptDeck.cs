using System.Text.Json;

namespace BluffBoard.Server.Game;

/// <summary>The built-in prompts from Data/prompts.json.</summary>
public sealed class PromptDeck
{
    public PromptDeck(IWebHostEnvironment env)
        : this(Load(Path.Combine(env.ContentRootPath, "Data", "prompts.json")))
    {
    }

    public PromptDeck(IReadOnlyList<Prompt> prompts) => All = prompts;

    public IReadOnlyList<Prompt> All { get; }

    public Queue<Prompt> Shuffled(Random random)
    {
        var copy = All.ToArray();
        random.Shuffle(copy);
        return new Queue<Prompt>(copy);
    }

    private static IReadOnlyList<Prompt> Load(string path)
    {
        using var stream = File.OpenRead(path);
        return JsonSerializer.Deserialize<List<Prompt>>(stream, new JsonSerializerOptions(JsonSerializerDefaults.Web))
               ?? throw new InvalidOperationException($"No prompts in {path}");
    }
}
