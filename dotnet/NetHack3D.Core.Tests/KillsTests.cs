using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class KillsTests
{
    private const int Jackal = 17;
    private const int Newt = 30;
    private static readonly TilePos Kill = new(20, 10);

    /// <summary>The Snapshot's monster index per Tile: none, but <paramref name="shown"/>.</summary>
    private static int[] Monsters(params (TilePos Tile, int Mon)[] shown)
    {
        var m = new int[MapConstants.TileCount];
        Array.Fill(m, -1);
        foreach (var (tile, mon) in shown)
            m[tile.Index] = mon;
        return m;
    }

    [Fact]
    public void The_model_on_the_killed_Tile_dies_when_it_is_that_monster_or_the_monster_is_unknown()
    {
        var models = new[] { (new TilePos(21, 10), Jackal), (Kill, Jackal) };
        Assert.Equal(Kill, Kills.DyingModel(Kill, Jackal, models, Monsters()));
        Assert.Equal(Kill, Kills.DyingModel(Kill, Jackal, models, Monsters((Kill, Jackal)))); // even while its Tile still shows it
        var newt = new[] { (Kill, Newt) };
        Assert.Equal(Kill, Kills.DyingModel(Kill, -1, newt, Monsters()));
    }

    [Fact]
    public void Else_the_nearest_model_of_that_monster_that_has_left_its_Tile_dies()
    {
        // The jackal model still stands where it was drawn last; the Core killed it two Tiles on.
        var models = new[] { (Kill, Newt), (new TilePos(18, 10), Jackal), (new TilePos(23, 10), Jackal) };
        Assert.Equal(new TilePos(18, 10), Kills.DyingModel(Kill, Jackal, models, Monsters()));
        Assert.Null(Kills.DyingModel(Kill, Jackal, new[] { (Kill, Newt) }, Monsters()));
    }

    [Fact]
    public void A_model_whose_Tile_still_shows_that_monster_is_alive_and_stays()
    {
        var far = new TilePos(18, 10);
        var models = new[] { (far, Jackal) };
        Assert.Null(Kills.DyingModel(Kill, Jackal, models, Monsters((far, Jackal))));
        Assert.Equal(far, Kills.DyingModel(Kill, Jackal, models, Monsters((far, Newt))));
    }

    [Fact]
    public void A_model_more_than_three_Tiles_away_is_not_taken()
    {
        Assert.Equal(new TilePos(23, 10), Kills.DyingModel(Kill, Jackal, new[] { (new TilePos(23, 10), Jackal) }, Monsters()));
        Assert.Null(Kills.DyingModel(Kill, Jackal, new[] { (new TilePos(24, 10), Jackal) }, Monsters()));
        Assert.Null(Kills.DyingModel(Kill, Jackal, new[] { (new TilePos(23, 12), Jackal) }, Monsters())); // 3.6
    }

    [Fact]
    public void Of_two_models_as_near_the_first_listed_dies()
    {
        var models = new[] { (new TilePos(22, 10), Jackal), (new TilePos(18, 10), Jackal) };
        Assert.Equal(new TilePos(22, 10), Kills.DyingModel(Kill, Jackal, models, Monsters()));
    }
}
