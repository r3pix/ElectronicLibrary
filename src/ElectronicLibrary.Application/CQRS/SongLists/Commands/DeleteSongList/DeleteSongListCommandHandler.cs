using ElectronicLibrary.Application.Interfaces;
using MediatR;

namespace ElectronicLibrary.Application.CQRS.SongLists.Commands.DeleteSongList;

public class DeleteSongListCommandHandler(ISongListRepository lists, ICurrentUserService currentUser)
    : IRequestHandler<DeleteSongListCommand>
{
    public async Task Handle(DeleteSongListCommand request, CancellationToken ct) =>
        await lists.DeleteAsync(await lists.GetManageableAsync(request.Id, currentUser, ct), ct);
}
