using ElectronicLibrary.Application.Interfaces;
using MediatR;

namespace ElectronicLibrary.Application.CQRS.SongLists.Commands.RemoveSongListItem;

public class RemoveSongListItemCommandHandler(ISongListRepository lists, ICurrentUserService currentUser)
    : IRequestHandler<RemoveSongListItemCommand>
{
    public async Task Handle(RemoveSongListItemCommand request, CancellationToken ct)
    {
        await lists.GetManageableAsync(request.Id, currentUser, ct);
        await lists.RemoveItemAsync(request.Id, request.AssetId, ct);
    }
}
