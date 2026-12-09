using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class HubNavTests
{
    [Fact]
    public void The_compass_puts_Items_left_Spells_right_Character_up_and_Map_down()
    {
        Assert.Equal(HubTab.Items, HubNav.At(-1, 0));
        Assert.Equal(HubTab.Spells, HubNav.At(1, 0));
        Assert.Equal(HubTab.Character, HubNav.At(0, -1));
        Assert.Equal(HubTab.Map, HubNav.At(0, 1));
        Assert.Null(HubNav.At(0, 0));
    }

    [Fact]
    public void A_diagonal_counts_as_its_stronger_axis()
    {
        Assert.Equal(HubTab.Items, HubNav.At(-0.9f, 0.4f));
        Assert.Equal(HubTab.Map, HubNav.At(0.3f, 0.8f));
    }

    [Fact]
    public void Tabs_step_clockwise_round_the_compass_and_wrap()
    {
        Assert.Equal(HubTab.Character, HubNav.Step(HubTab.Items, 1));
        Assert.Equal(HubTab.Spells, HubNav.Step(HubTab.Character, 1));
        Assert.Equal(HubTab.Items, HubNav.Step(HubTab.Map, 1));
        Assert.Equal(HubTab.Map, HubNav.Step(HubTab.Items, -1));
    }

    [Fact]
    public void A_view_that_is_not_there_yet_is_stepped_over()
    {
        bool NoSpells(HubTab t) => t != HubTab.Spells;
        Assert.Equal(HubTab.Map, HubNav.Step(HubTab.Character, 1, NoSpells));
        Assert.Equal(HubTab.Character, HubNav.Step(HubTab.Map, -1, NoSpells));
    }
}
