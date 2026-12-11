using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class FavouritesTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"favourites_test_{Guid.NewGuid():N}.cfg");

    public void Dispose()
    {
        if (File.Exists(_path))
            File.Delete(_path);
    }

    private static string[] Show(IEnumerable<Favourite> rows) =>
        rows.Select(r => (r.Item != null ? "item " : "spell ") + r.Letter).ToArray();

    [Fact]
    public void A_starred_item_is_listed_and_kept_after_reload()
    {
        var pack = new[] { Fixtures.Item("a", "!", glyph: 100), Fixtures.Item("b", "!", glyph: 200) };
        var fav = new Favourites(_path);
        fav.SyncPack(pack);
        Assert.False(fav.IsStarred(pack[1]));

        fav.Toggle(pack[1]);

        Assert.True(fav.IsStarred(pack[1]));
        Assert.Equal(new[] { "item b" }, Show(fav.Rows(pack, Array.Empty<SpellEntry>())));
        var again = new Favourites(_path);
        again.SyncPack(pack);
        Assert.Equal(new[] { "item b" }, Show(again.Rows(pack, Array.Empty<SpellEntry>())));
    }

    [Fact]
    public void A_star_goes_when_its_letter_empties_or_holds_another_kind()
    {
        var fav = new Favourites(_path);
        var potion = Fixtures.Item("a", "!", "2 potions of healing", glyph: 100);
        var wand = Fixtures.Item("b", "!", "a wand of striking", glyph: 300);
        fav.SyncPack(new[] { potion, wand });
        fav.Toggle(potion);
        fav.Toggle(wand);

        // One potion drunk: same kind, the star stays. The wand gone; then a dagger at b: no star.
        fav.SyncPack(new[] { Fixtures.Item("a", "!", "a potion of healing", glyph: 100) });
        var dagger = Fixtures.Item("b", "!", "a dagger", glyph: 400);
        var pack = new[] { Fixtures.Item("a", "!", "a potion of healing", glyph: 100), dagger };
        fav.SyncPack(pack);

        Assert.Equal(new[] { "item a" }, Show(fav.Rows(pack, Array.Empty<SpellEntry>())));
        Assert.False(fav.IsStarred(dagger));
        Assert.Equal(new[] { "item a" }, Show(new Favourites(_path).Rows(pack, Array.Empty<SpellEntry>())));
    }

    [Fact]
    public void Another_kind_at_a_starred_letter_drops_the_star_even_without_an_empty_pack_between()
    {
        var fav = new Favourites(_path);
        var potion = Fixtures.Item("a", "!", glyph: 100);
        fav.SyncPack(new[] { potion });
        fav.Toggle(potion);

        var scroll = Fixtures.Item("a", "?", glyph: 500);
        fav.SyncPack(new[] { scroll });
        fav.SyncPack(new[] { potion }); // the same kind coming back later is a new item: no star

        Assert.False(fav.IsStarred(potion));
    }

    [Fact]
    public void Learned_spells_star_themselves_and_an_unstar_sticks()
    {
        var bolt = Fixtures.Spell("a", "force bolt");
        var heal = Fixtures.Spell("b", "healing");
        var fav = new Favourites(_path);
        fav.SyncSpells(new[] { bolt });
        Assert.True(fav.IsStarred(bolt));

        fav.Toggle(bolt);
        fav.SyncSpells(new[] { bolt, heal }); // a second spell learned

        var pack = new[] { Fixtures.Item("c", "!", glyph: 100) };
        fav.SyncPack(pack);
        fav.Toggle(pack[0]);
        Assert.Equal(new[] { "item c", "spell b" }, Show(fav.Rows(pack, new[] { bolt, heal })));

        var again = new Favourites(_path);
        again.SyncSpells(new[] { bolt, heal });
        Assert.False(again.IsStarred(bolt));
        Assert.True(again.IsStarred(heal));
    }

    [Fact]
    public void A_new_game_starts_with_no_stars()
    {
        var bolt = Fixtures.Spell("a", "force bolt");
        var potion = Fixtures.Item("a", "!", glyph: 100);
        var fav = new Favourites(_path);
        fav.SyncPack(new[] { potion });
        fav.Toggle(potion);
        fav.SyncSpells(new[] { bolt });
        fav.Toggle(bolt); // unstarred in the old game

        fav.Clear();

        var again = new Favourites(_path);
        Assert.Empty(again.Rows(new[] { potion }, Array.Empty<SpellEntry>()));
        again.SyncSpells(new[] { bolt }); // learned anew: starred again
        Assert.True(again.IsStarred(bolt));
    }

    [Fact]
    public void The_open_item_is_found_again_only_at_its_letter_with_its_glyph()
    {
        var potion = Fixtures.Item("a", "!", glyph: 100);
        var pack = new[] { Fixtures.Item("a", "!", "3 potions", glyph: 100), Fixtures.Item("b", "!", glyph: 200) };
        Assert.Same(pack[0], Favourites.Holding(pack, potion));
        Assert.Null(Favourites.Holding(new[] { Fixtures.Item("a", "!", glyph: 101) }, potion));
        Assert.Null(Favourites.Holding(Array.Empty<InventoryItem>(), potion));
    }

    private static readonly List<Favourite> Shared = new()
    {
        new Favourite("a", Fixtures.Item("a"), null),
        new Favourite("b", Fixtures.Item("b"), null),
        new Favourite("a", null, Fixtures.Spell("a", "force bolt")),
    };

    [Fact]
    public void A_typed_letter_only_one_row_holds_picks_that_row()
    {
        Assert.Equal(new FavouriteTyped(1, true), Favourites.Typed(Shared, 0, "b"));
        Assert.Null(Favourites.Typed(Shared, 0, "z"));
    }

    [Fact]
    public void A_letter_an_item_and_a_spell_share_moves_the_cursor_through_them_without_picking()
    {
        Assert.Equal(new FavouriteTyped(0, false), Favourites.Typed(Shared, 1, "a")); // off them: the first
        Assert.Equal(new FavouriteTyped(2, false), Favourites.Typed(Shared, 0, "a")); // on one: the next
        Assert.Equal(new FavouriteTyped(0, false), Favourites.Typed(Shared, 2, "a")); // on the last: around
    }
}
