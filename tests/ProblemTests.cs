using System.IO;
using System.Net;
using System.Net.Http;
using YoutubeToMP3.Core;

namespace YoutubeToMP3.Tests;

public class ProblemTests
{
    [Fact]
    public void Errors_are_explained()
    {
        Assert.Equal("Blocked by YouTube", Problem.From(new HttpRequestException("x", null, HttpStatusCode.Forbidden)).Short);
        Assert.Equal("No connection", Problem.From(new HttpRequestException("x")).Short);
        Assert.Equal("Folder is missing", Problem.From(new DirectoryNotFoundException()).Short);
    }
}
