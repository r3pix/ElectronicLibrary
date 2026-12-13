using ElectronicLibrary.Persistence.Identity;
using ElectronicLibrary.Persistence.Seeder;
using FluentAssertions;
using FluentValidation;
using Xunit;

namespace ElectronicLibrary.Tests.Identity;

public class UserAdministrationServiceTests
{
    [Fact]
    public async Task ListAsync_ReturnsEveryUserWithTheirRoles()
    {
        await using var host = await IdentityTestHost.CreateAsync();
        await host.CreateUserAsync("b@example.com", RoleSeeder.ReaderRole);
        await host.CreateUserAsync("a@example.com", RoleSeeder.ReaderRole, RoleSeeder.AdminRole);
        await host.CreateUserAsync("c@example.com");

        var users = await new UserAdministrationService(host.UserManager).ListAsync();

        users.Select(u => u.Email).Should().Equal("a@example.com", "b@example.com", "c@example.com");
        users[0].Roles.Should().BeEquivalentTo([RoleSeeder.AdminRole, RoleSeeder.ReaderRole]);
        users[2].Roles.Should().BeEmpty();
    }

    [Fact]
    public async Task SetRolesAsync_ReplacesTheRolesAndInvalidatesRefreshTokens()
    {
        await using var host = await IdentityTestHost.CreateAsync();
        var admin = await host.CreateUserAsync("admin@example.com", RoleSeeder.AdminRole);
        var user = await host.CreateUserAsync("jan@example.com", RoleSeeder.ReaderRole);
        var stampBefore = user.SecurityStamp;

        var result = await new UserAdministrationService(host.UserManager)
            .SetRolesAsync(user.Id, [RoleSeeder.AdminRole], admin.Id);

        result.Roles.Should().Equal(RoleSeeder.AdminRole);
        (await host.UserManager.GetRolesAsync(user)).Should().Equal(RoleSeeder.AdminRole);
        user.SecurityStamp.Should().NotBe(stampBefore);
    }

    [Fact]
    public async Task SetRolesAsync_NoRoles_RevokesAccess()
    {
        await using var host = await IdentityTestHost.CreateAsync();
        var admin = await host.CreateUserAsync("admin@example.com", RoleSeeder.AdminRole);
        var user = await host.CreateUserAsync("jan@example.com", RoleSeeder.ReaderRole);

        await new UserAdministrationService(host.UserManager).SetRolesAsync(user.Id, [], admin.Id);

        (await host.UserManager.GetRolesAsync(user)).Should().BeEmpty();
    }

    [Fact]
    public async Task SetRolesAsync_UnknownRole_IsRejected()
    {
        await using var host = await IdentityTestHost.CreateAsync();
        var admin = await host.CreateUserAsync("admin@example.com", RoleSeeder.AdminRole);
        var user = await host.CreateUserAsync("jan@example.com", RoleSeeder.ReaderRole);

        var act = () => new UserAdministrationService(host.UserManager).SetRolesAsync(user.Id, ["Owner"], admin.Id);

        (await act.Should().ThrowAsync<ValidationException>())
            .Which.Errors.Should().ContainSingle(e => e.ErrorCode == UserAdministrationService.UnknownRoleErrorCode);
        (await host.UserManager.GetRolesAsync(user)).Should().Equal(RoleSeeder.ReaderRole);
    }

    [Fact]
    public async Task SetRolesAsync_RemovingOwnAdminRole_IsRejected()
    {
        await using var host = await IdentityTestHost.CreateAsync();
        var admin = await host.CreateUserAsync("admin@example.com", RoleSeeder.ReaderRole, RoleSeeder.AdminRole);

        var act = () => new UserAdministrationService(host.UserManager)
            .SetRolesAsync(admin.Id, [RoleSeeder.ReaderRole], admin.Id);

        (await act.Should().ThrowAsync<ValidationException>())
            .Which.Errors.Should().ContainSingle(e => e.ErrorCode == UserAdministrationService.OwnAdminRoleErrorCode);
    }

    [Fact]
    public async Task SetRolesAsync_UnknownUser_ThrowsNotFound()
    {
        await using var host = await IdentityTestHost.CreateAsync();

        var act = () => new UserAdministrationService(host.UserManager)
            .SetRolesAsync("missing", [RoleSeeder.ReaderRole], "admin");

        await act.Should().ThrowAsync<KeyNotFoundException>();
    }
}
