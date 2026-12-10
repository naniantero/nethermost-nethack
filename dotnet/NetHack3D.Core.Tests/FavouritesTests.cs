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

    private static InventoryItem Item(string letter, int glyph, string name = "a thing", string cls = "!") =>
        new(letter, cls, glyph, cls, 7, 1, "", "", name);

    private static SpellEntry Spell(string letter, string name) => new(letter, name, 1, "attack", 5, 0, "");

    private static string[] Show(IEnumerable<Favourite> rows) =>
        rows.Select(r => (r.Item != null ? "item " : "spell ") + r.Letter).ToArray();

    [Fact]
    public void A_starred_item_is_listed_and_kept_after_reload()
    {
        var pack = new[] { Item("a", 100), Item("b", 200) };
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
        var potion = Item("a", 100, "2 potions of healing");
        var wand = Item("b", 300, "a wand of striking");
        fav.SyncPack(new[] { potion, wand });
        fav.Toggle(potion);
        fav.Toggle(wand);

        // One potion drunk: same kind, the star stays. The wand gone; then a dagger at b: no star.
        fav.SyncPack(new[] { Item("a", 100, "a potion of healing") });
        var dagger = Item("b", 400, "a dagger");
        var pack = new[] { Item("a", 100, "a potion of healing"), dagger };
        fav.SyncPack(pack);

        Assert.Equal(new[] { "item a" }, Show(fav.Rows(pack, Array.Empty<SpellEntry>())));
        Assert.False(fav.IsStarred(dagger));
        Assert.Equal(new[] { "item a" }, Show(new Favourites(_path).Rows(pack, Array.Empty<SpellEntry>())));
    }

    [Fact]
    public void Another_kind_at_a_starred_letter_drops_the_star_even_without_an_empty_pack_between()
    {
        var fav = new Favourites(_path);
        var potion = Item("a", 100);
        fav.SyncPack(new[] { potion });
        fav.Toggle(potion);

        var scroll = Item("a", 500, cls: "?");
        fav.SyncPack(new[] { scroll });
        fav.SyncPack(new[] { potion }); // the same kind coming back later is a new item: no star

        Assert.False(fav.IsStarred(potion));
    }

    [Fact]
    public void Learned_spells_star_themselves_and_an_unstar_sticks()
    {
        var bolt = Spell("a", "force bolt");
        var heal = Spell("b", "healing");
        var fav = new Favourites(_path);
        fav.SyncSpells(new[] { bolt });
        Assert.True(fav.IsStarred(bolt));

        fav.Toggle(bolt);
        fav.SyncSpells(new[] { bolt, heal }); // a second spell learned

        var pack = new[] { Item("c", 100) };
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
        var bolt = Spell("a", "force bolt");
        var potion = Item("a", 100);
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
}
