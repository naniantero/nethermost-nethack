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

    private static readonly TilePos NorthEast = new(11, 4);

    [Fact]
    public void ADiagonalBumpIntoAnOpenDoor_SaysNetHacksWords()
    {
        var b = new WallBumps();
        Snapshot Door(int turn)
        {
            var s = At(turn, east: TerrainKind.Floor);
            s.Terrain[NorthEast.Index] = (byte)TerrainKind.DoorOpen;
            return s;
        }
        b.Note(Door(4), null);
        Assert.Null(b.Note(Door(4), NorthEast));
        Assert.Equal("You can't move diagonally into an intact doorway.", b.Note(Door(4), NorthEast));
    }

    [Fact]
    public void ADiagonalBumpOutOfAnOpenDoor_SaysNetHacksWords()
    {
        var b = new WallBumps();
        Snapshot InDoor(int turn)
        {
            var s = At(turn, east: TerrainKind.Floor);
            s.Terrain[Hero.Index] = (byte)TerrainKind.DoorOpen;
            return s;
        }
        b.Note(InDoor(4), null);
        b.Note(InDoor(4), NorthEast);
        Assert.Equal("You can't move diagonally out of an intact doorway.", b.Note(InDoor(4), NorthEast));
    }

    [Fact]
    public void FromAnOpenDoorDiagonallyIntoStone_ItIsTheStone()
    {
        var b = new WallBumps();
        Snapshot InDoor(int turn)
        {
            var s = At(turn, east: TerrainKind.Floor);
            s.Terrain[Hero.Index] = (byte)TerrainKind.DoorOpen;
            s.Terrain[NorthEast.Index] = (byte)TerrainKind.Stone;
            return s;
        }
        b.Note(InDoor(4), null);
        b.Note(InDoor(4), NorthEast);
        Assert.Equal("It's solid stone.", b.Note(InDoor(4), NorthEast));
    }

    [Fact]
    public void AStraightBumpOrAnEmptyDoorway_IsNoDoorwayBump()
    {
        var b = new WallBumps();
        Snapshot Doorway(int turn)
        {
            var s = At(turn, east: TerrainKind.DoorOpen);
            s.Terrain[NorthEast.Index] = (byte)TerrainKind.Doorway; // no door: NetHack lets the Hero through diagonally
            return s;
        }
        b.Note(Doorway(4), null);
        b.Note(Doorway(4), East);
        Assert.Null(b.Note(Doorway(4), East)); // into an open door straight: something else stopped her
        b.Note(Doorway(4), NorthEast);
        Assert.Null(b.Note(Doorway(4), NorthEast));
    }
}
