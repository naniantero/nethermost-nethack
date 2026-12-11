namespace NetHack3D.Core;

/// <summary>How urgent a status word is: deadly ones kill soon, bad ones hurt, info ones only tell.</summary>
public enum ConditionKind { Info, Bad, Deadly }

/// <summary>A status word as the HUD shows it: the Core's word, how urgent it is, and what it means and how to fix it.</summary>
public sealed record Condition(string Name, ConditionKind Kind, string Tip);

/// <summary>
/// What the Core's status words mean (hunger, burden, the conditions), which of them a Snapshot shows as icons,
/// and when HP is low. Pure: Vitals draws them.
/// </summary>
public static class Conditions
{
    private const float LowHpShare = 0.30f; // HP at or under this share of its max is low (Vitals pulses the bar)

    /// <summary>Keys are the Core's texts: hunger, burden, conditions.</summary>
    private static readonly Dictionary<string, Condition> Meanings = new[]
    {
        new Condition("Satiated", ConditionKind.Info, "Satiated: eating more can choke you."),
        new Condition("Hungry", ConditionKind.Info, "Hungry: eat something soon."),
        new Condition("Weak", ConditionKind.Bad, "Weak: you are starving. Eat something now."),
        new Condition("Fainting", ConditionKind.Deadly, "Fainting: you are starving. Eat something or pray."),
        new Condition("Fainted", ConditionKind.Deadly, "Fainted: you are starving. Eat something or pray."),
        new Condition("Burdened", ConditionKind.Info, "Burdened: you carry too much and move slower. Drop something."),
        new Condition("Stressed", ConditionKind.Bad, "Stressed: you carry far too much. Drop something."),
        new Condition("Strained", ConditionKind.Bad, "Strained: you carry far too much. Drop something."),
        new Condition("Overtaxed", ConditionKind.Deadly, "Overtaxed: you can barely move. Drop something."),
        new Condition("Overloaded", ConditionKind.Deadly, "Overloaded: you can't move. Drop something."),
        new Condition("Stone", ConditionKind.Deadly, "Stoning: you are turning to stone. Eat a lizard corpse or something acidic, or pray."),
        new Condition("Slime", ConditionKind.Deadly, "Sliming: you are turning into green slime. Burn it off with fire, or pray."),
        new Condition("Strngl", ConditionKind.Deadly, "Strangled: take off the amulet, or pray."),
        new Condition("FoodPois", ConditionKind.Deadly, "Food poisoning: deadly soon. Pray, apply a unicorn horn, or drink healing."),
        new Condition("TermIll", ConditionKind.Deadly, "Terminally ill: deadly soon. Pray, apply a unicorn horn, or drink healing."),
        new Condition("InLava", ConditionKind.Deadly, "In lava: get out now."),
        new Condition("Grab", ConditionKind.Deadly, "Grabbed: it can drown you. Kill it or get away from the water."),
        new Condition("Submrg", ConditionKind.Bad, "Underwater: get out before you drown."),
        new Condition("Conf", ConditionKind.Bad, "Confused: you stumble and some spells and scrolls go wrong. Wait, or apply a unicorn horn."),
        new Condition("Stun", ConditionKind.Bad, "Stunned: you move at random. Wait, or apply a unicorn horn."),
        new Condition("Blind", ConditionKind.Bad, "Blind: you can't see. Wait, take off the blindfold, or apply a unicorn horn."),
        new Condition("Hallu", ConditionKind.Bad, "Hallucinating: what you see is wrong. Wait, or apply a unicorn horn."),
        new Condition("Parlyz", ConditionKind.Bad, "Paralyzed: you can't move."),
        new Condition("Zzz", ConditionKind.Bad, "Asleep: you can't move."),
        new Condition("Out", ConditionKind.Bad, "Unconscious: you can't move."),
        new Condition("Held", ConditionKind.Bad, "Held: a monster holds you. Kill it to get free."),
        new Condition("Trap", ConditionKind.Bad, "Trapped: keep moving to get free."),
        new Condition("Teth", ConditionKind.Bad, "Tethered to a buried ball: keep moving to get free."),
        new Condition("WLegs", ConditionKind.Bad, "Wounded legs: you can't kick or ride. Rest or heal."),
        new Condition("Iron", ConditionKind.Bad, "Iron burns you: let go of the iron."),
        new Condition("Deaf", ConditionKind.Info, "Deaf: you can't hear."),
        new Condition("Lev", ConditionKind.Info, "Levitating: you can't pick things up or go down stairs."),
        new Condition("Fly", ConditionKind.Info, "Flying."),
        new Condition("Ride", ConditionKind.Info, "Riding."),
        new Condition("Slip", ConditionKind.Info, "Slippery fingers: you will drop what you hold."),
        new Condition("Glow", ConditionKind.Info, "Glowing hands: your next hit confuses the monster."),
        new Condition("Icy", ConditionKind.Info, "On ice: you may slip."),
        new Condition("UHold", ConditionKind.Info, "You hold a monster."),
        new Condition("Bare", ConditionKind.Info, "Bare-handed."),
        new Condition("Busy", ConditionKind.Info, "Busy."),
    }.ToDictionary(c => c.Name);

    /// <summary>A status word's meaning; a word the table doesn't know only tells its own name (public for tests).</summary>
    public static Condition Meaning(string name) =>
        Meanings.TryGetValue(name, out var c) ? c : new Condition(name, ConditionKind.Info, name);

    /// <summary>The words the Snapshot shows as icons, in order: hunger, burden, then the conditions; blanks (not hungry, unburdened) left out.</summary>
    public static IReadOnlyList<Condition> Of(Snapshot s) =>
        new[] { StatusLine.Field(s, "hunger"), StatusLine.Field(s, "cap") }
            .Concat(s.Conditions)
            .Where(w => !string.IsNullOrEmpty(w))
            .Select(Meaning)
            .ToList();

    /// <summary>HP above 0 and at or under 30 % of its max.</summary>
    public static bool LowHp(int hp, int max) =>
        max > 0 && hp > 0 && (float)hp / max <= LowHpShare;
}
