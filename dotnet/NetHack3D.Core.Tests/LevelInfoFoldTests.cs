using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class LevelInfoFoldTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"level_info_test_{Guid.NewGuid():N}.cfg");

    public void Dispose()
    {
        if (File.Exists(_path))
            File.Delete(_path);
    }

    [Fact]
    public void A_fresh_install_shows_every_tile()
    {
        var f = new LevelInfoFold(_path);
        Assert.False(f.Folded);
        Assert.False(File.Exists(_path));
    }

    [Fact]
    public void A_toggle_is_saved_and_read_back()
    {
        var f = new LevelInfoFold(_path);
        f.Toggle();
        Assert.True(f.Folded);
        Assert.True(new LevelInfoFold(_path).Folded);
        f.Toggle();
        Assert.False(new LevelInfoFold(_path).Folded);
    }

    [Fact]
    public void An_unreadable_file_shows_every_tile()
    {
        File.WriteAllText(_path, "[level_info]\nfolded=maybe\n");
        Assert.False(new LevelInfoFold(_path).Folded);
    }
}
