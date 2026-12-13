using ElectronicLibrary.Domain.Enums;
using FluentValidation;

namespace ElectronicLibrary.Application.CQRS.Assets.Commands.CreateAssetUploadSas;

public class CreateAssetUploadSasCommandValidator : AbstractValidator<CreateAssetUploadSasCommand>
{
    public const string ScoresComeFromGoogleDriveErrorCode = "ScoresComeFromGoogleDrive";

    public CreateAssetUploadSasCommandValidator()
    {
        RuleFor(x => x.FileName).NotEmpty();
        RuleFor(x => x.ContentType).NotEmpty();
        RuleFor(x => x.Type).IsInEnum();

        // Google Drive is the source of truth for scores: they reach the library only through the Drive sync.
        RuleFor(x => x.Type)
            .NotEqual(AssetType.Score)
            .WithErrorCode(ScoresComeFromGoogleDriveErrorCode)
            .WithMessage("Scores can't be uploaded here. Add them to the Google Drive folder instead.");
    }
}
