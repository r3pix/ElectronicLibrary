using FluentValidation;

namespace ElectronicLibrary.Application.CQRS.SongLists.Commands.ChangeSongListOrder;

public class ChangeSongListOrderCommandValidator : AbstractValidator<ChangeSongListOrderCommand>
{
    public ChangeSongListOrderCommandValidator()
    {
        RuleFor(x => x.SongListId).NotEmpty();

        // Each rule relies on the ones before it, so the first failure ends the chain.
        RuleFor(x => x.Items)
            .Cascade(CascadeMode.Stop)
            .NotNull()
            .NotEmpty()
            .Must(items => items.All(item => item is not null)).WithMessage("List contains empty items.")
            .Custom((items, context) =>
            {
                if (items.Length != items.DistinctBy(x => x.AssetId).Count())
                {
                    context.AddFailure("List contains duplicate items.");
                }
            });
    }
}
