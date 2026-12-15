using FluentValidation;

namespace ElectronicLibrary.Application.CQRS.SongLists.Commands.CreateSongList;

public class CreateSongListCommandValidator : AbstractValidator<CreateSongListCommand>
{
    public CreateSongListCommandValidator() =>
        RuleFor(x => x.Name).NotEmpty().MaximumLength(SongListRules.NameMaxLength);
}
