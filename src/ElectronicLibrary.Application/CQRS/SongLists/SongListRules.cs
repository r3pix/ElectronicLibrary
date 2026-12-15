using ElectronicLibrary.Application.Exceptions;
using ElectronicLibrary.Application.Interfaces;
using ElectronicLibrary.Application.Models;
using ElectronicLibrary.Domain.Entities;
using ElectronicLibrary.Domain.Enums;
using FluentValidation;
using FluentValidation.Results;

namespace ElectronicLibrary.Application.CQRS.SongLists;

// Who may do what with a list. The owner manages it; admins also manage public lists, since anyone with a Google
// account can publish one. Somebody else's private list is reported as missing, even to an admin.
internal static class SongListRules
{
    public const int NameMaxLength = 200;
    public const string OnlyScoresErrorCode = "OnlyScoresOnLists";

    public static bool IsOwner(this ICurrentUserService user, string ownerId) =>
        user.UserId is not null && user.UserId == ownerId;

    public static bool CanView(this ICurrentUserService user, string ownerId, bool isPublic) =>
        isPublic || user.IsOwner(ownerId);

    public static bool CanManage(this ICurrentUserService user, string ownerId, bool isPublic) =>
        user.IsOwner(ownerId) || (isPublic && user.IsAdmin);

    public static KeyNotFoundException NotFound(Guid id) => new($"Song list '{id}' was not found.");

    public static async Task<SongList> GetManageableAsync(
        this ISongListRepository lists, Guid id, ICurrentUserService user, CancellationToken ct)
    {
        var list = await lists.GetByIdAsync(id, ct);
        if (list is null || !user.CanView(list.OwnerId, list.IsPublic))
            throw NotFound(id);

        return user.CanManage(list.OwnerId, list.IsPublic)
            ? list
            : throw new ForbiddenException("Only the owner can change this list.");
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
            CanManage = user.CanManage(info.OwnerId, info.IsPublic),
            ContainsAsset = info.ContainsAsset
        };
}
