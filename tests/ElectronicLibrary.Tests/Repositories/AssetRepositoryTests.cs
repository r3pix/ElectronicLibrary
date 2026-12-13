using ElectronicLibrary.Application.Interfaces;
using ElectronicLibrary.Domain.Entities;
using ElectronicLibrary.Domain.Enums;
using ElectronicLibrary.Persistence;
using ElectronicLibrary.Persistence.Repositories;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Xunit;

namespace ElectronicLibrary.Tests.Repositories;

public class AssetRepositoryTests
{
    private static ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var currentUser = Substitute.For<ICurrentUserService>();
        currentUser.Email.Returns((string?)null);
        return new ApplicationDbContext(options, currentUser);
    }

    [Fact]
    public async Task GetBySourceIncludingDeletedAsync_ReturnsOnlyThatSource_IncludingSoftDeleted()
    {
        await using var context = CreateContext();
        var repository = new AssetRepository(context);
        var active = new Asset { Id = Guid.NewGuid(), Source = AssetSource.GoogleDrive, ExternalId = "a" };
        var deleted = new Asset { Id = Guid.NewGuid(), Source = AssetSource.GoogleDrive, ExternalId = "b" };
        var uploaded = new Asset { Id = Guid.NewGuid(), Source = AssetSource.Blob, BlobName = "scores/c.pdf" };
        await repository.AddRangeAsync([active, deleted, uploaded]);
        await repository.DeleteAsync(deleted);

        var rows = await repository.GetBySourceIncludingDeletedAsync(AssetSource.GoogleDrive);

        rows.Select(r => r.ExternalId).Should().BeEquivalentTo(["a", "b"]);
        rows.Single(r => r.ExternalId == "b").IsActive.Should().BeFalse();
    }

    [Fact]
    public async Task RangeMethods_SaveTheWholeBatch()
    {
        await using var context = CreateContext();
        var repository = new AssetRepository(context);
        var first = new Asset { Id = Guid.NewGuid(), Source = AssetSource.GoogleDrive, ExternalId = "a" };
        var second = new Asset { Id = Guid.NewGuid(), Source = AssetSource.GoogleDrive, ExternalId = "b" };

        await repository.AddRangeAsync([first, second]);
        first.Title = "First";
        second.Title = "Second";
        await repository.UpdateRangeAsync([first, second]);
        await repository.DeleteRangeAsync([second]);

        var remaining = await repository.GetAllAsync();
        remaining.Should().ContainSingle().Which.Title.Should().Be("First");
        (await context.Assets.IgnoreQueryFilters().SingleAsync(a => a.Id == second.Id)).IsActive.Should().BeFalse();
    }
}
