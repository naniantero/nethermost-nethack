using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class HudFocusTests
{
    private static HudLayout Layout(int hotbar = 12) => new(hotbar, 3, new TilePos(40, 10));

    [Fact]
    public void The_focus_ring_offers_the_areas_clockwise_from_the_map()
    {
        Assert.Equal(
            new[] { HudArea.Map, HudArea.Hotbar, HudArea.Minimap },
            HudFocus.Choices(Layout()));
    }

    [Fact]
    public void An_empty_hotbar_is_left_out()
    {
        Assert.Equal(new[] { HudArea.Map, HudArea.Minimap }, HudFocus.Choices(Layout(hotbar: 0)));
    }

    [Fact]
    public void The_focus_starts_on_the_map()
    {
        Assert.Equal(HudArea.Map, new HudFocus().Area);
    }

    [Fact]
    public void In_the_hotbar_left_and_right_pick_the_slot_and_up_and_down_the_tab_stopping_at_the_ends()
    {
        var f = new HudFocus();
        f.Focus(HudArea.Hotbar, Layout());
        Assert.Equal((0, 0), (f.Slot, f.Tab));
        f.Move(-1, 0, Layout());
        f.Move(0, -1, Layout());
        Assert.Equal((0, 0), (f.Slot, f.Tab));
        for (int i = 0; i < 15; i++)
            f.Move(1, 0, Layout());
        f.Move(0, 1, Layout());
        f.Move(0, 1, Layout());
        f.Move(0, 1, Layout());
        Assert.Equal((11, 2), (f.Slot, f.Tab));
    }

    [Fact]
    public void Past_the_last_slot_the_dpad_turns_to_the_next_page_and_back_past_the_first()
    {
        var layout = Layout() with { HotbarPages = 2 };
        var f = new HudFocus();
        f.Focus(HudArea.Hotbar, layout);
        for (int i = 0; i < 12; i++)
            f.Move(1, 0, layout with { HotbarPage = f.Page });
        Assert.Equal((0, 1), (f.Slot, f.Page));
        f.Move(1, 0, layout with { HotbarPage = 1 });
        f.Move(-1, 0, layout with { HotbarPage = 1 });
        f.Move(-1, 0, layout with { HotbarPage = 1 });
        Assert.Equal((11, 0), (f.Slot, f.Page));
        for (int i = 0; i < 30; i++)
            f.Move(1, 0, layout with { HotbarPage = f.Page });
        Assert.Equal((11, 1), (f.Slot, f.Page));
    }

    [Fact]
    public void The_hotbar_focus_takes_the_page_shown_and_a_new_tab_starts_on_its_first_page()
    {
        var layout = Layout() with { HotbarPages = 3, HotbarPage = 2 };
        var f = new HudFocus();
        f.Focus(HudArea.Hotbar, layout);
        Assert.Equal(2, f.Page);
        f.Move(0, 1, layout);
        Assert.Equal(0, f.Page);
    }

    [Fact]
    public void On_the_minimap_a_cursor_starts_on_the_Hero_and_stops_at_the_map_edge()
    {
        var layout = Layout() with { Hero = new TilePos(1, 19) };
        var f = new HudFocus();
        f.Focus(HudArea.Minimap, layout);
        Assert.Equal(new TilePos(1, 19), f.Cursor);
        f.Move(-1, 1, layout);
        f.Move(-1, 1, layout);
        Assert.Equal(new TilePos(0, 20), f.Cursor);
    }

    [Fact]
    public void RB_steps_to_the_next_area_and_LB_back_wrapping_round()
    {
        var layout = Layout();
        var f = new HudFocus();
        var seen = new List<HudArea>();
        foreach (int step in new[] { 1, 1, 1, -1, -1 })
        {
            f.Cycle(step, layout);
            seen.Add(f.Area);
        }
        Assert.Equal(new[] { HudArea.Hotbar, HudArea.Minimap, HudArea.Map, HudArea.Minimap, HudArea.Hotbar }, seen);
    }

    [Fact]
    public void Entering_the_hotbar_starts_on_the_tab_it_shows()
    {
        var f = new HudFocus();
        f.Focus(HudArea.Hotbar, Layout() with { HotbarTab = 2 });
        Assert.Equal(2, f.Tab);
    }

    [Fact]
    public void A_collapsed_minimap_stays_in_the_ring_but_the_D_pad_moves_no_cursor_there()
    {
        var layout = Layout() with { Hero = new TilePos(10, 5), MinimapCollapsed = true };
        Assert.Contains(HudArea.Minimap, HudFocus.Choices(layout));

        var f = new HudFocus();
        f.Focus(HudArea.Minimap, layout);
        f.Move(1, 1, layout);
        Assert.Equal(new TilePos(10, 5), f.Cursor);
    }
}
