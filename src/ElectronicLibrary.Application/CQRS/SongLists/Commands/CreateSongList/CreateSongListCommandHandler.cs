using ElectronicLibrary.Application.Exceptions;
using ElectronicLibrary.Application.Interfaces;
using ElectronicLibrary.Domain.Entities;
using ElectronicLibrary.Domain.Models;
using MediatR;

namespace ElectronicLibrary.Application.CQRS.SongLists.Commands.CreateSongList;

public class CreateSongListCommandHandler(
    ISongListRepository lists,
    IAssetRepository assets,
    ICurrentUserService currentUser)
    : IRequestHandler<CreateSongListCommand, Response<Guid>>
{
    public async Task<Response<Guid>> Handle(CreateSongListCommand request, CancellationToken ct)
    {
        var list = new SongList
        {
            Name = request.Name.Trim(),
            IsPublic = request.IsPublic,
            OwnerId = currentUser.UserId ?? throw new ForbiddenException("Only a signed-in account can create lists.")
        };

        // Saved together with the list, so a failure can't leave an empty one behind.
        if (request.AssetId is { } assetId)
        {
            await assets.EnsureScoreAsync(assetId, ct);
            list.Items.Add(new SongListItem { AssetId = assetId, AddedAt = DateTime.UtcNow });
        }

        await lists.AddAsync(list, ct);
        return new Response<Guid>(list.Id);
    }
}
