using ElectronicLibrary.Application.Models;
using ElectronicLibrary.Persistence.Seeder;
using Microsoft.AspNetCore.Identity;

namespace ElectronicLibrary.Persistence.Identity;

// Turns a verified external identity (Google) into our ApplicationUser. Google only proves who someone is; what they
// may do is decided here, by the roles stored in our database.
public class ExternalUserProvisioner(UserManager<ApplicationUser> userManager, AuthOptions options)
{
    public async Task<ApplicationUser> ProvisionAsync(ExternalUserInfo info)
    {
        var user = await userManager.FindByLoginAsync(info.Provider, info.Subject);
        var isNew = false;

        if (user is null)
        {
            // First Google sign-in. An account with the same email (e.g. one registered with a password before)
            // gets linked instead of duplicated; the validator only accepts verified emails, so this is safe.
            user = await userManager.FindByEmailAsync(info.Email);
            if (user is null)
            {
                user = new ApplicationUser { UserName = info.Email, Email = info.Email, EmailConfirmed = true };
                Check(await userManager.CreateAsync(user));
                isNew = true;
            }

            Check(await userManager.AddLoginAsync(user, new UserLoginInfo(info.Provider, info.Subject, info.Provider)));
        }

        await UpdateProfileAsync(user, info);

        // Only brand-new accounts get Reader. An existing account without it had its access taken away, and
        // signing in again must not give it back.
        if (isNew)
            Check(await userManager.AddToRoleAsync(user, RoleSeeder.ReaderRole));

        if (IsBootstrapAdmin(info.Email) && !await userManager.IsInRoleAsync(user, RoleSeeder.AdminRole))
            Check(await userManager.AddToRoleAsync(user, RoleSeeder.AdminRole));

        return user;
    }

    private async Task UpdateProfileAsync(ApplicationUser user, ExternalUserInfo info)
    {
        var changed = false;

        if (!string.Equals(user.Email, info.Email, StringComparison.OrdinalIgnoreCase))
        {
            Check(await userManager.SetEmailAsync(user, info.Email));
            Check(await userManager.SetUserNameAsync(user, info.Email));
            user.EmailConfirmed = true;
            changed = true;
        }

        if (!string.IsNullOrWhiteSpace(info.FirstName) && user.FirstName != info.FirstName)
        {
            user.FirstName = info.FirstName;
            changed = true;
        }

        if (!string.IsNullOrWhiteSpace(info.LastName) && user.LastName != info.LastName)
        {
            user.LastName = info.LastName;
            changed = true;
        }

        if (changed)
            Check(await userManager.UpdateAsync(user));
    }

    private bool IsBootstrapAdmin(string email) =>
        options.AdminEmails.Any(admin => string.Equals(admin.Trim(), email, StringComparison.OrdinalIgnoreCase));

    private static void Check(IdentityResult result)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException(string.Join("; ", result.Errors.Select(e => e.Description)));
    }
}
