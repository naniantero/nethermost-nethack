using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class LevelMemoryTests
{
    private const int At = 5 * MapConstants.Cols + 10;

    private static Snapshot With(int index, TerrainKind kind, int depth = 1, TilePos hero = default, int dnum = 0)
    {
        var s = Fixtures.Map(TerrainKind.None, hero: hero, depth: depth, dnum: dnum);
        s.Terrain[index] = (byte)kind;
        return s;
    }

    [Fact]
    public void Merge_keeps_what_is_known_under_none_takes_new_terrain_and_leaves_the_never_seen_none()
    {
        var known = new byte[MapConstants.TileCount];
        var terrain = new byte[MapConstants.TileCount];
        known[5] = (byte)TerrainKind.Corridor;
        Assert.Equal((byte)TerrainKind.Corridor, LevelMemory.Merge(known, terrain)[5]);
        terrain[5] = (byte)TerrainKind.Doorway;
        Assert.Equal((byte)TerrainKind.Doorway, LevelMemory.Merge(known, terrain)[5]);
        Assert.Equal((byte)TerrainKind.None, LevelMemory.Merge(known, terrain)[6]);
        Assert.Equal(terrain, LevelMemory.Merge(new byte[3], terrain)); // another size: the new terrain alone
    }

    [Fact]
    public void A_Level_remembers_its_terrain_forgets_it_on_another_and_has_it_again_on_coming_back()
    {
        var m = new LevelMemory();
        Assert.True(m.Note(With(At, TerrainKind.Corridor)));
        Assert.False(m.Note(With(At, TerrainKind.None)));
        Assert.Equal((byte)TerrainKind.Corridor, m.Known[At]);
        Assert.True(m.Note(With(At, TerrainKind.None, depth: 2)));
        Assert.Equal((byte)TerrainKind.None, m.Known[At]);
        Assert.True(m.Note(With(At, TerrainKind.None, depth: 1)));
        Assert.Equal((byte)TerrainKind.Corridor, m.Known[At]);
        Assert.True(m.Note(With(At, TerrainKind.None, depth: 1, dnum: 2))); // same depth, another dungeon
        Assert.Equal((byte)TerrainKind.None, m.Known[At]);
    }

    [Fact]
    public void Clear_forgets_every_Level()
    {
        var m = new LevelMemory();
        m.Note(With(At, TerrainKind.Corridor));
        m.Clear();
        Assert.True(m.Note(With(At, TerrainKind.None)));
        Assert.Equal((byte)TerrainKind.None, m.Known[At]);
    }

    [Fact]
    public void Stone_under_the_Hero_is_unknown_not_rock()
    {
        var m = new LevelMemory();
        var hero = new TilePos(10, 5);
        m.Note(With(At, TerrainKind.Stone, hero: hero));
        Assert.Equal((byte)TerrainKind.None, m.Known[At]);
        m.Note(With(At, TerrainKind.Stone, hero: new TilePos(11, 5)));
        Assert.Equal((byte)TerrainKind.Stone, m.Known[At]);
    }

    [Fact]
    public void A_feature_keeps_its_kind_from_when_its_terrain_last_showed_an_altar_until_known()
    {
        var m = new LevelMemory();
        var s = With(At, TerrainKind.Feature);
        Assert.Equal(FeatureKind.Altar, m.FeatureAt(At)); // not seen yet
        s.Chars[At] = '{';
        s.GClass[At] = (byte)GlyphClass.Terrain;
        m.Note(s);
        Assert.Equal(FeatureKind.Fountain, m.FeatureAt(At));
        var covered = With(At, TerrainKind.Feature);
        covered.Chars[At] = ')';
        covered.GClass[At] = (byte)GlyphClass.Object; // a dagger dropped in it
        m.Note(covered);
        Assert.Equal(FeatureKind.Fountain, m.FeatureAt(At));
        m.Note(With(At, TerrainKind.None, depth: 2));
        Assert.Equal(FeatureKind.Altar, m.FeatureAt(At)); // another Level: its own features
        m.Note(With(At, TerrainKind.None, depth: 1));
        Assert.Equal(FeatureKind.Fountain, m.FeatureAt(At)); // back: remembered
    }

    [Fact]
    public void A_trap_is_kept_under_a_creature_forgotten_when_its_Tile_shows_other_terrain_and_kept_per_Level()
    {
        const int plate = 4032;
        var m = new LevelMemory();
        var s = With(At, TerrainKind.Floor);
        s.Chars[At] = TerrainShapes.TrapChar;
        s.GClass[At] = (byte)GlyphClass.Terrain;
        s.Glyphs[At] = plate;
        m.Note(s);
        Assert.Equal(plate, m.Traps[At]);
        var covered = With(At, TerrainKind.Floor);
        covered.Chars[At] = 'd';
        covered.GClass[At] = (byte)GlyphClass.Monster; // a jackal stands on it
        m.Note(covered);
        Assert.Equal(plate, m.Traps[At]);
        m.Note(With(At, TerrainKind.None, depth: 2));
        Assert.Empty(m.Traps); // another Level: its own traps
        m.Note(covered);
        Assert.Equal(plate, m.Traps[At]); // back, the jackal still on it: remembered
        var gone = With(At, TerrainKind.Floor);
        gone.Chars[At] = '.';
        gone.GClass[At] = (byte)GlyphClass.Terrain; // disarmed: plain floor shows
        m.Note(gone);
        Assert.False(m.Traps.ContainsKey(At));
    }
}
