using System.Linq;
using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class StatusLineTests
{
    private static Snapshot With(params (string Key, string Value)[] fields) =>
        new() { Status = fields.ToDictionary(f => f.Key, f => f.Value) };

    [Theory]
    [InlineData("Dlvl:6", "Dlvl 6")]
    [InlineData("Home 1", "Home 1")]
    public void TheLevelReadsAsTheStatusLineNamesIt(string field, string expected) =>
        Assert.Equal(expected, StatusLine.Level(With(("leveldesc", field))));

    [Fact]
    public void WithoutALevelField_TheLevelIsTheDepth()
    {
        Assert.Equal("Dlvl 3", StatusLine.Level(new Snapshot { Depth = 3 }));
        Assert.Equal("3", StatusLine.LevelFigure(new Snapshot { Depth = 3 }));
    }

    [Theory]
    [InlineData("Dlvl:6", "6")]
    [InlineData("Home 1", "Home 1")]
    public void TheLevelFigure_DropsOnlyTheDlvlPrefix(string field, string expected) =>
        Assert.Equal(expected, StatusLine.LevelFigure(With(("leveldesc", field))));

    [Theory]
    [InlineData("AC:-3", "-3")]
    [InlineData("$:40", "40")]
    [InlineData("T:1234", "1234")]
    [InlineData("Neutral", "Neutral")]
    [InlineData("", "")]
    public void A_status_fields_value_is_what_follows_its_prefix(string field, string expected) =>
        Assert.Equal(expected, StatusLine.Field(With(("ac", field)), "ac"));

    [Fact]
    public void Field_of_a_missing_key_is_empty() =>
        Assert.Equal("", StatusLine.Field(With(("ac", "AC:-3")), "gold"));

    [Theory]
    [InlineData("12", 12)]
    [InlineData("HP:9", 9)]
    [InlineData("(16)", 16)]
    [InlineData("-3", -3)]
    [InlineData("", 0)]
    [InlineData("none", 0)]
    public void Number_is_the_first_number_in_the_field(string field, int expected) =>
        Assert.Equal(expected, StatusLine.Number(With(("ac", field)), "ac"));

    [Fact]
    public void Number_of_a_missing_field_is_zero() =>
        Assert.Equal(0, StatusLine.Number(With(), "ac"));

    [Fact]
    public void Pw_is_the_ene_field() =>
        Assert.Equal(7, StatusLine.Pw(With(("ene", "7"), ("enemax", "12"))));

    [Fact]
    public void Pw_without_a_status_is_zero() =>
        Assert.Equal(0, StatusLine.Pw(new Snapshot()));

    [Fact]
    public void Turn_is_the_time_field() =>
        Assert.Equal(1234, StatusLine.Turn(With(("time", "T:1234"))));

    [Fact]
    public void Turn_without_a_time_field_is_zero() =>
        Assert.Equal(0, StatusLine.Turn(new Snapshot()));
}
