using ElectronicLibrary.Application.Interfaces;
using ElectronicLibrary.Persistence;
using ElectronicLibrary.Persistence.Identity;
using ElectronicLibrary.Persistence.Seeder;
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace ElectronicLibrary.Tests.Identity;

// A real UserManager over the EF Core InMemory provider, with the roles seeded as at API startup.
public sealed class IdentityTestHost : IAsyncDisposable
{
    private readonly ServiceProvider _provider;
    private readonly AsyncServiceScope _scope;

    private IdentityTestHost(ServiceProvider provider)
    {
        _provider = provider;
        _scope = provider.CreateAsyncScope();
    }

    public UserManager<ApplicationUser> UserManager => _scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

    public static async Task<IdentityTestHost> CreateAsync()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(Substitute.For<ICurrentUserService>());
        var databaseName = Guid.NewGuid().ToString();
        services.AddDbContext<ApplicationDbContext>(options => options.UseInMemoryDatabase(databaseName));
        services.AddIdentityCore<ApplicationUser>()
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>();

        var host = new IdentityTestHost(services.BuildServiceProvider());
        await RoleSeeder.SeedAsync(host._scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>());
        return host;
    }

    public async Task<ApplicationUser> CreateUserAsync(string email, params string[] roles)
    {
        var user = new ApplicationUser { UserName = email, Email = email };
        (await UserManager.CreateAsync(user)).Succeeded.Should().BeTrue();
        if (roles.Length > 0)
            (await UserManager.AddToRolesAsync(user, roles)).Succeeded.Should().BeTrue();
        return user;
    }

    public async ValueTask DisposeAsync()
    {
        await _scope.DisposeAsync();
        await _provider.DisposeAsync();
    }
}
