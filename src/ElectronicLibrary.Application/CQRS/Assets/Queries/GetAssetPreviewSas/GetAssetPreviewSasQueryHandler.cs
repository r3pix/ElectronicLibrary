using ElectronicLibrary.Application.Interfaces;
using ElectronicLibrary.Domain.Models;
using MediatR;

namespace ElectronicLibrary.Application.CQRS.Assets.Queries.GetAssetPreviewSas;

// The large preview is fetched on demand when the user opens it, rather than listed with every asset: one more SAS
// per row would double the signing work of every list load.
public class GetAssetPreviewSasQueryHandler(IAssetRepository assets, IBlobStorageService blobStorage)
    : IRequestHandler<GetAssetPreviewSasQuery, Response<string>>
{
    public async Task<Response<string>> Handle(GetAssetPreviewSasQuery request, CancellationToken ct)
    {
        var entity = await assets.GetByIdAsync(request.Id, ct)
            ?? throw new KeyNotFoundException($"Asset '{request.Id}' was not found.");

        // No preview yet (still processing, or it couldn't be rendered): the thumbnail is the next best thing.
        var blobName = entity.PreviewBlobName ?? entity.ThumbnailBlobName
            ?? throw new KeyNotFoundException($"Asset '{request.Id}' has no preview.");

        return new Response<string>(await blobStorage.GetThumbnailSasAsync(blobName, ct));
    }
}
