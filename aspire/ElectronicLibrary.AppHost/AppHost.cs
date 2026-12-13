var builder = DistributedApplication.CreateBuilder(args);

// The data volume keeps blobs (uploads, thumbnails) across AppHost restarts, as the SQL volume keeps the rows that
// point at them. Without it every restart starts with an empty Azurite while the database still lists the files.
var storage = builder.AddAzureStorage("storage")
    .RunAsEmulator(emulator => emulator.WithDataVolume());

var blobs = storage.AddBlobs("blobs");

var sql = builder.AddSqlServer("sql")
    .WithDataVolume()
    .AddDatabase("sqldb");

// Pinned to the API's "https" profile (https://localhost:7120), which the SPA's environment.development.ts points at.
// Otherwise Aspire follows the AppHost's own profile, and starting the AppHost with "http" (e.g. Rider's default
// run configuration) leaves the API on http://localhost:5168 only, where the SPA can't reach it.
var api = builder.AddProject<Projects.ElectronicLibrary_Api>("api", launchProfileName: "https")
    .WithReference(blobs)
    .WithReference(sql)
    .WaitFor(sql);

// Google sign-in. Both come from the AppHost's user secrets, so nothing user-specific is committed:
//   dotnet user-secrets set "Auth:GoogleClientId" "<client id>.apps.googleusercontent.com" --project aspire/ElectronicLibrary.AppHost
//   dotnet user-secrets set "Auth:AdminEmails:0" "you@gmail.com" --project aspire/ElectronicLibrary.AppHost
// The SPA needs the same client id in client/src/environments/environment.ts.
if (builder.Configuration["Auth:GoogleClientId"] is { Length: > 0 } googleClientId)
    api.WithEnvironment("Auth__GoogleClientId", googleClientId);

foreach (var adminEmail in builder.Configuration.GetSection("Auth:AdminEmails").GetChildren())
    api.WithEnvironment($"Auth__AdminEmails__{adminEmail.Key}", adminEmail.Value);

var functions = builder.AddAzureFunctionsProject<Projects.ElectronicLibrary_Functions>("functions")
    .WithReference(blobs)
    .WithReference(sql)
    .WaitFor(sql)
    .WithEnvironment("GoogleDriveSyncSchedule", "0 */2 * * * *");

// Google Drive sheet music sync, through the folder's share link. Both values come from the AppHost's user secrets
// (the link carries the folder's resource key, so it stays out of the repo). Without them the sync logs a warning and
// does nothing. See docs/setup/google.md.
//   dotnet user-secrets set "GoogleDrive:FolderUrl" "https://drive.google.com/drive/folders/...?resourcekey=..." --project aspire/ElectronicLibrary.AppHost
//   dotnet user-secrets set "GoogleDrive:ApiKey" "<api key>" --project aspire/ElectronicLibrary.AppHost
foreach (var setting in new[] { "FolderUrl", "ApiKey" })
{
    if (builder.Configuration[$"GoogleDrive:{setting}"] is { Length: > 0 } value)
        functions.WithEnvironment($"GoogleDrive__{setting}", value);
}

builder.Build().Run();
