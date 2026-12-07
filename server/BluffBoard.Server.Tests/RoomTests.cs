using BluffBoard.Server.Game;

namespace BluffBoard.Server.Tests;

public class RoomTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);
    private static readonly Prompt Owls = new("Animal kingdom", "A group of owls is called a _____.", "parliament");

    private static (Room Room, Player Ana, Player Ben, Player Cy) StartedRoom(int rounds = 2)
    {
        var deck = new Queue<Prompt>([Owls]);
        var room = new Room("ABCD", deck, new Random(1));
        var ana = room.AddPlayer("Ana", "c1", Now);
        var ben = room.AddPlayer("Ben", "c2", Now);
        var cy = room.AddPlayer("Cy", "c3", Now);
        room.Start(ana, rounds, Now);
        return (room, ana, ben, cy);
    }

    private static string ChoiceId(Room room, Player viewer, string text) =>
        room.ViewFor(viewer, Now).Choices!.Single(c => c.Text == text).Id;

    [Fact]
    public void First_player_is_host_and_only_host_can_start()
    {
        var room = new Room("ABCD", new Queue<Prompt>([Owls]), new Random(1));
        var ana = room.AddPlayer("Ana", "c1", Now);
        var ben = room.AddPlayer("Ben", "c2", Now);
        room.AddPlayer("Cy", "c3", Now);

        Assert.True(ana.IsHost);
        Assert.Throws<GameRuleException>(() => room.Start(ben, 3, Now));
        room.Start(ana, 3, Now);
        Assert.Equal(Phase.Writing, room.Phase);
    }

    [Fact]
    public void Needs_three_players()
    {
        var room = new Room("ABCD", new Queue<Prompt>([Owls]), new Random(1));
        var ana = room.AddPlayer("Ana", "c1", Now);
        room.AddPlayer("Ben", "c2", Now);
        Assert.Throws<GameRuleException>(() => room.Start(ana, 3, Now));
    }

    [Fact]
    public void Duplicate_names_are_refused()
    {
        var room = new Room("ABCD", new Queue<Prompt>([Owls]), new Random(1));
        room.AddPlayer("Ana", "c1", Now);
        Assert.Throws<GameRuleException>(() => room.AddPlayer(" ana ", "c2", Now));
    }

    [Theory]
    [InlineData("Parliament")]
    [InlineData("a parliament!")]
    [InlineData("the owl parliament")]
    public void Lies_matching_the_truth_are_refused(string lie)
    {
        var (room, ana, _, _) = StartedRoom();
        Assert.Throws<GameRuleException>(() => room.SubmitLie(ana, lie, Now));
    }

    [Fact]
    public void Voting_starts_when_everyone_has_written()
    {
        var (room, ana, ben, cy) = StartedRoom();
        room.SubmitLie(ana, "hoot", Now);
        room.SubmitLie(ben, "wisdom", Now);
        Assert.Equal(Phase.Writing, room.Phase);

        room.SubmitLie(cy, "screech", Now);
        Assert.Equal(Phase.Voting, room.Phase);
        Assert.Equal(4, room.ViewFor(ana, Now).Choices!.Count);
    }

    [Fact]
    public void Identical_lies_merge_and_share_the_credit()
    {
        var (room, ana, ben, cy) = StartedRoom();
        room.SubmitLie(ana, "Hoot", Now);
        room.SubmitLie(ben, "hoot!", Now);
        room.SubmitLie(cy, "screech", Now);

        var choices = room.ViewFor(cy, Now).Choices!;
        Assert.Equal(3, choices.Count);

        room.Vote(ana, ChoiceId(room, ana, "screech"), Now);
        room.Vote(ben, ChoiceId(room, ben, "parliament"), Now);
        room.Vote(cy, choices.Single(c => c.Text == "Hoot").Id, Now);

        Assert.Equal(Phase.Reveal, room.Phase);
        Assert.Equal(Room.FoolPoints, ana.Score); // Cy fell for the shared lie
        Assert.Equal(Room.TruthPoints + Room.FoolPoints, ben.Score);
        Assert.Equal(Room.FoolPoints, cy.Score); // Ana fell for screech
    }

    [Fact]
    public void Cannot_vote_for_your_own_lie()
    {
        var (room, ana, ben, cy) = StartedRoom();
        room.SubmitLie(ana, "hoot", Now);
        room.SubmitLie(ben, "wisdom", Now);
        room.SubmitLie(cy, "screech", Now);

        var mine = room.ViewFor(ana, Now).Choices!.Single(c => c.Mine);
        Assert.Throws<GameRuleException>(() => room.Vote(ana, mine.Id, Now));
    }

    [Fact]
    public void Last_round_doubles_points_and_game_ends()
    {
        var (room, ana, ben, cy) = StartedRoom(rounds: 1);
        // A one-round game has no "last round" bonus.
        Assert.False(room.ViewFor(ana, Now).DoublePoints);

        room = StartedRoom(rounds: 2).Room;
        var players = room.Players;
        foreach (var round in new[] { 1, 2 })
        {
            foreach (var p in players) room.SubmitLie(p, $"lie {p.Name} {round}", Now);
            foreach (var p in players) room.Vote(p, ChoiceId(room, p, "parliament"), Now);
            Assert.Equal(Phase.Reveal, room.Phase);
            room.Next(players[0], Now);
        }

        Assert.Equal(Phase.Final, room.Phase);
        Assert.All(players, p => Assert.Equal(Room.TruthPoints * 3, p.Score)); // 1000 + 2000
    }

    [Fact]
    public void Timeout_moves_on_without_missing_players_and_ignores_stale_timers()
    {
        var (room, ana, _, _) = StartedRoom();
        var writingVersion = room.Version;
        room.SubmitLie(ana, "hoot", Now);

        Assert.True(room.Timeout(writingVersion, Now));
        Assert.Equal(Phase.Voting, room.Phase);
        Assert.False(room.Timeout(writingVersion, Now)); // old timer
        Assert.Equal(2, room.ViewFor(ana, Now).Choices!.Count);
    }

    [Fact]
    public void Disconnected_players_are_not_waited_for_and_host_moves_on()
    {
        var (room, ana, ben, cy) = StartedRoom();
        room.SubmitLie(ben, "wisdom", Now);
        room.SubmitLie(cy, "screech", Now);

        room.Disconnect(ana, Now);

        Assert.Equal(Phase.Voting, room.Phase);
        Assert.True(ben.IsHost);
        Assert.False(ana.IsHost);
    }

    [Fact]
    public void Custom_prompts_are_played()
    {
        var room = new Room("ABCD", new Queue<Prompt>([Owls]), new Random(1));
        var ana = room.AddPlayer("Ana", "c1", Now);
        room.AddPlayer("Ben", "c2", Now);
        room.AddPlayer("Cy", "c3", Now);
        room.AddCustomPrompt(ana, "Ben's secret talent is _____.", "juggling", Now);

        room.Start(ana, 1, Now);

        Assert.Equal("juggling", room.Prompt!.Answer);
        Assert.Empty(room.CustomPrompts);
    }
}
