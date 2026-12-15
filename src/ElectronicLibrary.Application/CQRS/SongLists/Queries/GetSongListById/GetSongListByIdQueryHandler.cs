using AutoMapper;
using ElectronicLibrary.Application.Interfaces;
using ElectronicLibrary.Application.Models;
using ElectronicLibrary.Domain.Models;
using MediatR;

namespace ElectronicLibrary.Application.CQRS.SongLists.Queries.GetSongListById;

public class GetSongListByIdQueryHandler(
    ISongListRepository lists,
    ICurrentUserService currentUser,
    IBlobStorageService blobStorage,
    IMapper mapper)
    : IRequestHandler<GetSongListByIdQuery, Response<SongListDetailsModel>>
{
    public async Task<Response<SongListDetailsModel>> Handle(GetSongListByIdQuery request, CancellationToken ct)
    {
        var info = await lists.GetInfoAsync(request.Id, ct);
        if (info is null || !currentUser.CanView(info.OwnerId, info.IsPublic))
            throw SongListRules.NotFound(request.Id);

        var entities = await lists.GetAssetsAsync(request.Id, ct);
        var models = mapper.Map<List<AssetModel>>(entities);

        for (var i = 0; i < entities.Count; i++)
        {
            if (entities[i].ThumbnailBlobName is { } thumbnailBlobName)
                models[i].ThumbnailUrl = await blobStorage.GetThumbnailSasAsync(thumbnailBlobName, ct);
        }

        return new Response<SongListDetailsModel>(new SongListDetailsModel
        {
            List = info.ToModel(currentUser),
            Assets = models
        });
    }
}
