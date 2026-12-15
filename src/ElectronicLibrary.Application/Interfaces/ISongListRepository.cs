using ElectronicLibrary.Application.CQRS.SongLists.Commands.ChangeSongListOrder;
using ElectronicLibrary.Application.Models;
using ElectronicLibrary.Domain.Entities;

namespace ElectronicLibrary.Application.Interfaces;

public interface ISongListRepository : IRepository<SongList>
{
    // The user's own lists and everyone's public ones, by name. ContainsAsset is about assetId.
    Task<List<SongListInfo>> GetVisibleAsync(string? userId, Guid? assetId, CancellationToken ct = default);

    Task<SongListInfo?> GetInfoAsync(Guid id, CancellationToken ct = default);

    // In the order the user arranged them.
    Task<List<Asset>> GetAssetsAsync(Guid id, CancellationToken ct = default);

    // A new song goes to the end. Both do nothing when the asset already is, or is not, on the list.
    Task AddItemAsync(Guid id, Guid assetId, CancellationToken ct = default);
    Task RemoveItemAsync(Guid id, Guid assetId, CancellationToken ct = default);

    // Songs that are not in songListOrderItems keep their position.
    Task ChangeSongListOrderAsync(Guid songListId, ChangeSongListOrderItem[] songListOrderItems,
        CancellationToken ct = default);
}
