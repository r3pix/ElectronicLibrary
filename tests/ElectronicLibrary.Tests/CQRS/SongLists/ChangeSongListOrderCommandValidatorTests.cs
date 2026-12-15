using ElectronicLibrary.Application.CQRS.SongLists.Commands.ChangeSongListOrder;
using FluentAssertions;
using Xunit;

namespace ElectronicLibrary.Tests.CQRS.SongLists;

public class ChangeSongListOrderCommandValidatorTests
{
    private readonly ChangeSongListOrderCommandValidator _validator = new();

    private static ChangeSongListOrderCommand Command(params ChangeSongListOrderItem[] items) =>
        new() { SongListId = Guid.NewGuid(), Items = items };

    [Fact]
    public void Validate_WhenValid_HasNoErrors()
    {
        var command = Command(new(Guid.NewGuid()), new(Guid.NewGuid()));

        _validator.Validate(command).IsValid.Should().BeTrue();
    }

    [Fact]
    public void Validate_WhenListIdIsEmpty_HasError()
    {
        var command = Command(new ChangeSongListOrderItem(Guid.NewGuid()));
        command.SongListId = Guid.Empty;

        _validator.Validate(command).Errors.Should()
            .ContainSingle(e => e.PropertyName == nameof(ChangeSongListOrderCommand.SongListId));
    }

    [Fact]
    public void Validate_WhenItemsAreNull_HasError()
    {
        var command = new ChangeSongListOrderCommand { SongListId = Guid.NewGuid(), Items = null! };

        _validator.Validate(command).IsValid.Should().BeFalse();
    }

    [Fact]
    public void Validate_WhenThereAreNoItems_HasError() =>
        _validator.Validate(Command()).IsValid.Should().BeFalse();

    // "items": [null] in the request body.
    [Fact]
    public void Validate_WhenAnItemIsNull_HasError() =>
        _validator.Validate(Command(new(Guid.NewGuid()), null!)).IsValid.Should().BeFalse();

    [Fact]
    public void Validate_WhenAnAssetIsRepeated_HasError()
    {
        var assetId = Guid.NewGuid();

        _validator.Validate(Command(new(assetId), new(Guid.NewGuid()), new(assetId))).IsValid.Should().BeFalse();
    }
}
