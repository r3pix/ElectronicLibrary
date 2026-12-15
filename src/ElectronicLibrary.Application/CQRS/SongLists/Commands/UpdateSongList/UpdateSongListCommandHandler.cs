using ElectronicLibrary.Application.Interfaces;
using MediatR;

namespace ElectronicLibrary.Application.CQRS.SongLists.Commands.UpdateSongList;

public class UpdateSongListCommandHandler(ISongListRepository lists, ICurrentUserService currentUser)
    : IRequestHandler<UpdateSongListCommand>
{
    public async Task Handle(UpdateSongListCommand request, CancellationToken ct)
    {
        var list = await lists.GetEditableAsync(request.Id, currentUser, ct);
        if (list.IsPublic != request.IsPublic)
            currentUser.EnsureCanManage(list);

        list.Name = request.Name.Trim();
        list.IsPublic = request.IsPublic;
        await lists.UpdateAsync(list, ct);
    }
}
