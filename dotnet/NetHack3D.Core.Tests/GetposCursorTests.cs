using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class GetposCursorTests
{
    [Fact]
    public void The_cursor_starts_where_the_Core_put_it()
    {
        var c = new GetposCursor(new TilePos(10, 4));
        Assert.Equal(new TilePos(10, 4), c.At);
    }

    [Fact]
    public void Pointing_moves_the_cursor_but_not_off_the_map()
    {
        var c = new GetposCursor(new TilePos(10, 4));
        c.Point(new TilePos(30, 12));
        Assert.Equal(new TilePos(30, 12), c.At);
        c.Point(new TilePos(80, 3));
        Assert.Equal(new TilePos(30, 12), c.At);
    }

    [Fact]
    public void Stepping_stops_at_the_map_edge()
    {
        var c = new GetposCursor(new TilePos(1, 19));
        c.Step(-1, 1);
        Assert.Equal(new TilePos(0, 20), c.At);
        c.Step(-1, 1);
        Assert.Equal(new TilePos(0, 20), c.At);
    }

    [Fact]
    public void A_newly_published_spot_moves_the_cursor_but_the_same_one_again_does_not()
    {
        var c = new GetposCursor(new TilePos(10, 4));
        c.Point(new TilePos(12, 6));
        c.Sync(new TilePos(10, 4)); // the Core's cursor has not moved: keep the pointed spot
        Assert.Equal(new TilePos(12, 6), c.At);
        c.Sync(new TilePos(40, 2)); // the Core jumped (a '<' key): follow it
        Assert.Equal(new TilePos(40, 2), c.At);
    }

    [Theory]
    [InlineData('.', GetposKey.Confirm)]
    [InlineData(',', GetposKey.Confirm)]
    [InlineData(';', GetposKey.Confirm)]
    [InlineData(':', GetposKey.Confirm)]
    [InlineData('\r', GetposKey.Confirm)]
    [InlineData(27, GetposKey.Cancel)]
    [InlineData('<', GetposKey.ToCore)]
    [InlineData('m', GetposKey.ToCore)]
    [InlineData('l', GetposKey.ToCore)]
    public void A_key_confirms_cancels_or_goes_to_the_Core(int key, GetposKey what)
    {
        Assert.Equal(what, GetposCursor.KeyAction(key));
    }
}
