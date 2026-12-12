namespace NetHack3D.Core.Testers;

/// <summary>Wizard mode's own commands, kept out of the agent testers' view (they play an ordinary game).</summary>
public static class WizardTraces
{
    /// <summary>NetHack 3.7's WIZMODECMD extended commands (third_party/NetHack/src/cmd.c, extcmdlist).</summary>
    private static readonly HashSet<string> Commands = new(StringComparer.OrdinalIgnoreCase)
    {
        "debugfuzzer", "levelchange", "lightsources", "migratemons", "panic", "polyself", "stats", "timeout",
        "vision", "wizborn", "wizbury", "wizcast", "wizcustom", "wizdetect", "wizdispmacros", "wizfliplevel",
        "wizgenesis", "wizidentify", "wizintrinsic", "wizkill", "wizlevelport", "wizloaddes", "wizloadlua",
        "wizobjprobs", "wizmakemap", "wizmap", "wizmondiff", "wizrumorcheck", "wizseenv", "wizshownhuuid",
        "wizsmell", "wiztelekinesis", "wizthrowranges", "wizwhere", "wizwish", "wmode",
    };

    /// <summary>The row's first word, a leading '#' dropped, is a wizard-mode command.</summary>
    public static bool Hides(string text)
    {
        var first = text.TrimStart().Split((char[]?)null, 2, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
        return Commands.Contains(first.TrimStart('#'));
    }
}
