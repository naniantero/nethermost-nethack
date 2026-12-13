using System.Text.Json.Nodes;
using NetHack3D.Core.Testers;
using Xunit;

namespace NetHack3D.Testers.Tests;

public class PersonasTests
{
    private static JsonObject Args(string json) => JsonNode.Parse(json)!.AsObject();

    [Fact]
    public void Allows_PadRefusesKeys()
    {
        var refusal = Personas.Allows("pad", "press", Args("""{"key":"s"}"""));
        Assert.NotNull(refusal);
        Assert.Contains("controller", refusal);
    }

    [Fact]
    public void Allows_PadTakesButtonsAndStick()
    {
        Assert.Null(Personas.Allows("pad", "press", Args("""{"pad":"A"}""")));
        Assert.Null(Personas.Allows("pad", "press", Args("""{"stick":"NE"}""")));
        Assert.Null(Personas.Allows("pad", "press", Args("""{"pad":"RT","stick":"E","hold":1}"""))); // RT held while the stick runs
        Assert.NotNull(Personas.Allows("pad", "tap", Args("""{"id":3}""")));
        Assert.NotNull(Personas.Allows("pad", "type", Args("""{"text":"x"}""")));
    }

    [Fact]
    public void Allows_KeysTakesKeysMouseAndTyping()
    {
        Assert.Null(Personas.Allows("keys", "press", Args("""{"key":"s"}""")));
        Assert.Null(Personas.Allows("keys", "tap", Args("""{"id":3}""")));
        Assert.Null(Personas.Allows("keys", "type", Args("""{"text":"Elbereth"}""")));
        Assert.Contains("keyboard", Personas.Allows("keys", "press", Args("""{"pad":"A"}""")));
        Assert.Null(Personas.Allows("keys", "tap_tile", Args("""{"dx":1,"dy":0}"""))); // the mouse clicks the ground too
    }

    [Fact]
    public void Allows_TouchTypeOnlyInTextPrompt()
    {
        Assert.NotNull(Personas.Allows("touch", "type", Args("""{"text":"x"}"""), "[vitals] \"HP 9/16\""));
        Assert.Null(Personas.Allows("touch", "type", Args("""{"text":"x"}"""), "[text prompt \"Call it what?\"] #1 \"OK\""));
        Assert.Null(Personas.Allows("touch", "tap", Args("""{"id":3}""")));
        Assert.Null(Personas.Allows("touch", "tap_tile", Args("""{"dx":1,"dy":0}""")));
        Assert.Contains("phone", Personas.Allows("touch", "press", Args("""{"key":"s"}""")));
    }

    [Theory]
    [InlineData("pad", """{"pad":"A","key":"s"}""")]
    [InlineData("keys", """{"key":"s","pad":"A"}""")]
    [InlineData("keys", """{"key":"s","stick":"N"}""")]
    public void Allows_PressTakesAKeyAlone(string input, string args) =>
        Assert.Equal(AgentKeys.OnePress, Personas.Allows(input, "press", Args(args)));

    [Theory]
    [InlineData("pad")]
    [InlineData("keys")]
    [InlineData("touch")]
    public void Allows_ZoomOnEveryDevice(string input) // each zooms its own way: right stick, wheel, pinch
    {
        Assert.Null(Personas.Allows(input, "press", Args("""{"zoom":"out"}""")));
        Assert.Null(Personas.Allows(input, "press", Args("""{"zoom":"in"}""")));
    }

    [Theory]
    [InlineData("pad")]
    [InlineData("keys")]
    [InlineData("touch")]
    public void Allows_ReadingIsNotInput(string input)
    {
        Assert.Null(Personas.Allows(input, "screen", new JsonObject()));
        Assert.Null(Personas.Allows(input, "look", new JsonObject()));
    }

    [Fact]
    public void Load_ReadsFrontMatterAndBrief()
    {
        var dir = Directory.CreateTempSubdirectory("personas").FullName;
        File.WriteAllText(Path.Combine(dir, "newcomer-pad.md"), "---\ndevice: deck\ninput: pad\n---\nYou play on a Steam Deck.\n");
        var p = Personas.Load(dir)["newcomer-pad"];
        Assert.Equal(new Persona("newcomer-pad", "deck", "pad", "You play on a Steam Deck."), p);
    }
}
