using ElectronicLibrary.Application.Models;
using MediatR;

namespace ElectronicLibrary.Application.CQRS.SongLists.Commands.UpdateSongList;

public class UpdateSongListCommand : IRequest
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool IsPublic { get; set; }

    public static UpdateSongListCommand Create(Guid id, UpdateSongListRequest dto) =>
        new() { Id = id, Name = dto.Name, IsPublic = dto.IsPublic };
}
