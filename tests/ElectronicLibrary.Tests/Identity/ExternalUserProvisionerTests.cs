using ElectronicLibrary.Application.Models;
using ElectronicLibrary.Persistence.Identity;
using ElectronicLibrary.Persistence.Seeder;
using FluentAssertions;
using Xunit;

namespace ElectronicLibrary.Tests.Identity;

public class ExternalUserProvisionerTests
{
    private static ExternalUserInfo Google(string email, string subject = "google-sub-1", string? first = "Jan", string? last = "Kowalski") =>
        new("Google", subject, email, first, last);

    private static ExternalUserProvisioner Provisioner(IdentityTestHost host, params string[] adminEmails) =>
        new(host.UserManager, new AuthOptions { AdminEmails = adminEmails });

    [Fact]
    public async Task ProvisionAsync_FirstSignIn_CreatesReaderLinkedToGoogle()
    {
        await using var host = await IdentityTestHost.CreateAsync();

        var user = await Provisioner(host).ProvisionAsync(Google("jan@example.com"));

        user.Email.Should().Be("jan@example.com");
        user.EmailConfirmed.Should().BeTrue();
        user.FirstName.Should().Be("Jan");
        user.LastName.Should().Be("Kowalski");
        (await host.UserManager.GetRolesAsync(user)).Should().Equal(RoleSeeder.ReaderRole);
        (await host.UserManager.FindByLoginAsync("Google", "google-sub-1"))!.Id.Should().Be(user.Id);
    }

    [Fact]
    public async Task ProvisionAsync_ExistingAccountWithSameEmail_LinksItInsteadOfCreatingAnother()
    {
        await using var host = await IdentityTestHost.CreateAsync();
        var existing = await host.CreateUserAsync("jan@example.com", RoleSeeder.ReaderRole);

        var user = await Provisioner(host).ProvisionAsync(Google("JAN@example.com"));

        user.Id.Should().Be(existing.Id);
        host.UserManager.Users.Should().ContainSingle();
        (await host.UserManager.FindByLoginAsync("Google", "google-sub-1"))!.Id.Should().Be(existing.Id);
    }

    [Fact]
    public async Task ProvisionAsync_ReturningUser_IsFoundByGoogleSubjectEvenAfterAnEmailChange()
    {
        await using var host = await IdentityTestHost.CreateAsync();
        var first = await Provisioner(host).ProvisionAsync(Google("old@example.com"));

        var again = await Provisioner(host).ProvisionAsync(Google("new@example.com"));

        again.Id.Should().Be(first.Id);
        again.Email.Should().Be("new@example.com");
        again.UserName.Should().Be("new@example.com");
    }

    [Fact]
    public async Task ProvisionAsync_UserWhoseAccessWasRevoked_DoesNotGetReaderBack()
    {
        await using var host = await IdentityTestHost.CreateAsync();
        var user = await Provisioner(host).ProvisionAsync(Google("jan@example.com"));
        await host.UserManager.RemoveFromRoleAsync(user, RoleSeeder.ReaderRole);

        await Provisioner(host).ProvisionAsync(Google("jan@example.com"));

        (await host.UserManager.GetRolesAsync(user)).Should().BeEmpty();
    }

    [Fact]
    public async Task ProvisionAsync_BootstrapAdminEmail_GetsAdmin()
    {
        await using var host = await IdentityTestHost.CreateAsync();

        var user = await Provisioner(host, " Boss@Example.com ").ProvisionAsync(Google("boss@example.com"));

        (await host.UserManager.GetRolesAsync(user)).Should().BeEquivalentTo([RoleSeeder.ReaderRole, RoleSeeder.AdminRole]);
    }

    [Fact]
    public async Task ProvisionAsync_MissingNamesFromGoogle_KeepTheStoredOnes()
    {
        await using var host = await IdentityTestHost.CreateAsync();
        await Provisioner(host).ProvisionAsync(Google("jan@example.com"));

        var user = await Provisioner(host).ProvisionAsync(Google("jan@example.com", first: null, last: null));

        user.FirstName.Should().Be("Jan");
        user.LastName.Should().Be("Kowalski");
    }
}
