using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using ElectronicLibrary.Application.Extensions;
using ElectronicLibrary.Application.Interfaces;
using ElectronicLibrary.Application.Models;
using ElectronicLibrary.Infrastructure.Extensions;
using ElectronicLibrary.Infrastructure.Middlewares;
using ElectronicLibrary.Infrastructure.Models;
using ElectronicLibrary.Infrastructure.Services;
using ElectronicLibrary.Persistence;
using ElectronicLibrary.Persistence.Extensions;
using ElectronicLibrary.Persistence.Identity;
using ElectronicLibrary.Persistence.Seeder;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddApplicationServices(builder.Configuration);
builder.Services.AddPersistenceServices(builder.Configuration);
builder.Services
    .AddConfigurationModels(builder.Configuration)
    .AddInfrastructureServices()
    .AddCustomCors(builder.Configuration);

// Google sign-in (AuthController). Only the API signs users in, so this isn't part of the shared extensions.
var authOptions = builder.Configuration.GetSection("Auth").Get<AuthOptions>() ?? new AuthOptions();

builder.Services.AddAuthorization(options =>
    options.AddPolicy(AuthPolicies.CanRead, policy => policy
        .RequireAuthenticatedUser()
        .RequireAssertion(context => AuthPolicies.IsAllowedToRead(context.User, authOptions.AllowGuests))));
builder.Services.AddSingleton(authOptions);
builder.Services.AddSingleton<IGoogleIdTokenValidator, GoogleIdTokenValidator>();
builder.Services.AddScoped<ExternalUserProvisioner>();
builder.Services.AddScoped<UserAdministrationService>();
builder.Services.TryAddSingleton(TimeProvider.System);

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    await db.Database.MigrateAsync();

    var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
    await RoleSeeder.SeedAsync(roleManager);

    var blobServiceClient = scope.ServiceProvider.GetRequiredService<BlobServiceClient>();
    var storageOptions = scope.ServiceProvider.GetRequiredService<StorageOptions>();

    // Minting a SAS for a blob doesn't create its container — without this, the client's direct PUT
    // 404s with "The specified container does not exist."
    await blobServiceClient.GetBlobContainerClient(storageOptions.ContainerName).CreateIfNotExistsAsync();

    // The SPA PUTs uploads directly to the blob, so the storage account itself (not just the Api)
    // needs CORS rules permitting the configured origins. Only against Azurite (connection string): in Azure the
    // managed identity has data access but not the right to change account settings, and CORS is set once with
    // `az storage cors add` (docs/setup/azure-reczny-deploy.md).
    var corsOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
    if (corsOrigins.Length > 0 && !string.IsNullOrEmpty(storageOptions.ConnectionString))
    {
        var properties = await blobServiceClient.GetPropertiesAsync();
        properties.Value.Cors =
        [
            new BlobCorsRule
            {
                AllowedOrigins = string.Join(",", corsOrigins),
                AllowedMethods = "GET,PUT,HEAD,OPTIONS",
                AllowedHeaders = "*",
                ExposedHeaders = "*",
                MaxAgeInSeconds = 3600
            }
        ];
        await blobServiceClient.SetPropertiesAsync(properties.Value);
    }
}

app.MapDefaultEndpoints();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseMiddleware<ExceptionHandlingMiddleware>();

app.UseHttpsRedirection();
app.UseCors("Default");

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();
