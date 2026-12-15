using AutoMapper;
using ElectronicLibrary.Application.CQRS.SongLists.Commands.AddSongListItem;
using ElectronicLibrary.Application.CQRS.SongLists.Commands.ChangeSongListOrder;
using ElectronicLibrary.Application.CQRS.SongLists.Commands.CreateSongList;
using ElectronicLibrary.Application.CQRS.SongLists.Commands.DeleteSongList;
using ElectronicLibrary.Application.CQRS.SongLists.Commands.RemoveSongListItem;
using ElectronicLibrary.Application.CQRS.SongLists.Commands.UpdateSongList;
using ElectronicLibrary.Application.CQRS.SongLists.Queries.GetSongListById;
using ElectronicLibrary.Application.CQRS.SongLists.Queries.GetSongLists;
using ElectronicLibrary.Application.Exceptions;
using ElectronicLibrary.Application.Interfaces;
using ElectronicLibrary.Application.Models;
using ElectronicLibrary.Application.Profiles;
using ElectronicLibrary.Domain.Entities;
using ElectronicLibrary.Domain.Enums;
using FluentAssertions;
using FluentValidation;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace ElectronicLibrary.Tests.CQRS.SongLists;

public class SongListHandlersTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    private readonly ISongListRepository _lists = Substitute.For<ISongListRepository>();
    private readonly IAssetRepository _assets = Substitute.For<IAssetRepository>();
    private readonly IBlobStorageService _blobStorage = Substitute.For<IBlobStorageService>();
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();

    public SongListHandlersTests() => _user.UserId.Returns("ala");

    private SongList Stored(string owner, bool isPublic = false)
    {
        var list = new SongList { Id = Guid.NewGuid(), Name = "Old", OwnerId = owner, IsPublic = isPublic };
        _lists.GetByIdAsync(list.Id, Arg.Any<CancellationToken>()).Returns(list);
        _lists.GetInfoAsync(list.Id, Arg.Any<CancellationToken>())
            .Returns(new SongListInfo(list.Id, list.Name, isPublic, owner, "Owner", 1, false));
        return list;
    }

    private Asset StoredAsset(AssetType type = AssetType.Score)
    {
        var asset = new Asset { Id = Guid.NewGuid(), Type = type, Title = "Song", ThumbnailBlobName = "thumbnails/a" };
        _assets.GetByIdAsync(asset.Id, Arg.Any<CancellationToken>()).Returns(asset);
        return asset;
    }

    // Every command that changes an existing list, so the access rules are checked for all of them.
    private Task RunAsync(string command, Guid listId, Guid assetId) => command switch
    {
        "update" => new UpdateSongListCommandHandler(_lists, _user)
            .Handle(new UpdateSongListCommand { Id = listId, Name = " New ", IsPublic = true }, Ct),
        "delete" => new DeleteSongListCommandHandler(_lists, _user)
            .Handle(new DeleteSongListCommand { Id = listId }, Ct),
        "add" => new AddSongListItemCommandHandler(_lists, _assets, _user)
            .Handle(new AddSongListItemCommand { Id = listId, AssetId = assetId }, Ct),
        "remove" => new RemoveSongListItemCommandHandler(_lists, _user)
            .Handle(new RemoveSongListItemCommand { Id = listId, AssetId = assetId }, Ct),
        "order" => new ChangeSongListOrderCommandHandler(_lists, _user)
            .Handle(new ChangeSongListOrderCommand { SongListId = listId, Items = [new(assetId)] }, Ct),
        _ => throw new ArgumentOutOfRangeException(nameof(command))
    };

    private async Task ShouldNotHaveChangedAnythingAsync()
    {
        await _lists.DidNotReceiveWithAnyArgs().UpdateAsync(default!, default);
        await _lists.DidNotReceiveWithAnyArgs().DeleteAsync(default!, default);
        await _lists.DidNotReceiveWithAnyArgs().AddItemAsync(default, default, default);
        await _lists.DidNotReceiveWithAnyArgs().RemoveItemAsync(default, default, default);
        await _lists.DidNotReceiveWithAnyArgs().ChangeSongListOrderAsync(default, default!, default);
    }

    [Theory]
    [InlineData("update"), InlineData("delete"), InlineData("add"), InlineData("remove"), InlineData("order")]
    public async Task Change_OthersPrivateList_IsNotFound_EvenForAdmin(string command)
    {
        _user.IsAdmin.Returns(true);
        var list = Stored("jan");

        await FluentActions.Awaiting(() => RunAsync(command, list.Id, StoredAsset().Id))
            .Should().ThrowAsync<KeyNotFoundException>();
        await ShouldNotHaveChangedAnythingAsync();
    }

    [Fact]
    public async Task Edit_OthersPublicList_IsAllowedForEveryAccount()
    {
        var list = Stored("jan", isPublic: true);
        var asset = StoredAsset();

        foreach (var command in new[] { "update", "add", "order", "remove" })
            await RunAsync(command, list.Id, asset.Id);

        list.Name.Should().Be("New");
        list.OwnerId.Should().Be("jan");
        await _lists.Received(1).UpdateAsync(list, Arg.Any<CancellationToken>());
        await _lists.Received(1).AddItemAsync(list.Id, asset.Id, Arg.Any<CancellationToken>());
        await _lists.Received(1).ChangeSongListOrderAsync(
            list.Id, Arg.Any<ChangeSongListOrderItem[]>(), Arg.Any<CancellationToken>());
        await _lists.Received(1).RemoveItemAsync(list.Id, asset.Id, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Delete_OthersPublicList_IsForbidden()
    {
        var list = Stored("jan", isPublic: true);

        await FluentActions.Awaiting(() => RunAsync("delete", list.Id, Guid.Empty))
            .Should().ThrowAsync<ForbiddenException>();
        await ShouldNotHaveChangedAnythingAsync();
    }

    [Fact]
    public async Task Update_MakingOthersPublicListPrivate_IsForbidden()
    {
        var list = Stored("jan", isPublic: true);
        var command = new UpdateSongListCommand { Id = list.Id, Name = "New", IsPublic = false };

        await FluentActions.Awaiting(() => new UpdateSongListCommandHandler(_lists, _user).Handle(command, Ct))
            .Should().ThrowAsync<ForbiddenException>();
        list.Name.Should().Be("Old");
        list.IsPublic.Should().BeTrue();
        await ShouldNotHaveChangedAnythingAsync();
    }

    [Theory]
    [InlineData("update"), InlineData("delete"), InlineData("add"), InlineData("remove"), InlineData("order")]
    public async Task Change_PublicList_IsForbiddenForGuests(string command)
    {
        _user.UserId.Returns("guest-1");
        _user.IsGuest.Returns(true);
        var list = Stored("jan", isPublic: true);

        await FluentActions.Awaiting(() => RunAsync(command, list.Id, StoredAsset().Id))
            .Should().ThrowAsync<ForbiddenException>();
        await ShouldNotHaveChangedAnythingAsync();
    }

    [Theory]
    [InlineData("ala", false, false)]
    [InlineData("jan", true, true)]
    public async Task Change_IsAllowed_ForTheOwner_AndForAdminOnPublicLists(string owner, bool isPublic, bool isAdmin)
    {
        _user.IsAdmin.Returns(isAdmin);
        var list = Stored(owner, isPublic);
        var asset = StoredAsset();

        foreach (var command in new[] { "update", "add", "order", "remove", "delete" })
            await RunAsync(command, list.Id, asset.Id);

        list.Name.Should().Be("New");
        list.IsPublic.Should().BeTrue();
        list.OwnerId.Should().Be(owner);
        await _lists.Received(1).UpdateAsync(list, Arg.Any<CancellationToken>());
        await _lists.Received(1).AddItemAsync(list.Id, asset.Id, Arg.Any<CancellationToken>());
        await _lists.Received(1).ChangeSongListOrderAsync(
            list.Id, Arg.Is<ChangeSongListOrderItem[]>(i => i.Single().AssetId == asset.Id), Arg.Any<CancellationToken>());
        await _lists.Received(1).RemoveItemAsync(list.Id, asset.Id, Arg.Any<CancellationToken>());
        await _lists.Received(1).DeleteAsync(list, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Add_AssetThatIsNotAScore_IsRejected()
    {
        var list = Stored("ala");
        var poster = StoredAsset(AssetType.Poster);

        await FluentActions.Awaiting(() => RunAsync("add", list.Id, poster.Id))
            .Should().ThrowAsync<ValidationException>();
        await ShouldNotHaveChangedAnythingAsync();
    }

    [Fact]
    public async Task Create_SavesTheListForTheCurrentUser_WithTheFirstSong()
    {
        var asset = StoredAsset();
        SongList? saved = null;
        await _lists.AddAsync(Arg.Do<SongList>(l => saved = l), Arg.Any<CancellationToken>());

        await new CreateSongListCommandHandler(_lists, _assets, _user)
            .Handle(new CreateSongListCommand { Name = " Koncert ", IsPublic = true, AssetId = asset.Id }, Ct);

        saved!.Name.Should().Be("Koncert");
        saved.IsPublic.Should().BeTrue();
        saved.OwnerId.Should().Be("ala");
        saved.Items.Should().ContainSingle().Which.AssetId.Should().Be(asset.Id);
    }

    [Theory]
    [InlineData("", false), InlineData("   ", false), InlineData("Koncert", true)]
    public void Validators_RequireAName(string name, bool valid)
    {
        new CreateSongListCommandValidator().Validate(new CreateSongListCommand { Name = name }).IsValid.Should().Be(valid);
        new UpdateSongListCommandValidator().Validate(new UpdateSongListCommand { Name = name }).IsValid.Should().Be(valid);
    }

    [Fact]
    public async Task GetAll_TellsWhichListsAreMine_AndWhichICanEditAndManage()
    {
        _lists.GetVisibleAsync("ala", null, Arg.Any<CancellationToken>()).Returns([
            new SongListInfo(Guid.NewGuid(), "Mine", false, "ala", "Ala", 0, false),
            new SongListInfo(Guid.NewGuid(), "Public", true, "jan", "Jan", 0, false)
        ]);
        var handler = new GetSongListsQueryHandler(_lists, _user);

        var asUser = (await handler.Handle(new GetSongListsQuery(), Ct)).Result;
        asUser.Select(l => (l.IsMine, l.CanEdit, l.CanManage)).Should().Equal((true, true, true), (false, true, false));

        _user.IsAdmin.Returns(true);
        var asAdmin = (await handler.Handle(new GetSongListsQuery(), Ct)).Result;
        asAdmin.Select(l => (l.IsMine, l.CanEdit, l.CanManage)).Should().Equal((true, true, true), (false, true, true));
    }

    [Fact]
    public async Task GetAll_LetsAGuestEditNothing()
    {
        _user.UserId.Returns("guest-1");
        _user.IsGuest.Returns(true);
        _lists.GetVisibleAsync("guest-1", null, Arg.Any<CancellationToken>())
            .Returns([new SongListInfo(Guid.NewGuid(), "Public", true, "jan", "Jan", 0, false)]);

        var lists = (await new GetSongListsQueryHandler(_lists, _user).Handle(new GetSongListsQuery(), Ct)).Result;

        lists.Select(l => (l.IsMine, l.CanEdit, l.CanManage)).Should().Equal((false, false, false));
    }

    [Fact]
    public async Task GetById_ReturnsSongsOfAVisibleList_AndHidesOthersPrivateOnes()
    {
        var mapper = new MapperConfiguration(c => c.AddProfile<AssetProfile>(), NullLoggerFactory.Instance).CreateMapper();
        var handler = new GetSongListByIdQueryHandler(_lists, _user, _blobStorage, mapper);
        var visible = Stored("jan", isPublic: true);
        var hidden = Stored("jan");
        var asset = StoredAsset();
        _lists.GetAssetsAsync(visible.Id, Arg.Any<CancellationToken>()).Returns([asset]);
        _blobStorage.GetThumbnailSasAsync("thumbnails/a", Arg.Any<CancellationToken>()).Returns("https://sas");

        var details = (await handler.Handle(new GetSongListByIdQuery { Id = visible.Id }, Ct)).Result;

        details.List.Name.Should().Be("Old");
        details.Assets.Should().ContainSingle().Which.ThumbnailUrl.Should().Be("https://sas");
        await FluentActions.Awaiting(() => handler.Handle(new GetSongListByIdQuery { Id = hidden.Id }, Ct))
            .Should().ThrowAsync<KeyNotFoundException>();
    }
}
