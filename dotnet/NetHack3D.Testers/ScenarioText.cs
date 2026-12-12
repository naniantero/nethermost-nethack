using NetHack3D.Core.Testers;

namespace NetHack3D.Testers;

/// <summary>A scenario told the way a player would hear it: where you are and what you set out to do. Never the seed or the kit.</summary>
public static class ScenarioText
{
    private static readonly string[] Words = { "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten" };

    private static string Count(int n) => n >= 0 && n < Words.Length ? Words[n] : n.ToString();

    public static string For(TesterScenario s)
    {
        string where = s.Branch switch
        {
            "Dungeons of Doom" when s.Depth == 1 => "You're starting a new game on the dungeon's first level.",
            "Dungeons of Doom" => $"You've just arrived on level {s.Depth} of the dungeon.",
            "Sokoban" => "You've just climbed into Sokoban, a branch of the dungeon full of boulder puzzles.",
            _ => $"You've just arrived on level {s.Depth} of the dungeon, in the {s.Branch}.",
        };
        string kit = s.Kit.Count > 0 ? " You've brought a few things along: check what you carry." : "";
        string goal = s.Goal.Descend is int n
            ? $" Get {Count(n)} level{(n == 1 ? "" : "s")} deeper and stay alive."
            : " Explore and stay alive. The session ends on its own after a while.";
        return where + kit + goal;
    }
}
