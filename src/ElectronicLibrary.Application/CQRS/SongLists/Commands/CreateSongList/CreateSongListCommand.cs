using ElectronicLibrary.Application.Models;
using ElectronicLibrary.Domain.Models;
using MediatR;

namespace ElectronicLibrary.Application.CQRS.SongLists.Commands.CreateSongList;

public class CreateSongListCommand : IRequest<Response<Guid>>
{
    public string Name { get; set; } = string.Empty;
    public bool IsPublic { get; set; }
    public Guid? AssetId { get; set; }

    public static CreateSongListCommand Create(CreateSongListRequest dto) =>
        new() { Name = dto.Name, IsPublic = dto.IsPublic, AssetId = dto.AssetId };
}
