using BluffBoard.Server.Contracts;

namespace BluffBoard.Server.Game;

/// <summary>
/// One game. Pure rules and state: no SignalR, no timers. Callers hold <see cref="Gate"/> while calling it and pass
/// in the current time; <see cref="GameService"/> runs the timers and sends the views.
/// </summary>
public sealed class Room(string code, Queue<Prompt> deck, Random random)
{
    public const int MinPlayers = 3;
    public const int MaxPlayers = 20;
    public const int MaxNameLength = 16;
    public const int MaxLieLength = 60;
    public const int MaxCustomPrompts = 30;
    public const int TruthPoints = 1000;
    public const int FoolPoints = 500;

    public static readonly TimeSpan WriteTime = TimeSpan.FromSeconds(75);
    public static readonly TimeSpan VoteTime = TimeSpan.FromSeconds(35);
    public static readonly TimeSpan RevealStepTime = TimeSpan.FromSeconds(4);
    public static readonly TimeSpan RevealScoresTime = TimeSpan.FromSeconds(10);

    private readonly Dictionary<string, string> _lies = [];
    private readonly Dictionary<string, string> _votes = [];
    private readonly Dictionary<string, int> _gains = [];
    private readonly Queue<Prompt> _rounds = new();
    private List<Choice> _choices = [];

    public string Code { get; } = code;
    public object Gate { get; } = new();
    public List<Player> Players { get; } = [];
    public List<Prompt> CustomPrompts { get; } = [];
    public Phase Phase { get; private set; } = Phase.Lobby;
    public int Round { get; private set; }
    public int TotalRounds { get; private set; } = 6;
    public Prompt? Prompt { get; private set; }
    public DateTimeOffset? Deadline { get; private set; }

    /// <summary>Changes on every phase change, so a timer started for an old phase can tell it is stale.</summary>
    public int Version { get; private set; }

    public DateTimeOffset LastActivity { get; private set; }

    private bool IsLastRound => Round == TotalRounds;
    private IEnumerable<Player> Connected => Players.Where(p => p.Connected);

