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
}
