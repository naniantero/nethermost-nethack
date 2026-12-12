using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

/// <summary>Agent-tester issue 32 (developer's choice 2b, 2026-12-12): life saving's lines stand out in the log.</summary>
public class ImportantLinesTests
{
    private static bool[] Run(ImportantLines k, params string[] lines) => lines.Select(k.Note).ToArray();

    [Fact]
    public void The_Heros_life_saving_is_important_from_but_wait_to_the_dust()
    {
        var k = new ImportantLines();
        Assert.Equal(new[] { false, true, true, true, true, false, true },
            Run(k, "The quasit stings!", "But wait...", "Your medallion begins to glow!", "You feel much better!",
                "The medallion crumbles to dust!", "The quasit stings!", "You survived that attempt on your life."));
    }

    [Fact]
    public void Choking_vomits_inside_the_run()
    {
        var k = new ImportantLines();
        Assert.All(Run(k, "But wait...", "Your medallion begins to glow!", "You vomit ...", "You feel much better!",
            "The medallion crumbles to dust!"), Assert.True);
    }

    [Fact]
    public void A_monsters_life_saving_is_important_whole()
    {
        var k = new ImportantLines();
        Assert.All(Run(k, "But wait...", "The gnome lord's medallion begins to glow!", "The gnome lord looks much better!",
            "The medallion crumbles to dust!"), Assert.True);
    }

    [Fact]
    public void Much_better_from_a_potion_is_not()
    {
        var k = new ImportantLines();
        Assert.False(k.Note("You feel much better!"));
        Run(k, "Your medallion feels warm!", "You feel much better!", "The medallion crumbles to dust!"); // blind
        Assert.False(k.Note("You feel much better!")); // the next potion's
    }
}
