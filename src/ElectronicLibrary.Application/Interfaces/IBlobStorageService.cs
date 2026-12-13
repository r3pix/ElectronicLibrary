using ElectronicLibrary.Application.Models;
using ElectronicLibrary.Domain.Enums;

namespace ElectronicLibrary.Application.Interfaces;

public interface IBlobStorageService
{
    Task<AssetUploadSasModel> GetUploadSasAsync(string fileName, AssetType type, CancellationToken ct = default);
    Task<string> GetDownloadSasAsync(string blobName, string fileName, CancellationToken ct = default);
    Task<string> GetThumbnailSasAsync(string thumbnailBlobName, CancellationToken ct = default);
    Task UploadAsync(string blobName, Stream content, string contentType, CancellationToken ct = default);
    Task DeleteIfExistsAsync(string blobName, CancellationToken ct = default);
    Task<IReadOnlySet<string>> ListBlobNamesAsync(string prefix, CancellationToken ct = default);
}
