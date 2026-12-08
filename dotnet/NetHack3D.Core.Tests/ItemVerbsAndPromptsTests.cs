using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class ItemVerbsAndPromptsTests
{
    private static InventoryItem Item(string letter, string cls, string slot = "", string buc = "", string name = "a thing", long qty = 1) =>
        new(letter, cls, 0, cls, 7, qty, buc, slot, name);

    private static string[] VerbCodes(InventoryItem it) =>
        ItemVerbs.ForItem(it)
            .Select(e => $"{e.Label}:{new string(e.Keys!.Select(k => (char)k).ToArray())}{(e.Pick is not null ? "+" + e.Pick : "")}")
            .ToArray();

    [Fact]
    public void ItemVerbs_ByClassAndSlot()
    {
        Assert.Equal(new[] { "Wear:W+c", "Drop:d+c" }, VerbCodes(Item("c", "[")));
        Assert.Equal(new[] { "Take off:T+c", "Drop:d+c" }, VerbCodes(Item("c", "[", "body")));

        Assert.Equal(new[] { "Unwield:w+-", "Quiver:Q+a", "Throw:t+a", "Drop:d+a" }, VerbCodes(Item("a", ")", "weapon")));
        Assert.Equal(new[] { "One weapon:X", "Quiver:Q+b", "Throw:t+b", "Drop:d+b" }, VerbCodes(Item("b", ")", "offhand")));
        Assert.Equal(new[] { "Swap:x", "Wield:w+b", "Quiver:Q+b", "Throw:t+b", "Drop:d+b" }, VerbCodes(Item("b", ")", "alt_weapon")));
        Assert.Equal(new[] { "Fire:f", "Wield:w+b", "Throw:t+b", "Drop:d+b" }, VerbCodes(Item("b", ")", "quiver")));
        Assert.Equal(new[] { "Wield:w+b", "Quiver:Q+b", "Throw:t+b", "Drop:d+b" }, VerbCodes(Item("b", ")")));

        Assert.Equal(new[] { "Put on:P+g", "Drop:d+g" }, VerbCodes(Item("g", "=")));
        Assert.Equal(new[] { "Remove:R+g", "Drop:d+g" }, VerbCodes(Item("g", "=", "ring_left")));
        Assert.Equal(new[] { "Quaff:q+e", "Throw:t+e", "Drop:d+e" }, VerbCodes(Item("e", "!")));
        Assert.Equal(new[] { "Read:r+f", "Drop:d+f" }, VerbCodes(Item("f", "?")));
        Assert.Equal(new[] { "Eat:e+d", "Drop:d+d" }, VerbCodes(Item("d", "%")));
        Assert.Equal(new[] { "Zap:z+h", "Drop:d+h" }, VerbCodes(Item("h", "/")));
        Assert.Equal(new[] { "Remove:R+i", "Apply:a+i", "Drop:d+i" }, VerbCodes(Item("i", "(", "blindfold")));
        Assert.Equal(new[] { "Apply:a+i", "Drop:d+i" }, VerbCodes(Item("i", "(")));
        Assert.Equal(new[] { "Throw:t+j", "Drop:d+j" }, VerbCodes(Item("j", "*")));
    }

    [Fact]
    public void ItemVerbs_TipFormatting()
    {
        var sword = Item("a", ")", "weapon", "blessed", "a blessed +1 long sword (weapon in hand)");
        Assert.Equal("a blessed +1 long sword (weapon in hand)\nBlessed\nUnwield · Quiver · Throw · Drop", ItemVerbs.Tip(sword));

        var dagger = Item("b", ")", "", "", "a dagger");
        Assert.Equal("a dagger\nBUC unknown\nWield · Quiver · Throw · Drop", ItemVerbs.Tip(dagger));
    }

    [Fact]
    public void PromptAnswers_YesNoAndCompassAndEmpty()
    {
        Assert.Null(PromptAnswers.ForPrompt("", ""));

        var yn = PromptAnswers.ForPrompt("Really pray?", "yn\x1bq");
        Assert.NotNull(yn);
        Assert.Equal(new[] { "Yes", "No" }, yn!.Entries.Select(e => e.Label).ToArray());
        Assert.Equal("Really pray?", yn.Title);
        Assert.Null(yn.Center);

        var longPrompt = PromptAnswers.ForPrompt("Are you sure you want to pray?", "yn#");
        Assert.Equal("?", longPrompt!.Title);
        Assert.Equal(2, longPrompt.Entries.Count);

        var dir = PromptAnswers.ForPrompt("In what direction?", "");
        Assert.NotNull(dir);
        Assert.Equal(new[] { "N", "NE", "E", "SE", "S", "SW", "W", "NW" }, dir!.Entries.Select(e => e.Label).ToArray());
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
