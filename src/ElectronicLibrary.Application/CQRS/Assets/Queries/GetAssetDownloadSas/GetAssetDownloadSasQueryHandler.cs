using ElectronicLibrary.Application.Interfaces;
using ElectronicLibrary.Application.Models;
using ElectronicLibrary.Domain.Models;
using MediatR;

namespace ElectronicLibrary.Application.CQRS.Assets.Queries.GetAssetDownloadSas;

public class GetAssetDownloadSasQueryHandler(IAssetRepository assets, IBlobStorageService blobStorage)
    : IRequestHandler<GetAssetDownloadSasQuery, Response<string>>
{
    public async Task<Response<string>> Handle(GetAssetDownloadSasQuery request, CancellationToken ct)
    {
        var entity = await assets.GetByIdAsync(request.Id, ct)
            ?? throw new KeyNotFoundException($"Asset '{request.Id}' was not found.");

        // A blob copy wins when there is one. Without it (a Google Drive asset), Drive's own download link is
        // returned: like the SAS, it answers with the file as an attachment.
        if (entity.BlobName is { } blobName)
        {
            var fileName = string.IsNullOrEmpty(entity.Title) ? blobName : entity.Title;
            var url = await blobStorage.GetDownloadSasAsync(blobName, fileName, ct);
            return new Response<string>(url);
        }

        if (entity.ExternalId is { } fileId)
            return new Response<string>(DriveLinks.DownloadUrl(fileId, entity.ExternalUrl));

        throw new KeyNotFoundException($"Asset '{request.Id}' has no file to download.");
    }
}