    public Player AddPlayer(string name, string connectionId, DateTimeOffset now)
    {
        name = TextRules.Clean(name);
        if (name.Length == 0) throw new GameRuleException("Pick a name first.");
        if (name.Length > MaxNameLength) throw new GameRuleException($"Names can be at most {MaxNameLength} characters.");
        if (Players.Count >= MaxPlayers) throw new GameRuleException("This room is full.");
        if (Players.Any(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
            throw new GameRuleException("Someone in this room already has that name.");

        var player = new Player(Guid.NewGuid().ToString("N")[..8], Guid.NewGuid().ToString("N"), name)
        {
            IsHost = !Connected.Any(),
            ConnectionId = connectionId,
        };
        Players.Add(player);
        Touch(now);
        return player;
    }

    public void Connect(Player player, string connectionId, DateTimeOffset now)
    {
        player.ConnectionId = connectionId;
        if (!Players.Any(p => p.IsHost && p.Connected)) MakeHost(player);
        Touch(now);
    }

    public void Disconnect(Player player, DateTimeOffset now)
    {
        // They stay in the list (greyed out) so a page refresh brings them back with their score.
        player.ConnectionId = null;
        if (player.IsHost && Connected.FirstOrDefault() is { } next) MakeHost(next);
        // The game should not wait for someone who left.
        AdvanceIfEveryoneIsDone(now);
        Touch(now);
    }

    /// <summary>Leaves for good: in the lobby the player disappears, mid-game they keep their score on the board.</summary>
    public void Leave(Player player, DateTimeOffset now)
    {
        Disconnect(player, now);
        if (Phase is Phase.Lobby or Phase.Final) Players.Remove(player);
    }

    public void AddCustomPrompt(Player player, string text, string answer, DateTimeOffset now)
    {
        text = TextRules.Clean(text);
        answer = TextRules.Clean(answer);
        if (Phase != Phase.Lobby) throw new GameRuleException("Add prompts in the lobby, before the game starts.");
        if (text.Length is < 8 or > 160) throw new GameRuleException("A prompt needs 8 to 160 characters.");
        if (answer.Length is 0 or > MaxLieLength) throw new GameRuleException($"The answer needs 1 to {MaxLieLength} characters.");
        if (CustomPrompts.Count >= MaxCustomPrompts) throw new GameRuleException("That's plenty of custom prompts!");
        CustomPrompts.Add(new Prompt($"From {player.Name}", text, answer));
        Touch(now);
    }

    public void Start(Player player, int rounds, DateTimeOffset now)
    {
        RequireHost(player);
        if (Phase is not (Phase.Lobby or Phase.Final)) throw new GameRuleException("The game is already running.");
        if (Connected.Count() < MinPlayers) throw new GameRuleException($"You need at least {MinPlayers} players.");
        if (rounds is < 1 or > 15) throw new GameRuleException("Play between 1 and 15 rounds.");

        TotalRounds = rounds;
        Round = 0;
        foreach (var p in Players) p.Score = 0;
        Players.RemoveAll(p => !p.Connected);

        // Office prompts first priority, mixed in with the built-in ones.
        _rounds.Clear();
        var custom = CustomPrompts.ToArray();
        random.Shuffle(custom);
        var picked = custom.Take(rounds).ToList();
        while (picked.Count < rounds) picked.Add(NextBuiltIn());
        random.Shuffle(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(picked));
        foreach (var prompt in picked) _rounds.Enqueue(prompt);
        CustomPrompts.RemoveAll(picked.Contains);

        StartRound(now);
    }

    public void SubmitLie(Player player, string text, DateTimeOffset now)
    {
        text = TextRules.Clean(text);
        if (Phase != Phase.Writing) throw new GameRuleException("It's not time to write.");
        if (text.Length == 0) throw new GameRuleException("Write something!");
        if (text.Length > MaxLieLength) throw new GameRuleException($"Keep it under {MaxLieLength} characters.");
        if (TextRules.IsTooCloseToTruth(text, Prompt!))
            throw new GameRuleException("That's the real answer (or too close)! Write a lie instead.");

        _lies[player.Id] = text;
        Touch(now);
        AdvanceIfEveryoneIsDone(now);
    }

    public void Vote(Player player, string choiceId, DateTimeOffset now)
    {
        if (Phase != Phase.Voting) throw new GameRuleException("It's not time to vote.");
        var choice = _choices.FirstOrDefault(c => c.Id == choiceId) ?? throw new GameRuleException("Unknown answer.");
        if (choice.AuthorIds.Contains(player.Id)) throw new GameRuleException("You can't vote for your own lie!");

        _votes[player.Id] = choiceId;
        Touch(now);
        AdvanceIfEveryoneIsDone(now);
    }

    /// <summary>The host skips the rest of the reveal.</summary>
    public void Next(Player player, DateTimeOffset now)
    {
        RequireHost(player);
        if (Phase != Phase.Reveal) throw new GameRuleException("Nothing to skip right now.");
        AfterReveal(now);
    }

    public void BackToLobby(Player player, DateTimeOffset now)
    {
        RequireHost(player);
        if (Phase != Phase.Final) throw new GameRuleException("Finish the game first.");
        Phase = Phase.Lobby;
        Deadline = null;
        Version++;
        Touch(now);
    }

    /// <summary>Called when a phase's time runs out. Ignored if the phase already changed.</summary>
    public bool Timeout(int version, DateTimeOffset now)
    {
        if (version != Version) return false;
        switch (Phase)
        {
            case Phase.Writing: StartVoting(now); break;
            case Phase.Voting: StartReveal(now); break;
            case Phase.Reveal: AfterReveal(now); break;
            default: return false;
        }

        return true;
    }

    public RoomView ViewFor(Player me, DateTimeOffset now)
    {
        var players = Players
            .OrderByDescending(p => p.Score)
            .ThenBy(p => p.Name)
            .Select(p => new PlayerView(p.Id, p.Name, p.Score, _gains.GetValueOrDefault(p.Id), p.IsHost, p.Connected, IsDone(p)))
            .ToList();

        var showPrompt = Phase is Phase.Writing or Phase.Voting or Phase.Reveal;
        var choices = Phase == Phase.Voting
            ? _choices.Select(c => new ChoiceView(c.Id, c.Text, c.AuthorIds.Contains(me.Id))).ToList()
            : null;

        return new RoomView(
            Code,
            Phase,
            Round,
            TotalRounds,
            IsLastRound && TotalRounds > 1,
            Deadline?.ToUnixTimeMilliseconds(),
            now.ToUnixTimeMilliseconds(),
            me.Id,
            me.IsHost,
            players,
            showPrompt ? new PromptView(Prompt!.Category, Prompt.Text) : null,
            _lies.GetValueOrDefault(me.Id),
            choices,
            _votes.GetValueOrDefault(me.Id),
            Phase == Phase.Reveal ? BuildReveal() : null,
            CustomPrompts.Count);
    }

    private bool IsDone(Player player) => Phase switch
    {
        Phase.Writing => _lies.ContainsKey(player.Id),
        Phase.Voting => _votes.ContainsKey(player.Id),
        _ => false,
    };

    private void AdvanceIfEveryoneIsDone(DateTimeOffset now)
    {
        if (Phase is not (Phase.Writing or Phase.Voting)) return;
        var connected = Connected.ToList();
        if (connected.Count == 0 || !connected.All(IsDone)) return;
        if (Phase == Phase.Writing) StartVoting(now);
        else StartReveal(now);
    }

    private void StartRound(DateTimeOffset now)
    {
        Round++;
        Prompt = _rounds.Dequeue();
        _lies.Clear();
        _votes.Clear();
        _gains.Clear();
        _choices = [];
        EnterPhase(Phase.Writing, now + WriteTime, now);
    }

    private void StartVoting(DateTimeOffset now)
    {
        // Identical lies merge into one choice: everyone who wrote it shares the credit.
        var choices = new List<Choice>();
        foreach (var (authorId, text) in _lies)
        {
            var existing = choices.FirstOrDefault(c => TextRules.Normalize(c.Text) == TextRules.Normalize(text));
            if (existing is not null) existing.AuthorIds.Add(authorId);
            else choices.Add(new Choice(NewId(), text, false, [authorId]));
        }

        choices.Add(new Choice(NewId(), Prompt!.Answer, true, []));
        random.Shuffle(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(choices));
        _choices = choices;
        EnterPhase(Phase.Voting, now + VoteTime, now);
        // Anyone who has only the truth and their own lie left still has to pick, so no auto-advance here.
    }

    private void StartReveal(DateTimeOffset now)
    {
        var multiplier = IsLastRound && TotalRounds > 1 ? 2 : 1;
        _gains.Clear();
        foreach (var (voterId, choiceId) in _votes)
        {
            var choice = _choices.First(c => c.Id == choiceId);
            if (choice.IsTruth) Gain(voterId, TruthPoints * multiplier);
            else foreach (var authorId in choice.AuthorIds) Gain(authorId, FoolPoints * multiplier);
        }

        foreach (var player in Players) player.Score += _gains.GetValueOrDefault(player.Id);
        // The client shows one answer every few seconds, then the scores: give it time to get through them all.
        var steps = BuildReveal().Count;
        EnterPhase(Phase.Reveal, now + RevealStepTime * steps + RevealScoresTime, now);
    }

    private void AfterReveal(DateTimeOffset now)
    {
        if (_rounds.Count > 0) StartRound(now);
        else EnterPhase(Phase.Final, null, now);
    }

    private List<RevealView> BuildReveal()
    {
        var multiplier = IsLastRound && TotalRounds > 1 ? 2 : 1;
        string NameOf(string id) => Players.FirstOrDefault(p => p.Id == id)?.Name ?? "(left)";
        List<string> VotersOf(Choice c) => _votes.Where(v => v.Value == c.Id).Select(v => NameOf(v.Key)).ToList();

        // Lies that fooled someone first (least to most votes), then the truth last for the drum roll.
        // Lies that fooled nobody are skipped: nothing to see.
        return _choices
            .Where(c => !c.IsTruth && VotersOf(c).Count > 0)
            .OrderBy(c => VotersOf(c).Count)
            .Append(_choices.Single(c => c.IsTruth))
            .Select(c => new RevealView(
                c.Id,
                c.Text,
                c.IsTruth,
                c.AuthorIds.Select(NameOf).ToList(),
                VotersOf(c),
                c.IsTruth ? TruthPoints * multiplier : VotersOf(c).Count * FoolPoints * multiplier))
            .ToList();
    }

    private void EnterPhase(Phase phase, DateTimeOffset? deadline, DateTimeOffset now)
    {
        Phase = phase;
        Deadline = deadline;
        Version++;
        Touch(now);
    }

    private Prompt NextBuiltIn()
    {
        if (deck.Count == 0) throw new GameRuleException("Out of prompts!");
        var prompt = deck.Dequeue();
        deck.Enqueue(prompt); // Cycles back only after every other prompt was used.
        return prompt;
    }

    private void Gain(string playerId, int points) => _gains[playerId] = _gains.GetValueOrDefault(playerId) + points;

    private void MakeHost(Player player)
    {
        foreach (var p in Players) p.IsHost = false;
        player.IsHost = true;
    }

    private static void RequireHost(Player player)
    {
        if (!player.IsHost) throw new GameRuleException("Only the host can do that.");
    }

    private static string NewId() => Guid.NewGuid().ToString("N")[..8];

    private void Touch(DateTimeOffset now) => LastActivity = now;
}
