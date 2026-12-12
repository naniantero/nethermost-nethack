using NetHack3D.Core.Bench;
using Xunit;

namespace NetHack3D.Core.Tests;

public class SoakFaultsTests
{
    [Fact]
    public void A_paniclog_line_signs_with_its_type_and_reason() =>
        Assert.Equal("impossible:dealloc_obj with nobj chain",
            SoakFaults.PanicSignature("3.7.0 20261212 120000 501 D: impossible dealloc_obj with nobj chain"));

    [Fact]
    public void A_reason_with_a_colon_in_it_is_kept_whole() =>
        Assert.Equal("panic:bad level: room #",
            SoakFaults.PanicSignature("3.7.0 20261212 120000 501 D: panic bad level: room 4"));

    [Fact]
    public void A_paniclog_line_without_its_head_is_a_panic() =>
        Assert.Equal("panic:garbled", SoakFaults.PanicSignature("garbled"));

    [Fact]
    public void Program_in_disorder_signs_with_the_line_before_it() =>
        Assert.Equal("impossible:bad trap # at #,#",
            SoakFaults.DisorderSignature(new[] { "You hit it.", "bad trap 3 at 4,5", "Program in disorder!  (Saving and reloading may fix this problem.)" }, 2));

    [Fact]
    public void A_line_that_isnt_the_disorder_signs_nothing() =>
        Assert.Null(SoakFaults.DisorderSignature(new[] { "You hit it." }, 0));

    [Fact]
    public void A_disorder_with_nothing_before_it_signs_with_itself() =>
        Assert.Equal("impossible:Program in disorder!", SoakFaults.DisorderSignature(new[] { "Program in disorder!" }, 0));
}
