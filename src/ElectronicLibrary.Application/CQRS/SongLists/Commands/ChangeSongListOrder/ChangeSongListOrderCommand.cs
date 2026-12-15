using MediatR;

namespace ElectronicLibrary.Application.CQRS.SongLists.Commands.ChangeSongListOrder;

public class ChangeSongListOrderCommand : IRequest
{
    public Guid SongListId { get; set; }
    public ChangeSongListOrderItem[] Items { get; set; } = [];
}

// A song is identified by its asset, as in the endpoints that add and remove songs.
public record ChangeSongListOrderItem(Guid AssetId);
