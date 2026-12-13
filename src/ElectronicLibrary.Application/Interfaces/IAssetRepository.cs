using ElectronicLibrary.Domain.Entities;
using ElectronicLibrary.Domain.Enums;

namespace ElectronicLibrary.Application.Interfaces;

public interface IAssetRepository : IRepository<Asset>
{
    Task<Asset?> GetByBlobNameAsync(string blobName, CancellationToken ct = default);
    Task<List<Asset>> GetByTypeAsync(AssetType? type, CancellationToken ct = default);

    // Includes soft-deleted rows, so a file that reappears at the source revives its old row instead of
    // colliding with it on the unique ExternalId index.
    Task<List<Asset>> GetBySourceIncludingDeletedAsync(AssetSource source, CancellationToken ct = default);
}
