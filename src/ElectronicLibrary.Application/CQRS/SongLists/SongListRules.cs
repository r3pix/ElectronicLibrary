using ElectronicLibrary.Application.Exceptions;
using ElectronicLibrary.Application.Interfaces;
using ElectronicLibrary.Application.Models;
using ElectronicLibrary.Domain.Entities;
using ElectronicLibrary.Domain.Enums;
using FluentValidation;
using FluentValidation.Results;

namespace ElectronicLibrary.Application.CQRS.SongLists;

// Who may do what with a list:
// - view: public lists are for everybody, guests included; a private one is only for its owner and is reported as
//   missing to anyone else, even an admin;
// - edit (songs, their order, the name): every account that can view the list, so a public list is shared work;
// - manage (delete it, change its visibility): the owner, and admins on public lists. Both would take a list away from
//   everybody who uses it.
internal static class SongListRules
{
    public const int NameMaxLength = 200;
    public const string OnlyScoresErrorCode = "OnlyScoresOnLists";

    public static bool IsOwner(this ICurrentUserService user, string ownerId) =>
        user.UserId is not null && user.UserId == ownerId;

    public static bool CanView(this ICurrentUserService user, string ownerId, bool isPublic) =>
        isPublic || user.IsOwner(ownerId);

    public static bool CanEdit(this ICurrentUserService user, string ownerId, bool isPublic) =>
        !user.IsGuest && user.CanView(ownerId, isPublic);

    public static bool CanManage(this ICurrentUserService user, string ownerId, bool isPublic) =>
        user.IsOwner(ownerId) || (isPublic && user.IsAdmin);

    public static KeyNotFoundException NotFound(Guid id) => new($"Song list '{id}' was not found.");

    public static async Task<SongList> GetEditableAsync(
        this ISongListRepository lists, Guid id, ICurrentUserService user, CancellationToken ct)
    {
        var list = await lists.GetVisibleAsync(id, user, ct);

        return user.CanEdit(list.OwnerId, list.IsPublic)
            ? list
            : throw new ForbiddenException("Only a signed-in account can change lists.");
    }

    public static async Task<SongList> GetManageableAsync(
        this ISongListRepository lists, Guid id, ICurrentUserService user, CancellationToken ct)
    {
        var list = await lists.GetVisibleAsync(id, user, ct);
        user.EnsureCanManage(list);
        return list;
    }

    public static void EnsureCanManage(this ICurrentUserService user, SongList list)
    {
        if (!user.CanManage(list.OwnerId, list.IsPublic))
            throw new ForbiddenException("Only the owner can delete this list or change its visibility.");
    }

    private static async Task<SongList> GetVisibleAsync(
        this ISongListRepository lists, Guid id, ICurrentUserService user, CancellationToken ct)
    {
        var list = await lists.GetByIdAsync(id, ct);
        return list is not null && user.CanView(list.OwnerId, list.IsPublic) ? list : throw NotFound(id);
    }

    public static async Task EnsureScoreAsync(this IAssetRepository assets, Guid assetId, CancellationToken ct)
    {
        var asset = await assets.GetByIdAsync(assetId, ct)
            ?? throw new KeyNotFoundException($"Asset '{assetId}' was not found.");

        if (asset.Type != AssetType.Score)
        {
            throw new ValidationException([
                new ValidationFailure("AssetId", "Only scores can be put on a list.") { ErrorCode = OnlyScoresErrorCode }
            ]);
        }
    }

    public static SongListModel ToModel(this SongListInfo info, ICurrentUserService user) =>
        new()
        {
            Id = info.Id,
            Name = info.Name,
            IsPublic = info.IsPublic,
            OwnerName = info.OwnerName,
            ItemCount = info.ItemCount,
            IsMine = user.IsOwner(info.OwnerId),
            CanEdit = user.CanEdit(info.OwnerId, info.IsPublic),
            CanManage = user.CanManage(info.OwnerId, info.IsPublic),
            ContainsAsset = info.ContainsAsset
        };
}
