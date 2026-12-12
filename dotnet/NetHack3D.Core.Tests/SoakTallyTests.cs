using System.Collections.Generic;
using NetHack3D.Core.Bench;
using Xunit;

namespace NetHack3D.Core.Tests;

public class SoakTallyTests
{
    private static Snapshot At(int turn) => new() { Status = new Dictionary<string, string> { ["time"] = $"T:{turn}" } };

    [Fact]
    public void A_fresh_tally_is_game_zero_of_one_at_turn_zero()
    {
        var t = new SoakTally();
        Assert.Equal((0, 1, 0, 0), (t.Game, t.Games, t.Deaths, t.Turns));
    }

    [Fact]
    public void Turns_follow_the_Cores_count()
    {
        var t = new SoakTally();
        t.Note(At(5));
        t.Note(At(12));
        Assert.Equal(12, t.Turns);
    }

    [Fact]
    public void A_Snapshot_without_a_turn_doesnt_lower_it()
    {
        var t = new SoakTally();
        t.Note(At(12));
        t.Note(new Snapshot());
        Assert.Equal(12, t.Turns);
    }

    [Fact]
    public void Turns_add_up_across_games_and_an_end_is_a_death()
    {
        var t = new SoakTally();
        t.Note(At(100));
        t.Ended();
        Assert.Equal((1, 2, 1, 100), (t.Game, t.Games, t.Deaths, t.Turns));
        t.Note(At(1));
        t.Note(At(30));
        Assert.Equal(130, t.Turns);
    }
}
