using System.Security.Claims;
using ElectronicLibrary.Persistence.Seeder;
using Microsoft.AspNetCore.Identity;

namespace ElectronicLibrary.Persistence.Identity;

public static class AuthPolicies
{
    // Browsing the library: listing, previews and downloads. Always needs a token: an account's, or a guest token.
    public const string CanRead = nameof(CanRead);

    // Guests (Auth:AllowGuests) read with a token of their own; accounts need Reader or Admin. Nobody reads without a
    // token, so the SPA always lands on the login page first.
    public static bool IsAllowedToRead(ClaimsPrincipal user, bool allowGuests) =>
        user.Identity?.IsAuthenticated == true
        && (user.IsInRole(RoleSeeder.ReaderRole)
            || user.IsInRole(RoleSeeder.AdminRole)
            || (allowGuests && user.IsInRole(RoleSeeder.GuestRole)));

    public static bool IsGuest(ClaimsPrincipal user) => user.IsInRole(RoleSeeder.GuestRole);

    // The identity behind a guest token. It belongs to no account in the database: each guest gets a random id, and
    // the only role is Guest.
    public static ClaimsPrincipal CreateGuestPrincipal() =>
        new(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, $"guest-{Guid.NewGuid():N}"),
                new Claim(ClaimTypes.Name, "guest"),
                new Claim(ClaimTypes.Role, RoleSeeder.GuestRole)
            ],
            IdentityConstants.BearerScheme,
            ClaimTypes.Name,
            ClaimTypes.Role));
}
