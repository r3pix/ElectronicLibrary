using Microsoft.AspNetCore.Identity;

namespace ElectronicLibrary.Persistence.Seeder;

public static class RoleSeeder
{
    public const string AdminRole = "Admin";

    // Every account gets this on its first sign-in. Taking it away is how access is revoked.
    public const string ReaderRole = "Reader";

    // Only ever in guest tokens (AuthPolicies.CreateGuestPrincipal), never stored or assigned to an account.
    public const string GuestRole = "Guest";

    // The roles stored in the database and managed on the admin page.
    public static readonly IReadOnlyList<string> AllRoles = [ReaderRole, AdminRole];

    public static async Task SeedAsync(RoleManager<IdentityRole> roleManager)
    {
        foreach (var role in AllRoles)
        {
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new IdentityRole(role));
        }
    }
}
