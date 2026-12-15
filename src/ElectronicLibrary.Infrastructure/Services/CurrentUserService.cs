using System.Security.Claims;
using ElectronicLibrary.Application.Interfaces;
using Microsoft.AspNetCore.Http;

namespace ElectronicLibrary.Infrastructure.Services;

public class CurrentUserService(IHttpContextAccessor httpContextAccessor) : ICurrentUserService
{
    private ClaimsPrincipal? User => httpContextAccessor.HttpContext?.User;

    public string? Email => User?.FindFirstValue(ClaimTypes.Email);
    public string? UserId => User?.FindFirstValue(ClaimTypes.NameIdentifier);
    public bool IsAdmin => User?.IsInRole("Admin") ?? false;
    public bool IsGuest => User?.IsInRole("Guest") ?? false;
}
