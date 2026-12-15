using System.Linq.Expressions;
using ElectronicLibrary.Application.CQRS.SongLists.Commands.ChangeSongListOrder;
using ElectronicLibrary.Application.Interfaces;
using ElectronicLibrary.Application.Models;
using ElectronicLibrary.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ElectronicLibrary.Persistence.Repositories;

public class SongListRepository(ApplicationDbContext context) : Repository<SongList>(context), ISongListRepository
{
    public async Task<List<SongListInfo>> GetVisibleAsync(string? userId, Guid? assetId, CancellationToken ct = default) =>
        await Context.SongLists
            .Where(l => l.IsPublic || l.OwnerId == userId)
            .OrderBy(l => l.Name)
            .Select(ToInfo(assetId))
            .ToListAsync(ct);

    public async Task<SongListInfo?> GetInfoAsync(Guid id, CancellationToken ct = default) =>
        await Context.SongLists.Where(l => l.Id == id).Select(ToInfo(null)).FirstOrDefaultAsync(ct);

    public async Task<List<Asset>> GetAssetsAsync(Guid id, CancellationToken ct = default) =>
        await Context.SongListItems
            .Where(i => i.SongListId == id)
            .OrderBy(i => i.Order)
            .ThenBy(i => i.AddedAt)
            .Select(i => i.Asset)
            .ToListAsync(ct);

    public async Task AddItemAsync(Guid id, Guid assetId, CancellationToken ct = default)
    {
        if (await Context.SongListItems.AnyAsync(i => i.SongListId == id && i.AssetId == assetId, ct))
            return;

        // Counts the hidden songs too (their file is gone from Drive), as they may come back.
        var lastOrder = await Context.SongListItems.IgnoreQueryFilters()
            .Where(i => i.SongListId == id)
            .MaxAsync(i => (int?)i.Order, ct);

        Context.SongListItems.Add(new SongListItem
        {
            SongListId = id,
            AssetId = assetId,
            Order = (lastOrder ?? -1) + 1,
            AddedAt = DateTime.UtcNow
        });
        await Context.SaveChangesAsync(ct);
    }

    public async Task RemoveItemAsync(Guid id, Guid assetId, CancellationToken ct = default)
    {
        var item = await Context.SongListItems
            .FirstOrDefaultAsync(i => i.SongListId == id && i.AssetId == assetId, ct);
        if (item is null)
            return;

        Context.SongListItems.Remove(item);
        await Context.SaveChangesAsync(ct);
    }

    public async Task ChangeSongListOrderAsync(Guid songListId, ChangeSongListOrderItem[] songListOrderItems, CancellationToken ct = default)
    {
        var songListItems = await Context.SongListItems.Where(x => x.SongListId == songListId).ToListAsync(ct);
        for (var i = 0; i < songListOrderItems.Length; i++)
        {
            var changeItem = songListItems.FirstOrDefault(x => x.AssetId == songListOrderItems[i].AssetId);
            changeItem?.Order = i;
        }
        await Context.SaveChangesAsync(ct);
    }

    private Expression<Func<SongList, SongListInfo>> ToInfo(Guid? assetId) =>
        l => new SongListInfo(
            l.Id,
            l.Name,
            l.IsPublic,
            l.OwnerId,
            Context.Users.Where(u => u.Id == l.OwnerId).Select(u => (u.FirstName + " " + u.LastName).Trim())
                .FirstOrDefault() ?? "",
            l.Items.Count(),
            assetId != null && l.Items.Any(i => i.AssetId == assetId));
}
