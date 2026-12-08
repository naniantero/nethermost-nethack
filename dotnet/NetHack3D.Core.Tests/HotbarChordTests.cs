using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class HotbarChordTests
{
    [Theory]
    [InlineData(true, false, FaceButton.A, 0)]
    [InlineData(true, false, FaceButton.Y, 3)]
    [InlineData(false, true, FaceButton.A, 4)]
    [InlineData(false, true, FaceButton.X, 6)]
    [InlineData(true, true, FaceButton.B, 9)]
    [InlineData(true, true, FaceButton.Y, 11)]
    public void A_held_trigger_and_a_face_button_pick_a_slot_on_the_page_shown(
        bool lt, bool rt, FaceButton b, int slot)
    {
        Assert.Equal(slot, HotbarChord.Slot(lt, rt, b));
    }

    [Fact]
    public void Without_a_trigger_a_face_button_is_no_chord()
    {
        Assert.Null(HotbarChord.Slot(false, false, FaceButton.A));
    }

    [Theory]
    [InlineData(true, false, 0, 1, 2, 3)]
    [InlineData(false, true, 4, 5, 6, 7)]
    [InlineData(true, true, 8, 9, 10, 11)]
    public void Badges_name_the_face_button_on_each_slot_the_held_triggers_reach(
        bool lt, bool rt, int a, int b, int x, int y)
    {
        var badges = HotbarChord.Badges(lt, rt);
        Assert.Equal(new Dictionary<int, string> { [a] = "A", [b] = "B", [x] = "X", [y] = "Y" }, badges);
        Assert.Empty(HotbarChord.Badges(false, false));
    }
}
