using ElectronicLibrary.Application.Models;
using FluentAssertions;
using Xunit;

namespace ElectronicLibrary.Tests.Services;

public class DriveFolderLinkTests
{
    [Theory]
    [InlineData("https://drive.google.com/drive/folders/0B1abcDEF_-123?hl=pl&resourcekey=0-7SJxyz", "0B1abcDEF_-123", "0-7SJxyz")]
    [InlineData("https://drive.google.com/drive/folders/0B1abcDEF_-123?resourcekey=0-7SJxyz&hl=pl", "0B1abcDEF_-123", "0-7SJxyz")]
    [InlineData("https://drive.google.com/drive/u/0/folders/0B1abcDEF_-123", "0B1abcDEF_-123", null)]
    [InlineData("  0B1abcDEF_-123  ", "0B1abcDEF_-123", null)]
    public void TryParse_ReadsIdAndResourceKey(string value, string id, string? resourceKey)
    {
        DriveFolderLink.TryParse(value).Should().Be(new DriveFolderLink(id, resourceKey));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not a link")]
    [InlineData("https://drive.google.com/file/d/abc/view")]
    public void TryParse_RejectsAnythingElse(string? value)
    {
        DriveFolderLink.TryParse(value).Should().BeNull();
    }
}
