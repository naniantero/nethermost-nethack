using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class MapConstantsTests
{
    private static byte[] BlankStone()
    {
        var t = new byte[MapConstants.TileCount];
        Array.Fill(t, (byte)TerrainKind.Stone);
        return t;
    }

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
        t[5 * MapConstants.Cols + 5] = (byte)TerrainKind.Wall;
        t[5 * MapConstants.Cols + 6] = (byte)TerrainKind.DoorClosed;
        t[5 * MapConstants.Cols + 7] = (byte)TerrainKind.Floor;

        Assert.True(MapConstants.IsWall(t, 5, 5));
        Assert.True(MapConstants.IsWall(t, 6, 5));
        Assert.False(MapConstants.IsWall(t, 7, 5));
        Assert.False(MapConstants.IsWall(t, 4, 5));
    }

    [Fact]
    public void IsFrontWall_TrueSouthOfOpenGround()
    {
        var t = BlankStone();
        t[4 * MapConstants.Cols + 10] = (byte)TerrainKind.Floor;
        t[5 * MapConstants.Cols + 10] = (byte)TerrainKind.Wall;
        t[3 * MapConstants.Cols + 10] = (byte)TerrainKind.Wall;

        Assert.True(MapConstants.IsFrontWall(t, 10, 5));
        Assert.False(MapConstants.IsFrontWall(t, 10, 3));
    }
}
