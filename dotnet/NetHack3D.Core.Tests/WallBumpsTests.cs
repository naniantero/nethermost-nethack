using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

/// <summary>Agent-tester issue 33 (developer, 2026-12-12): a wall bump says what it is, once it comes again.</summary>
public class WallBumpsTests
{
    private static readonly TilePos Hero = new(10, 5);
    private static readonly TilePos East = new(11, 5);

    /// <summary>The Hero at <paramref name="hero"/> on turn <paramref name="turn"/>, a wall east of the start Tile.</summary>
    private static Snapshot At(int turn, TilePos? hero = null, TerrainKind east = TerrainKind.Wall, params string[] messages)
    {
        var s = Fixtures.Map(hero: hero ?? Hero, status: new Dictionary<string, string> { ["time"] = turn.ToString() }, messages: messages);
        s.Terrain[East.Index] = (byte)east;
        return s;
    }

    [Fact]
    public void TheSecondBumpIntoTheSameWall_SaysItIsAWall()
    {
        var b = new WallBumps();
        Assert.Null(b.Note(At(7), null)); // the Snapshot before the push
        Assert.Null(b.Note(At(7), East)); // the first bump: NetHack's silence
        Assert.Equal("It's a wall.", b.Note(At(7), East));
        Assert.Null(b.Note(At(7), East)); // once per run of bumps
    }

    [Fact]
    public void SolidStone_IsNamedAsNetHackNamesIt()
    {
        var b = new WallBumps();
        b.Note(At(3, east: TerrainKind.Stone), null);
        b.Note(At(3, east: TerrainKind.Stone), East);
        Assert.Equal("It's solid stone.", b.Note(At(3, east: TerrainKind.Stone), East));
    }

    [Fact]
    public void AStepOrATurnBetween_StartsTheCountAgain()
    {
        var b = new WallBumps();
        b.Note(At(7), null);
        Assert.Null(b.Note(At(7), East));
        Assert.Null(b.Note(At(8), East)); // a turn passed: not a bump
        Assert.Null(b.Note(At(8), East)); // the first bump again
        Assert.Equal("It's a wall.", b.Note(At(8), East));
    }

    [Fact]
    public void NotAWall_OrAMessage_IsNoBump()
    {
        var b = new WallBumps();
        b.Note(At(7, east: TerrainKind.DoorClosed), null);
        Assert.Null(b.Note(At(7, east: TerrainKind.DoorClosed), East));
        Assert.Null(b.Note(At(7, east: TerrainKind.DoorClosed), East));

        b = new WallBumps();
        b.Note(At(7), null);
        Assert.Null(b.Note(At(7, messages: "You hear a door open."), East));
        Assert.Null(b.Note(At(7), East)); // the first clean bump
        Assert.Equal("It's a wall.", b.Note(At(7), East));
    }

    [Fact]
    public void AnAimNotBesideTheHero_IsNoBump()
    {
        var b = new WallBumps();
        var far = new TilePos(14, 5);
        var s = At(7);
        s.Terrain[far.Index] = (byte)TerrainKind.Wall;
        b.Note(s, null);
        Assert.Null(b.Note(s, far));
        Assert.Null(b.Note(s, far));
    }
}
