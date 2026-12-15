using MediatR;

namespace ElectronicLibrary.Application.CQRS.SongLists.Commands.RemoveSongListItem;

public class RemoveSongListItemCommand : IRequest
{
    public Guid Id { get; set; }
    public Guid AssetId { get; set; }
}
