using ElectronicLibrary.Application.Interfaces;
using MediatR;

namespace ElectronicLibrary.Application.CQRS.SongLists.Commands.ChangeSongListOrder;

public class ChangeSongListOrderCommandHandler(ISongListRepository repository, ICurrentUserService currentUser)
    : IRequestHandler<ChangeSongListOrderCommand>
{
    public async Task Handle(ChangeSongListOrderCommand request, CancellationToken cancellationToken)
    {
        await repository.GetEditableAsync(request.SongListId, currentUser, cancellationToken);
        await repository.ChangeSongListOrderAsync(request.SongListId, request.Items, cancellationToken);
    }
}
