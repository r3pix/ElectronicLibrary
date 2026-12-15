using ElectronicLibrary.Application.Models;
using ElectronicLibrary.Domain.Models;
using MediatR;

namespace ElectronicLibrary.Application.CQRS.SongLists.Queries.GetSongLists;

public class GetSongListsQuery : IRequest<Response<List<SongListModel>>>
{
    // Fills in SongListModel.ContainsAsset, for the "add to list" dialog.
    public Guid? AssetId { get; set; }
}
