using ElectronicLibrary.Application.Interfaces;
using ElectronicLibrary.Domain.Entities;
using ElectronicLibrary.Persistence;
using ElectronicLibrary.Persistence.Identity;
using ElectronicLibrary.Persistence.Repositories;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Xunit;

namespace ElectronicLibrary.Tests.Repositories;

public class SongListRepositoryTests
{
    private static async Task<ApplicationDbContext> CreateContextAsync()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var context = new ApplicationDbContext(options, Substitute.For<ICurrentUserService>());
        context.Users.AddRange(
            new ApplicationUser { Id = "ala", FirstName = "Ala", LastName = "Nowak" },
            new ApplicationUser { Id = "jan" });
        await context.SaveChangesAsync();
        return context;
    }

    private static SongList List(string name, string owner, bool isPublic = false, params Asset[] assets) => new()
    {
        Id = Guid.NewGuid(),
        Name = name,
        OwnerId = owner,
        IsPublic = isPublic,
        Items = assets.Select((a, i) => new SongListItem { Asset = a, Order = i, AddedAt = DateTime.UnixEpoch.AddDays(i) }).ToList()
    };

    private static Asset Song(string title) => new() { Id = Guid.NewGuid(), Title = title, ExternalId = title };

    [Fact]
    public async Task GetVisibleAsync_ReturnsOwnAndPublicLists_ButNotOthersPrivateOnes()
    {
        await using var context = await CreateContextAsync();
        var repository = new SongListRepository(context);
        await repository.AddRangeAsync([
            List("b own private", "ala"),
            List("a others public", "jan", isPublic: true),
            List("others private", "jan")
        ]);

        var visible = await repository.GetVisibleAsync("ala", null);

        visible.Select(l => l.Name).Should().Equal("a others public", "b own private");
        visible.Select(l => l.OwnerName).Should().Equal("", "Ala Nowak");
    }

    [Fact]
    public async Task GetVisibleAsync_WithoutAnAccount_ReturnsOnlyPublicLists()
    {
        await using var context = await CreateContextAsync();
        var repository = new SongListRepository(context);
        await repository.AddRangeAsync([List("private", "ala"), List("public", "jan", isPublic: true)]);

        (await repository.GetVisibleAsync("guest-1", null)).Should().ContainSingle().Which.Name.Should().Be("public");
        (await repository.GetVisibleAsync(null, null)).Should().ContainSingle().Which.Name.Should().Be("public");
    }

    [Fact]
    public async Task GetVisibleAsync_CountsSongs_AndMarksListsWithTheAsset()
    {
        await using var context = await CreateContextAsync();
        var repository = new SongListRepository(context);
        var song = Song("song");
        await repository.AddRangeAsync([List("with", "ala", false, song, Song("other")), List("without", "ala")]);

        var visible = await repository.GetVisibleAsync("ala", song.Id);

        visible.Select(l => (l.Name, l.ItemCount, l.ContainsAsset)).Should()
            .Equal(("with", 2, true), ("without", 0, false));
    }

    [Fact]
    public async Task DeletedAsset_IsHiddenFromTheList_AndReturnsWhenRevived()
    {
        await using var context = await CreateContextAsync();
        var repository = new SongListRepository(context);
        var song = Song("song");
        var list = List("list", "ala", false, song);
        await repository.AddAsync(list);

        await new AssetRepository(context).DeleteAsync(song);
        (await repository.GetAssetsAsync(list.Id)).Should().BeEmpty();
        (await repository.GetInfoAsync(list.Id))!.ItemCount.Should().Be(0);

        song.IsActive = true;
        await context.SaveChangesAsync();
        (await repository.GetAssetsAsync(list.Id)).Should().ContainSingle();
    }

    [Fact]
    public async Task AddAndRemoveItem_AreIdempotent_AndKeepTheOrder()
    {
        await using var context = await CreateContextAsync();
        var repository = new SongListRepository(context);
        var first = Song("z first");
        var second = Song("a second");
        await new AssetRepository(context).AddRangeAsync([first, second]);
        var list = List("list", "ala");
        await repository.AddAsync(list);

        await repository.AddItemAsync(list.Id, first.Id);
        await repository.AddItemAsync(list.Id, second.Id);
        await repository.AddItemAsync(list.Id, first.Id);
        (await repository.GetAssetsAsync(list.Id)).Select(a => a.Title).Should().Equal("z first", "a second");

        await repository.RemoveItemAsync(list.Id, first.Id);
        await repository.RemoveItemAsync(list.Id, first.Id);
        (await repository.GetAssetsAsync(list.Id)).Select(a => a.Title).Should().Equal("a second");
    }

    [Fact]
    public async Task ChangeSongListOrderAsync_ReordersOnlyThatList_AndNewSongsGoToTheEnd()
    {
        await using var context = await CreateContextAsync();
        var repository = new SongListRepository(context);
        var (a, b, c) = (Song("a"), Song("b"), Song("c"));
        var list = List("list", "ala", false, a, b);
        var other = List("other", "ala", false, a, b);
        await repository.AddRangeAsync([list, other]);
        await new AssetRepository(context).AddAsync(c);

        await repository.ChangeSongListOrderAsync(list.Id, [new(b.Id), new(a.Id), new(Guid.NewGuid())]);
        await repository.AddItemAsync(list.Id, c.Id);

        (await repository.GetAssetsAsync(list.Id)).Select(x => x.Title).Should().Equal("b", "a", "c");
        (await repository.GetAssetsAsync(other.Id)).Select(x => x.Title).Should().Equal("a", "b");
    }

    [Fact]
    public async Task DeletedList_IsNoLongerVisible()
    {
        await using var context = await CreateContextAsync();
        var repository = new SongListRepository(context);
        var list = List("list", "ala", isPublic: true);
        await repository.AddAsync(list);

        await repository.DeleteAsync(list);

        (await repository.GetVisibleAsync("ala", null)).Should().BeEmpty();
        (await repository.GetInfoAsync(list.Id)).Should().BeNull();
    }
}
