using FluentValidation;

namespace ElectronicLibrary.Application.CQRS.SongLists.Commands.UpdateSongList;

public class UpdateSongListCommandValidator : AbstractValidator<UpdateSongListCommand>
{
    public UpdateSongListCommandValidator() =>
        RuleFor(x => x.Name).NotEmpty().MaximumLength(SongListRules.NameMaxLength);
}
