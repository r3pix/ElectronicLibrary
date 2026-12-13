using ElectronicLibrary.Domain.Models;
using MediatR;

namespace ElectronicLibrary.Application.CQRS.Assets.Queries.GetAssetPreviewSas;

public class GetAssetPreviewSasQuery : IRequest<Response<string>>
{
    public Guid Id { get; set; }
}
