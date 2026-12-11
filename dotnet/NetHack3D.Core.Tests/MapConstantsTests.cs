using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class MapConstantsTests
{
    private static byte[] BlankStone() => Fixtures.Map(TerrainKind.Stone).Terrain;

    [Fact]
    public void TerrainAt_OutOfBounds_ReturnsNone()
    {
        var t = BlankStone();
        Assert.Equal(TerrainKind.None, MapConstants.TerrainAt(t, -1, 0));
        Assert.Equal(TerrainKind.None, MapConstants.TerrainAt(t, MapConstants.Cols, 0));
        Assert.Equal(TerrainKind.None, MapConstants.TerrainAt(t, 0, -1));
        Assert.Equal(TerrainKind.None, MapConstants.TerrainAt(t, 0, MapConstants.Rows));
    }

    [Fact]
    public void IsWall_MatchesWallsAndDoors()
    {
        var t = BlankStone();
        t[new TilePos(5, 5).Index] = (byte)TerrainKind.Wall;
        t[new TilePos(6, 5).Index] = (byte)TerrainKind.DoorClosed;
        t[new TilePos(7, 5).Index] = (byte)TerrainKind.Floor;

        Assert.True(MapConstants.IsWall(t, 5, 5));
        Assert.True(MapConstants.IsWall(t, 6, 5));
        Assert.False(MapConstants.IsWall(t, 7, 5));
        Assert.False(MapConstants.IsWall(t, 4, 5));
    }

    [Fact]
    public void IsFrontWall_TrueSouthOfOpenGround()
    {
        var t = BlankStone();
        t[new TilePos(10, 4).Index] = (byte)TerrainKind.Floor;
        t[new TilePos(10, 5).Index] = (byte)TerrainKind.Wall;
        t[new TilePos(10, 3).Index] = (byte)TerrainKind.Wall;

        Assert.True(MapConstants.IsFrontWall(t, 10, 5));
        Assert.False(MapConstants.IsFrontWall(t, 10, 3));
    }

    [Fact]
    public void FromIndex_IsTheInverseOfIndex()
    {
        Assert.Equal(new TilePos(0, 0), TilePos.FromIndex(0));
        Assert.Equal(new TilePos(MapConstants.Cols - 1, 0), TilePos.FromIndex(MapConstants.Cols - 1));
        Assert.Equal(new TilePos(3, 2), TilePos.FromIndex(2 * MapConstants.Cols + 3));
        Assert.Equal(new TilePos(MapConstants.Cols - 1, MapConstants.Rows - 1), TilePos.FromIndex(MapConstants.TileCount - 1));
    }

    [Theory]
    [InlineData(TerrainKind.Doorway, true)]
    [InlineData(TerrainKind.DoorOpen, true)]
    [InlineData(TerrainKind.DoorClosed, true)]
    [InlineData(TerrainKind.Wall, false)]
    [InlineData(TerrainKind.Floor, false)]
    [InlineData(TerrainKind.None, false)]
    public void IsDoor_TheThreeDoorKinds(TerrainKind t, bool door) => Assert.Equal(door, MapConstants.IsDoor(t));

    [Fact]
    public void DoorInRow_WhenAWallOrDoorIsBesideIt()
    {
        var t = BlankStone();
        t[new TilePos(5, 5).Index] = (byte)TerrainKind.DoorClosed;
        Assert.False(MapConstants.DoorInRow(t, 5, 5));
        t[new TilePos(4, 5).Index] = (byte)TerrainKind.Wall;
        Assert.True(MapConstants.DoorInRow(t, 5, 5));
        t[new TilePos(4, 5).Index] = (byte)TerrainKind.Stone;
        t[new TilePos(6, 5).Index] = (byte)TerrainKind.Doorway;
        Assert.True(MapConstants.DoorInRow(t, 5, 5));
        t[new TilePos(6, 5).Index] = (byte)TerrainKind.Stone;
        t[new TilePos(5, 4).Index] = (byte)TerrainKind.Wall;
        Assert.False(MapConstants.DoorInRow(t, 5, 5));
        Assert.False(MapConstants.DoorInRow(t, 0, 0)); // the map's edge is no wall
    }

    [Theory]
    [InlineData(TileFlags.None, false, false)]
    [InlineData(TileFlags.CanSee, true, true)]
    [InlineData(TileFlags.Seen, false, true)]
    [InlineData(TileFlags.Lit, false, false)]
    [InlineData(TileFlags.Seen | TileFlags.CanSee | TileFlags.Lit, true, true)]
    public void CanSee_AndKnown_ReadTheFlags(TileFlags f, bool canSee, bool known)
    {
        var flags = new byte[] { 0, (byte)f };
        Assert.Equal(canSee, MapConstants.CanSee(flags, 1));
        Assert.Equal(known, MapConstants.Known(flags, 1));
    }

    [Theory]
    [InlineData(5, 3, 2)]
    [InlineData(-1, 3, 2)]
    [InlineData(-3, 3, 0)]
    [InlineData(-7, 3, 2)]
    public void PosMod_IsNeverNegative(int a, int b, int m) => Assert.Equal(m, MapConstants.PosMod(a, b));

    [Theory]
    [InlineData('_', FeatureKind.Altar)]
    [InlineData('{', FeatureKind.Fountain)]
    [InlineData('\\', FeatureKind.Throne)]
    [InlineData('#', FeatureKind.Sink)]
    [InlineData('|', FeatureKind.Grave)]
    [InlineData('.', FeatureKind.Other)]
    public void FeatureKinds_FromTheMapSymbol(char ch, FeatureKind kind) => Assert.Equal(kind, FeatureKinds.Of(ch));
}
