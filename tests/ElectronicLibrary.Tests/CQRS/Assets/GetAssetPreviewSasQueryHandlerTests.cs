using ElectronicLibrary.Application.CQRS.Assets.Queries.GetAssetPreviewSas;
using ElectronicLibrary.Application.Interfaces;
using ElectronicLibrary.Domain.Entities;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace ElectronicLibrary.Tests.CQRS.Assets;

public class GetAssetPreviewSasQueryHandlerTests
{
    private readonly IAssetRepository _assets = Substitute.For<IAssetRepository>();
    private readonly IBlobStorageService _blobStorage = Substitute.For<IBlobStorageService>();

    private async Task<string> HandleAsync(Asset? asset)
    {
        var id = asset?.Id ?? Guid.NewGuid();
        _assets.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(asset);
        _blobStorage.GetThumbnailSasAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call => $"https://blob.example/{call.Arg<string>()}?sas");

        var response = await new GetAssetPreviewSasQueryHandler(_assets, _blobStorage)
            .Handle(new GetAssetPreviewSasQuery { Id = id }, CancellationToken.None);
        return response.Result!;
    }

    [Fact]
    public async Task Handle_ReturnsThePreview()
    {
        var url = await HandleAsync(new Asset
        {
            Id = Guid.NewGuid(), ThumbnailBlobName = "thumbnails/gdrive/a", PreviewBlobName = "previews/gdrive/a"
        });

        url.Should().Be("https://blob.example/previews/gdrive/a?sas");
    }

    [Fact]
    public async Task Handle_WithoutPreview_FallsBackToTheThumbnail()
    {
        var url = await HandleAsync(new Asset { Id = Guid.NewGuid(), ThumbnailBlobName = "thumbnails/gdrive/a" });

        url.Should().Be("https://blob.example/thumbnails/gdrive/a?sas");
    }

    [Fact]
    public async Task Handle_WithNoImageAtAll_ThrowsNotFound()
    {
        var act = () => HandleAsync(new Asset { Id = Guid.NewGuid() });

        await act.Should().ThrowAsync<KeyNotFoundException>();
    }

    [Fact]
    public async Task Handle_WhenAssetMissing_ThrowsNotFound()
    {
        var act = () => HandleAsync(null);

        await act.Should().ThrowAsync<KeyNotFoundException>();
    }
}
