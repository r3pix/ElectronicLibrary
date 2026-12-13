using ElectronicLibrary.Application.Interfaces;
using ElectronicLibrary.Domain.Enums;
using FluentValidation;
using FluentValidation.Results;
using MediatR;

namespace ElectronicLibrary.Application.CQRS.Assets.Commands.DeleteAsset;

public class DeleteAssetCommandHandler(IAssetRepository assets) : IRequestHandler<DeleteAssetCommand>
{
    public const string GoogleDriveAssetErrorCode = "GoogleDriveAsset";

    public async Task Handle(DeleteAssetCommand request, CancellationToken ct)
    {
        var entity = await assets.GetByIdAsync(request.Id, ct);
        if (entity is null)
            return;

        // Google Drive is the source of truth for these: the next sync would bring a deleted row straight back.
        if (entity.Source == AssetSource.GoogleDrive)
        {
            throw new ValidationException([
                new ValidationFailure(nameof(request.Id), "This asset comes from Google Drive. Delete it on Google Drive.")
                {
                    ErrorCode = GoogleDriveAssetErrorCode
                }
            ]);
        }

        await assets.DeleteAsync(entity, ct);
    }
}
