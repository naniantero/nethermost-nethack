using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class HotbarTests
{
    private static InventoryItem Item(string letter, string cls, string name = "a thing", long qty = 1, string slot = "") =>
        new(letter, cls, 0, cls, 7, qty, "", slot, name);

    private static string Show(CommandEntry? slot)
    {
        if (slot is null) return "";
        string keys = slot.Keys is null ? "" : new string(slot.Keys.Select(k => (char)k).ToArray());
        return $"{slot.Label}:{keys}{(!string.IsNullOrEmpty(slot.Pick) ? "+" + slot.Pick : "")}";
    }

    private static Snapshot Pack() => new()
    {
        Invent = new[]
        {
            Item("a", ")", "a long sword", 1, "weapon"),
            Item("b", "[", "a ring mail", 1, "body"),
            Item("c", "!", "2 potions of healing", 2),
            Item("d", "%", "3 food rations", 3),
            Item("e", "?", "a scroll labeled FOO"),
            Item("f", "/", "a wand of striking"),
            Item("g", "=", "a ruby ring (on left hand)", 1, "ring_left"),
            Item("h", "(", "a bag"),
            Item("i", "!", "a murky potion"),
            Item("$", "$", "12 gold pieces", 12),
        },
    };

    [Fact]
    public void HotbarSlots_CommonItemsSpellsPinsPages()
    {
        var empty = new Dictionary<int, string>();
        var common = HotbarSlots.Build(new Snapshot(), "common", HotbarSlots.DefaultCommon, empty, 0);
        Assert.Equal(12, common.Length);
        Assert.Equal(
            new[]
            {
                "Search:s",
                $"Pray:{(char)TileCommands.Meta('p')}",
                $"Kick:{(char)4}",
                $"Force:{(char)TileCommands.Meta('f')}",
                $"Loot:{(char)TileCommands.Meta('l')}",
                $"Enhance:{(char)TileCommands.Meta('e')}",
                "Look here::",
                "Pick up:,",
                "Rest:20s",
                "Travel:_",
                "",
                "",
            },
            common.Select(Show).ToArray());

        var items = HotbarSlots.Build(Pack(), "items", Array.Empty<string>(), empty, 0);
        Assert.Equal(
            new[] { "Eat:e+d", "Read:r+e", "Quaff:q+c", "Quaff:q+i", "Remove:R+g", "Zap:z+f", "Apply:a+h", "", "", "", "", "" },
            items.Select(Show).ToArray());
        Assert.Equal(2, items[2]!.Item!.Quantity);

        var sp = new Snapshot
        {
            Spells = new[]
            {
                new SpellEntry("a", "force bolt", 1, "attack", 5, 3, "100%"),
                new SpellEntry("b", "healing", 1, "healing", 5, 12, "100%"),
            },
        };
        var spells = HotbarSlots.Build(sp, "spells", Array.Empty<string>(), empty, 0);
        Assert.Equal(new[] { "force bolt:Z+a", "healing:Z+b", "" }, spells.Take(3).Select(Show).ToArray());
        Assert.Equal("healing", spells[1]!.Spell!.School);

        var pinned = HotbarSlots.Build(Pack(), "items", Array.Empty<string>(), new Dictionary<int, string> { [2] = "h", [4] = "a" }, 0);
        Assert.Equal(
            new[] { "Eat:e+d", "Read:r+e", "Apply:a+h", "Quaff:q+c", "Unwield:w+-", "Quaff:q+i", "Remove:R+g", "Zap:z+f", "", "", "", "" },
            pinned.Select(Show).ToArray());
        Assert.True(pinned[2]!.Pinned);
        Assert.False(pinned[0]!.Pinned);

        var gone = HotbarSlots.Build(Pack(), "items", Array.Empty<string>(), new Dictionary<int, string> { [1] = "z" }, 0);
        Assert.True(gone[1]!.Faded);
        Assert.True(gone[1]!.Pinned);
        Assert.Empty(gone[1]!.Keys!);
        Assert.Equal("Read:r+e", Show(gone[2]));

        var spin = HotbarSlots.Build(sp, "spells", Array.Empty<string>(), new Dictionary<int, string> { [3] = "b" }, 0);
        Assert.Equal(new[] { "force bolt:Z+a", "", "", "healing:Z+b" }, spin.Take(4).Select(Show).ToArray());

        var big = new Snapshot
        {
            Invent = Enumerable.Range(0, 15).Select(i => Item(((char)(97 + i)).ToString(), "!", $"potion {i}")).ToArray(),
        };
        Assert.Equal(2, HotbarSlots.Pages(big, "items", Array.Empty<string>(), empty));
        Assert.Equal(1, HotbarSlots.Pages(Pack(), "items", Array.Empty<string>(), empty));
        Assert.Equal(
            new[] { "Quaff:q+m", "Quaff:q+n", "Quaff:q+o", "" },
            HotbarSlots.Build(big, "items", Array.Empty<string>(), empty, 1).Take(4).Select(Show).ToArray());
    }

    [Fact]
    public void HotbarStore_RoundTripCommonAndPins()
    {
        string path = Path.Combine(Path.GetTempPath(), $"hotbar_test_{Guid.NewGuid():N}.cfg");
        try
        {
            var st = new HotbarStore(path);
            Assert.Equal(HotbarSlots.DefaultCommon, st.Common());
            Assert.Empty(st.Pins("Agnes", "items"));

            st.SetPin("Agnes", "items", 3, "h");
            st.SetPin("Agnes", "spells", 0, "b");
            st.SetPin("Bert", "items", 1, "c");
            st.SetCommon(10, "Cast");
            st.SetPin("Agnes", "items", 5, "h"); // moves existing pin

            var again = new HotbarStore(path);
            Assert.Equal(new Dictionary<int, string> { [5] = "h" }, again.Pins("Agnes", "items"));
            Assert.Equal(new Dictionary<int, string> { [0] = "b" }, again.Pins("Agnes", "spells"));
            Assert.Equal(new Dictionary<int, string> { [1] = "c" }, again.Pins("Bert", "items"));
            Assert.Equal(11, again.Common().Count);
            Assert.Equal("Cast", again.Common()[10]);

            again.Unpin("Agnes", "items", 5);
            Assert.Empty(new HotbarStore(path).Pins("Agnes", "items"));
        }
        finally
        {
            if (File.Exists(path))
                File.Delete(path);
        }
    }

    [Fact]
    public void HotbarStore_MovePinGoesToFreeSlotOrSwaps()
    {
        string path = Path.Combine(Path.GetTempPath(), $"hotbar_test_{Guid.NewGuid():N}.cfg");
        try
        {
            var st = new HotbarStore(path);
            st.SetPin("Agnes", "items", 0, "a");
            st.SetPin("Agnes", "items", 2, "d");

            st.MovePin("Agnes", "items", 0, 4); // to a free slot
            Assert.Equal(new Dictionary<int, string> { [4] = "a", [2] = "d" }, st.Pins("Agnes", "items"));

            st.MovePin("Agnes", "items", 4, 2); // onto another pin: they swap
            Assert.Equal(new Dictionary<int, string> { [2] = "a", [4] = "d" }, new HotbarStore(path).Pins("Agnes", "items"));
        }
        finally
        {
            if (File.Exists(path))
                File.Delete(path);
        }
    }

    [Fact]
    public void HotbarStore_MoveCommonSwapsCommands()
    {
        string path = Path.Combine(Path.GetTempPath(), $"hotbar_test_{Guid.NewGuid():N}.cfg");
        try
        {
            var st = new HotbarStore(path);
            st.MoveCommon(0, 2); // Search <-> Kick
            var c = new HotbarStore(path).Common();
            Assert.Equal(new[] { "Kick", "Pray", "Search" }, c.Take(3).ToArray());

            st.MoveCommon(1, 11); // past the end: Pray goes there, slot 1 empties
            c = new HotbarStore(path).Common();
            Assert.Equal("", c[1]);
            Assert.Equal("Pray", c[11]);
        }
        finally
        {
            if (File.Exists(path))
                File.Delete(path);
        }
    }
}
