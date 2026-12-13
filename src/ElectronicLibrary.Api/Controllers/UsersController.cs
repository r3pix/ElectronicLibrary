using System.Net;
using ElectronicLibrary.Api.Models;
using ElectronicLibrary.Domain.Models;
using ElectronicLibrary.Persistence.Identity;
using ElectronicLibrary.Persistence.Seeder;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace ElectronicLibrary.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class UsersController(
    UserManager<ApplicationUser> userManager,
    UserAdministrationService userAdministration) : ControllerBase
{
    [HttpGet("me")]
    [ProducesResponseType(typeof(Response<CurrentUserModel>), (int)HttpStatusCode.OK)]
    public async Task<ActionResult> Me()
    {
        // A guest token has no account behind it.
        if (AuthPolicies.IsGuest(User))
            return Ok(new Response<CurrentUserModel>(new CurrentUserModel { Roles = [RoleSeeder.GuestRole] }));

        var user = await userManager.GetUserAsync(User);
        if (user is null)
            return Unauthorized();

        var roles = await userManager.GetRolesAsync(user);

        return Ok(new Response<CurrentUserModel>(new CurrentUserModel
        {
            Email = user.Email ?? string.Empty,
            FirstName = user.FirstName,
            LastName = user.LastName,
            Roles = roles.ToList()
        }));
    }

    [HttpGet]
    [Authorize(Roles = RoleSeeder.AdminRole)]
    [ProducesResponseType(typeof(Response<List<UserWithRoles>>), (int)HttpStatusCode.OK)]
    public async Task<ActionResult> GetAll(CancellationToken ct) =>
        Ok(new Response<List<UserWithRoles>>(await userAdministration.ListAsync(ct)));

    [HttpPut("{id}/roles")]
    [Authorize(Roles = RoleSeeder.AdminRole)]
    [ProducesResponseType(typeof(Response<UserWithRoles>), (int)HttpStatusCode.OK)]
    public async Task<ActionResult> SetRoles([FromRoute] string id, [FromBody] SetUserRolesRequest request) =>
        Ok(new Response<UserWithRoles>(
            await userAdministration.SetRolesAsync(id, request.Roles, userManager.GetUserId(User)!)));
}
