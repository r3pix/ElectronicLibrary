using ElectronicLibrary.Application.Interfaces;
using ElectronicLibrary.Application.Models;
using ElectronicLibrary.Domain.Models;
using MediatR;

namespace ElectronicLibrary.Application.CQRS.SongLists.Queries.GetSongLists;

public class GetSongListsQueryHandler(ISongListRepository lists, ICurrentUserService currentUser)
    : IRequestHandler<GetSongListsQuery, Response<List<SongListModel>>>
{
    public async Task<Response<List<SongListModel>>> Handle(GetSongListsQuery request, CancellationToken ct)
    {
        var infos = await lists.GetVisibleAsync(currentUser.UserId, request.AssetId, ct);
        return new Response<List<SongListModel>>(infos.Select(info => info.ToModel(currentUser)).ToList());
    }
}
