using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class ConditionsTests
{
    [Theory]
    [InlineData("Satiated", ConditionKind.Info, "Satiated: eating more can choke you.")]
    [InlineData("Hungry", ConditionKind.Info, "Hungry: eat something soon.")]
    [InlineData("Weak", ConditionKind.Bad, "Weak: you are starving. Eat something now.")]
    [InlineData("Fainting", ConditionKind.Deadly, "Fainting: you are starving. Eat something or pray.")]
    [InlineData("Fainted", ConditionKind.Deadly, "Fainted: you are starving. Eat something or pray.")]
    [InlineData("Burdened", ConditionKind.Info, "Burdened: you carry too much and move slower. Drop something.")]
    [InlineData("Stressed", ConditionKind.Bad, "Stressed: you carry far too much. Drop something.")]
    [InlineData("Strained", ConditionKind.Bad, "Strained: you carry far too much. Drop something.")]
    [InlineData("Overtaxed", ConditionKind.Deadly, "Overtaxed: you can barely move. Drop something.")]
    [InlineData("Overloaded", ConditionKind.Deadly, "Overloaded: you can't move. Drop something.")]
    [InlineData("Stone", ConditionKind.Deadly, "Stoning: you are turning to stone. Eat a lizard corpse or something acidic, or pray.")]
    [InlineData("Slime", ConditionKind.Deadly, "Sliming: you are turning into green slime. Burn it off with fire, or pray.")]
    [InlineData("Strngl", ConditionKind.Deadly, "Strangled: take off the amulet, or pray.")]
    [InlineData("FoodPois", ConditionKind.Deadly, "Food poisoning: deadly soon. Pray, apply a unicorn horn, or drink healing.")]
    [InlineData("TermIll", ConditionKind.Deadly, "Terminally ill: deadly soon. Pray, apply a unicorn horn, or drink healing.")]
    [InlineData("InLava", ConditionKind.Deadly, "In lava: get out now.")]
    [InlineData("Grab", ConditionKind.Deadly, "Grabbed: it can drown you. Kill it or get away from the water.")]
    [InlineData("Submrg", ConditionKind.Bad, "Underwater: get out before you drown.")]
    [InlineData("Conf", ConditionKind.Bad, "Confused: you stumble and some spells and scrolls go wrong. Wait, or apply a unicorn horn.")]
    [InlineData("Stun", ConditionKind.Bad, "Stunned: you move at random. Wait, or apply a unicorn horn.")]
    [InlineData("Blind", ConditionKind.Bad, "Blind: you can't see. Wait, take off the blindfold, or apply a unicorn horn.")]
    [InlineData("Hallu", ConditionKind.Bad, "Hallucinating: what you see is wrong. Wait, or apply a unicorn horn.")]
    [InlineData("Parlyz", ConditionKind.Bad, "Paralyzed: you can't move.")]
    [InlineData("Zzz", ConditionKind.Bad, "Asleep: you can't move.")]
    [InlineData("Out", ConditionKind.Bad, "Unconscious: you can't move.")]
    [InlineData("Held", ConditionKind.Bad, "Held: a monster holds you. Kill it to get free.")]
    [InlineData("Trap", ConditionKind.Bad, "Trapped: keep moving to get free.")]
    [InlineData("Teth", ConditionKind.Bad, "Tethered to a buried ball: keep moving to get free.")]
    [InlineData("WLegs", ConditionKind.Bad, "Wounded legs: you can't kick or ride. Rest or heal.")]
    [InlineData("Iron", ConditionKind.Bad, "Iron burns you: let go of the iron.")]
    [InlineData("Deaf", ConditionKind.Info, "Deaf: you can't hear.")]
    [InlineData("Lev", ConditionKind.Info, "Levitating: you can't pick things up or go down stairs.")]
    [InlineData("Fly", ConditionKind.Info, "Flying.")]
    [InlineData("Ride", ConditionKind.Info, "Riding.")]
    [InlineData("Slip", ConditionKind.Info, "Slippery fingers: you will drop what you hold.")]
    [InlineData("Glow", ConditionKind.Info, "Glowing hands: your next hit confuses the monster.")]
    [InlineData("Icy", ConditionKind.Info, "On ice: you may slip.")]
    [InlineData("UHold", ConditionKind.Info, "You hold a monster.")]
    [InlineData("Bare", ConditionKind.Info, "Bare-handed.")]
    [InlineData("Busy", ConditionKind.Info, "Busy.")]
    public void Each_status_word_has_its_urgency_and_tip(string name, ConditionKind kind, string tip)
    {
        Assert.Equal(new Condition(name, kind, tip), Conditions.Meaning(name));
    }

    [Fact]
    public void An_unknown_word_only_tells_its_own_name()
    {
        Assert.Equal(new Condition("Wobbly", ConditionKind.Info, "Wobbly"), Conditions.Meaning("Wobbly"));
    }

    [Fact]
    public void The_icons_are_hunger_then_burden_then_the_conditions_without_the_blanks()
    {
        var s = new Snapshot
        {
            Status = new Dictionary<string, string> { ["hunger"] = "Hungry", ["cap"] = "Burdened" },
            Conditions = new[] { "Blind", "Stun" },
        };
        Assert.Equal(new[] { "Hungry", "Burdened", "Blind", "Stun" }, Conditions.Of(s).Select(c => c.Name));
        var calm = new Snapshot { Status = new Dictionary<string, string> { ["hunger"] = "", ["cap"] = "" } };
        Assert.Empty(Conditions.Of(calm));
        var noFields = new Snapshot { Conditions = new[] { "Conf" } };
        Assert.Equal(new[] { Conditions.Meaning("Conf") }, Conditions.Of(noFields));
    }

    [Theory]
    [InlineData(3, 10, true)]
    [InlineData(1, 10, true)]
    [InlineData(4, 10, false)]
    [InlineData(0, 10, false)] // dead: no pulse
    [InlineData(5, 0, false)] // no max yet
    [InlineData(12, 10, false)]
    public void HP_at_or_under_30_percent_of_its_max_is_low(int hp, int max, bool low)
    {
        Assert.Equal(low, Conditions.LowHp(hp, max));
    }
}
