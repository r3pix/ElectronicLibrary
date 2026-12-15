using ElectronicLibrary.Application.Interfaces;
using MediatR;

namespace ElectronicLibrary.Application.CQRS.SongLists.Commands.AddSongListItem;

public class AddSongListItemCommandHandler(
    ISongListRepository lists,
    IAssetRepository assets,
    ICurrentUserService currentUser)
    : IRequestHandler<AddSongListItemCommand>
{
    public async Task Handle(AddSongListItemCommand request, CancellationToken ct)
    {
        await lists.GetManageableAsync(request.Id, currentUser, ct);
        await assets.EnsureScoreAsync(request.AssetId, ct);
        await lists.AddItemAsync(request.Id, request.AssetId, ct);
    }
}
