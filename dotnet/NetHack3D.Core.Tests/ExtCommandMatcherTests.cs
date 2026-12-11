using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class ExtCommandMatcherTests
{
    private static readonly ExtCommand[] Commands =
    {
        new("adjust", "adjust inventory letters"),
        new("enhance", "advance or check weapon and spell skills"),
        new("engrave", "engrave writing on the floor"),
        new("force", "force a lock"),
        new("loot", "loot a box on the floor"),
        new("pray", "pray to the gods for help"),
        new("terrain", "view map without monsters or objects obstructing it"),
    };

    private static string[] Names(IEnumerable<ExtCommand> m) => m.Select(c => c.Name).ToArray();

    [Fact]
    public void Names_that_start_with_the_text_come_first_then_names_that_contain_it()
    {
        Assert.Equal(new[] { "enhance", "engrave", "force", "terrain" }, Names(ExtCommandMatcher.Match(Commands, "e")));
        Assert.Equal(new[] { "enhance", "engrave" }, Names(ExtCommandMatcher.Match(Commands, "EN")));
    }

    [Theory]
    [InlineData("e", "en")]        // enhance, engrave share "en"
    [InlineData("enh", "enhance")] // one match: the whole name
    [InlineData("ter", "terrain")]
    [InlineData("zz", "zz")]       // nothing matches: unchanged
    [InlineData("ra", "ra")]       // only matches inside names: unchanged
    public void Tab_completes_to_what_all_names_starting_with_the_text_share(string typed, string completed)
    {
        Assert.Equal(completed, ExtCommandMatcher.Complete(Commands, typed));
    }

    [Fact]
    public void Only_the_ext_cmd_text_question_asks_for_a_hash_command()
    {
        Assert.True(new TextInputRequest("ext_cmd", "#", Commands).IsExtCommand);
        Assert.False(new TextInputRequest("getlin", "What do you want to name this?", Commands).IsExtCommand);
    }
}
