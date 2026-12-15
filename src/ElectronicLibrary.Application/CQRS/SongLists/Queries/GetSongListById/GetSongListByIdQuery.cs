using ElectronicLibrary.Application.Models;
using ElectronicLibrary.Domain.Models;
using MediatR;

namespace ElectronicLibrary.Application.CQRS.SongLists.Queries.GetSongListById;

public class GetSongListByIdQuery : IRequest<Response<SongListDetailsModel>>
{
    public Guid Id { get; set; }
}
