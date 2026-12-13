using System.Security.Claims;
using ElectronicLibrary.Persistence.Identity;
using ElectronicLibrary.Persistence.Seeder;
using FluentAssertions;
using Xunit;

namespace ElectronicLibrary.Tests.Identity;

public class AuthPoliciesTests
{
    private static ClaimsPrincipal Anonymous => new(new ClaimsIdentity());

    private static ClaimsPrincipal SignedIn(params string[] roles) =>
        new(new ClaimsIdentity(roles.Select(r => new Claim(ClaimTypes.Role, r)), "Bearer"));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WithoutAToken_NobodyMayRead(bool allowGuests) =>
        AuthPolicies.IsAllowedToRead(Anonymous, allowGuests).Should().BeFalse();

    [Fact]
    public void AGuestToken_MayReadWhileGuestsAreAllowed()
    {
        var guest = AuthPolicies.CreateGuestPrincipal();

        AuthPolicies.IsAllowedToRead(guest, allowGuests: true).Should().BeTrue();
        AuthPolicies.IsAllowedToRead(guest, allowGuests: false).Should().BeFalse();
    }

    [Theory]
    [InlineData(RoleSeeder.ReaderRole)]
    [InlineData(RoleSeeder.AdminRole)]
    public void ReadersAndAdmins_MayRead(string role) =>
        AuthPolicies.IsAllowedToRead(SignedIn(role), allowGuests: false).Should().BeTrue();

    [Fact]
    public void AnAccountWithoutRoles_MayNotRead_EvenWithGuestsAllowed() =>
        AuthPolicies.IsAllowedToRead(SignedIn(), allowGuests: true).Should().BeFalse();

    [Fact]
    public void GuestPrincipal_IsAuthenticated_HasOnlyTheGuestRole_AndAnIdOfItsOwn()
    {
        var first = AuthPolicies.CreateGuestPrincipal();
        var second = AuthPolicies.CreateGuestPrincipal();

        first.Identity!.IsAuthenticated.Should().BeTrue();
        AuthPolicies.IsGuest(first).Should().BeTrue();
        first.IsInRole(RoleSeeder.ReaderRole).Should().BeFalse();
        first.IsInRole(RoleSeeder.AdminRole).Should().BeFalse();
        first.FindFirstValue(ClaimTypes.NameIdentifier).Should().NotBe(second.FindFirstValue(ClaimTypes.NameIdentifier));
    }

    [Fact]
    public void GuestRole_CannotBeAssignedToAccounts() =>
        RoleSeeder.AllRoles.Should().NotContain(RoleSeeder.GuestRole);
}
