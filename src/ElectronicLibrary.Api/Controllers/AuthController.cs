using System.Net;
using ElectronicLibrary.Api.Models;
using ElectronicLibrary.Application.Interfaces;
using ElectronicLibrary.Application.Models;
using ElectronicLibrary.Domain.Models;
using ElectronicLibrary.Persistence.Identity;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace ElectronicLibrary.Api.Controllers;

// Sign-in is Google only. Google proves who the user is; the roles in our database decide what they may do.
// Both endpoints answer with the same opaque bearer tokens MapIdentityApi used to issue ({ accessToken,
// refreshToken, expiresIn }), written by the Identity bearer handler on SignIn. MapIdentityApi itself is no longer
// mapped, since it would also expose password registration and login.
[ApiController]
[Route("api/[controller]")]
[AllowAnonymous]
public class AuthController(
    SignInManager<ApplicationUser> signInManager,
    IGoogleIdTokenValidator googleIdTokenValidator,
    ExternalUserProvisioner userProvisioner,
    IOptionsMonitor<BearerTokenOptions> bearerTokenOptions,
    AuthOptions authOptions,
    TimeProvider timeProvider) : ControllerBase
{
    // What the SPA needs before anyone signs in.
    [HttpGet("config")]
    [ProducesResponseType(typeof(Response<AuthConfigModel>), (int)HttpStatusCode.OK)]
    public ActionResult Config() =>
        Ok(new Response<AuthConfigModel>(new AuthConfigModel { AllowGuests = authOptions.AllowGuests }));

    // A token for browsing without a Google account. It carries only the Guest role and belongs to no stored account.
    [HttpPost("guest")]
    public ActionResult Guest()
    {
        if (!authOptions.AllowGuests)
            return Forbid(IdentityConstants.BearerScheme);

        return SignIn(AuthPolicies.CreateGuestPrincipal(), IdentityConstants.BearerScheme);
    }

    [HttpPost("google")]
    public async Task<ActionResult> Google([FromBody] GoogleLoginRequest request, CancellationToken ct)
    {
        var info = await googleIdTokenValidator.ValidateAsync(request.IdToken, ct);
        if (info is null)
            return Unauthorized();

        var user = await userProvisioner.ProvisionAsync(info);
        var principal = await signInManager.CreateUserPrincipalAsync(user);
        return SignIn(principal, IdentityConstants.BearerScheme);
    }

    // Same logic as MapIdentityApi's /refresh: the refresh token is only honoured while the user's security stamp is
    // unchanged, so changing someone's roles (UserAdministrationService) forces them to pick up the new ones.
    [HttpPost("refresh")]
    public async Task<ActionResult> Refresh([FromBody] RefreshRequest request)
    {
        var protector = bearerTokenOptions.Get(IdentityConstants.BearerScheme).RefreshTokenProtector;
        var ticket = protector.Unprotect(request.RefreshToken);

        if (ticket?.Properties.ExpiresUtc is not { } expiresUtc || timeProvider.GetUtcNow() >= expiresUtc)
            return Challenge(IdentityConstants.BearerScheme);

        // A guest has no account and so no security stamp; its refresh only depends on guests still being allowed.
        if (AuthPolicies.IsGuest(ticket.Principal))
        {
            return authOptions.AllowGuests
                ? SignIn(AuthPolicies.CreateGuestPrincipal(), IdentityConstants.BearerScheme)
                : Challenge(IdentityConstants.BearerScheme);
        }

        if (await signInManager.ValidateSecurityStampAsync(ticket.Principal) is not { } user)
            return Challenge(IdentityConstants.BearerScheme);

        var principal = await signInManager.CreateUserPrincipalAsync(user);
        return SignIn(principal, IdentityConstants.BearerScheme);
    }
}
