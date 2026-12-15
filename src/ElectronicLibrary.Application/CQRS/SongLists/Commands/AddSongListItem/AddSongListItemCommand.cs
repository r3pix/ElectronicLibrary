using MediatR;

namespace ElectronicLibrary.Application.CQRS.SongLists.Commands.AddSongListItem;

public class AddSongListItemCommand : IRequest
{
    public Guid Id { get; set; }
    public Guid AssetId { get; set; }
}
