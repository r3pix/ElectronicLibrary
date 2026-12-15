using MediatR;

namespace ElectronicLibrary.Application.CQRS.SongLists.Commands.DeleteSongList;

public class DeleteSongListCommand : IRequest
{
    public Guid Id { get; set; }
}
