using ElectronicLibrary.Persistence.Seeder;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ElectronicLibrary.Persistence.Identity;

public record UserWithRoles(string Id, string Email, string FirstName, string LastName, IReadOnlyList<string> Roles);

// Admin-only management of who may do what. The same data can be edited directly in AspNetUserRoles.
public class UserAdministrationService(UserManager<ApplicationUser> userManager)
{
    public const string UnknownRoleErrorCode = "UnknownRole";
    public const string OwnAdminRoleErrorCode = "OwnAdminRole";

    public async Task<List<UserWithRoles>> ListAsync(CancellationToken ct = default)
    {
        var users = await userManager.Users.OrderBy(u => u.Email).ToListAsync(ct);

        var result = new List<UserWithRoles>(users.Count);
        foreach (var user in users)
        {
            var roles = await userManager.GetRolesAsync(user);
            result.Add(new UserWithRoles(user.Id, user.Email ?? string.Empty, user.FirstName, user.LastName,
                roles.Order().ToList()));
        }

        return result;
    }

    public async Task<UserWithRoles> SetRolesAsync(string userId, IReadOnlyCollection<string> roles, string currentUserId)
    {
        var unknown = roles.Except(RoleSeeder.AllRoles).ToList();
        if (unknown.Count > 0)
            throw Invalid(UnknownRoleErrorCode, $"Unknown role(s): {string.Join(", ", unknown)}.");

        var user = await userManager.FindByIdAsync(userId)
            ?? throw new KeyNotFoundException($"User '{userId}' was not found.");

        // Without this an admin could lock everyone out, themselves included.
        if (userId == currentUserId && !roles.Contains(RoleSeeder.AdminRole))
            throw Invalid(OwnAdminRoleErrorCode, "You can't remove the Admin role from yourself.");

        var current = await userManager.GetRolesAsync(user);
        Check(await userManager.RemoveFromRolesAsync(user, current.Except(roles)));
        Check(await userManager.AddToRolesAsync(user, roles.Except(current)));

        // Invalidates the user's refresh token, so a removed role can't be kept alive by refreshing. The current
        // access token stays valid until it expires (an hour by default).
        Check(await userManager.UpdateSecurityStampAsync(user));

        return new UserWithRoles(user.Id, user.Email ?? string.Empty, user.FirstName, user.LastName,
            roles.Distinct().Order().ToList());
    }

    private static ValidationException Invalid(string code, string message) =>
        new([new ValidationFailure("Roles", message) { ErrorCode = code }]);

    private static void Check(IdentityResult result)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException(string.Join("; ", result.Errors.Select(e => e.Description)));
    }
}
