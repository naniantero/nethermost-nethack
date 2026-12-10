using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class ItemVerbsAndPromptsTests
{
    private static string[] VerbCodes(InventoryItem it) =>
        ItemVerbs.ForItem(it)
            .Select(e => $"{e.Label}:{Fixtures.Keys(e)}{(e.Pick is not null ? "+" + e.Pick : "")}")
            .ToArray();

    [Fact]
    public void ItemVerbs_ByClassAndSlot()
    {
        Assert.Equal(new[] { "Wear:W+c", "Drop:d+c" }, VerbCodes(Fixtures.Item("c", "[")));
        Assert.Equal(new[] { "Take off:T+c", "Drop:d+c" }, VerbCodes(Fixtures.Item("c", "[", slot: "body")));

        Assert.Equal(new[] { "Unwield:w+-", "Quiver:Q+a", "Throw:t+a", "Drop:d+a" }, VerbCodes(Fixtures.Item("a", ")", slot: "weapon")));
        Assert.Equal(new[] { "One weapon:X", "Quiver:Q+b", "Throw:t+b", "Drop:d+b" }, VerbCodes(Fixtures.Item("b", ")", slot: "offhand")));
        Assert.Equal(new[] { "Swap:x", "Wield:w+b", "Quiver:Q+b", "Throw:t+b", "Drop:d+b" }, VerbCodes(Fixtures.Item("b", ")", slot: "alt_weapon")));
        Assert.Equal(new[] { "Fire:f", "Wield:w+b", "Throw:t+b", "Drop:d+b" }, VerbCodes(Fixtures.Item("b", ")", slot: "quiver")));
        Assert.Equal(new[] { "Wield:w+b", "Quiver:Q+b", "Throw:t+b", "Drop:d+b" }, VerbCodes(Fixtures.Item("b", ")")));

        Assert.Equal(new[] { "Put on:P+g", "Drop:d+g" }, VerbCodes(Fixtures.Item("g", "=")));
        Assert.Equal(new[] { "Remove:R+g", "Drop:d+g" }, VerbCodes(Fixtures.Item("g", "=", slot: "ring_left")));
        Assert.Equal(new[] { "Quaff:q+e", "Throw:t+e", "Drop:d+e" }, VerbCodes(Fixtures.Item("e", "!")));
        Assert.Equal(new[] { "Read:r+f", "Drop:d+f" }, VerbCodes(Fixtures.Item("f", "?")));
        Assert.Equal(new[] { "Eat:e+d", "Drop:d+d" }, VerbCodes(Fixtures.Item("d", "%")));
        Assert.Equal(new[] { "Zap:z+h", "Drop:d+h" }, VerbCodes(Fixtures.Item("h", "/")));
        Assert.Equal(new[] { "Remove:R+i", "Apply:a+i", "Drop:d+i" }, VerbCodes(Fixtures.Item("i", "(", slot: "blindfold")));
        Assert.Equal(new[] { "Apply:a+i", "Drop:d+i" }, VerbCodes(Fixtures.Item("i", "(")));
        Assert.Equal(new[] { "Throw:t+j", "Drop:d+j" }, VerbCodes(Fixtures.Item("j", "*")));
    }

    [Fact]
    public void PromptAnswers_YesNoAndCompassAndEmpty()
    {
        Assert.Null(PromptAnswers.ForPrompt("", ""));

        var yn = PromptAnswers.ForPrompt("Really pray?", "yn\x1bq");
        Assert.NotNull(yn);
        Assert.Equal(new[] { "Yes", "No" }, Fixtures.Labels(yn!.Entries));
        Assert.Equal("Really pray?", yn.Title);
        Assert.Null(yn.Center);

        var longPrompt = PromptAnswers.ForPrompt("Are you sure you want to pray?", "yn#");
        Assert.Equal("?", longPrompt!.Title);
        Assert.Equal(2, longPrompt.Entries.Count);

        var dir = PromptAnswers.ForPrompt("In what direction?", "");
        Assert.NotNull(dir);
        Assert.Equal(new[] { "N", "NE", "E", "SE", "S", "SW", "W", "NW" }, Fixtures.Labels(dir!.Entries));
        Assert.Equal("Self", dir.Center!.Label);
        Assert.Equal(new[] { (int)'.' }, dir.Center.Keys);
    }

    [Fact]
    public void PadDirection_MapsEightWaysAndDeadZone()
    {
        Assert.Equal((0f, 0f), PadDirection.ApplyDeadZone(0.2f, 0.2f));
        Assert.Equal((1f, 0f), PadDirection.ApplyDeadZone(1f, 0f));

        Assert.Equal(0, PadDirection.DirKey(0f, 0f));
        Assert.Equal('l', PadDirection.DirKey(1f, 0f));
        Assert.Equal('h', PadDirection.DirKey(-1f, 0f));
        Assert.Equal('j', PadDirection.DirKey(0f, 1f));
        Assert.Equal('k', PadDirection.DirKey(0f, -1f));
        Assert.Equal('u', PadDirection.DirKey(1f, -1f));
        Assert.Equal('y', PadDirection.DirKey(-1f, -1f));
        Assert.Equal('n', PadDirection.DirKey(1f, 1f));
        Assert.Equal('b', PadDirection.DirKey(-1f, 1f));
    }
}
