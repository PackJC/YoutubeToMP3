using YoutubeToMP3.Core;

namespace YoutubeToMP3.Tests;

public class UpdateTests
{
    [Theory]
    [InlineData("2.0.1", true)]
    [InlineData("v2.1", true)]
    [InlineData("2.0.0.0", false)]
    [InlineData("2.0", false)]
    [InlineData("1.0.0.1", false)]
    [InlineData("nightly", false)]
    [InlineData(null, false)]
    public void Only_a_newer_version_is_an_update(string? tag, bool newer) =>
        Assert.Equal(newer, Updates.Newer(tag, new Version(2, 0, 0, 0)) is not null);
}
