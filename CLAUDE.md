# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Commands

Backend (run from the repo root; requires the .NET 10 SDK, and Docker for Aspire):

```bash
dotnet build ElectronicLibrary.slnx
dotnet run --project aspire/ElectronicLibrary.AppHost     # API + Functions + Azurite + SQL Server
dotnet test tests/ElectronicLibrary.Tests
dotnet test tests/ElectronicLibrary.Tests --filter "FullyQualifiedName~RepositorySoftDeleteTests"

# Migrations: the design-time factory lives in Persistence, so it is also the startup project.
dotnet ef migrations add <Name> --project src/ElectronicLibrary.Persistence
```

Frontend (run from `client/`; Aspire does not start it):

```bash
npm install
npm start                                                  # ng serve on :4200
npm run build
npx ng test --watch=false                                  # Vitest + jsdom
npx ng test --watch=false --include src/app/core/guards/auth.guard.spec.ts
```

On Node 25+, Node's built-in `localStorage` shadows jsdom's and every spec touching it fails with
`Cannot read properties of undefined`. Prefix the test command with `NODE_OPTIONS=--no-webstorage`.

There is no lint script. Prettier is configured in `client/.prettierrc` but has no npm script.

## Architecture

Clean-architecture layout: `Domain` <- `Application` <- `Infrastructure` / `Persistence` <- `Api` / `Functions`.
`Application` holds the interfaces (`IAssetRepository`, `IBlobStorageService`, ...) and has no EF Core or Azure
dependencies. Both hosts compose the same `AddApplicationServices` / `AddPersistenceServices` /
`AddConfigurationModels` + `AddInfrastructureServices` extensions, so a new service is usually registered once
and is available to both.

### Asset lifecycle (spans API, client, storage, and Functions)

1. `POST /api/uploads/sas` (`CreateAssetUploadSasCommandHandler`) mints a write SAS and creates a `Pending` `Asset`
   row keyed by a unique `BlobName` (`<prefix>/<guid>-<filename>`).
2. The SPA `PUT`s directly to Blob Storage (`AssetsService.uploadToBlob`). Files never pass through the API.
3. A blob trigger calls `IAssetProcessor.ProcessAsync`, which fills in content type, size, and a thumbnail, then sets
   `Ready`. A file dropped directly into the container gets a new row instead.

Things to keep in mind when changing this flow:

- `AssetBlobTrigger_EventGrid` and `AssetBlobTrigger_Polling` are thin wrappers over the same processor. Event Grid
  does not fire against Azurite, so local dev uses polling; production disables it with the
  `AzureWebJobs.AssetBlobTrigger_Polling.Disabled` app setting. Delivery is at-least-once, so processing must stay
  idempotent (the `Ready` check and the unique `BlobName` index handle this).
- Both triggers use `Connection = "blobs"`. Do not use `AzureWebJobsStorage`: that is a separate account for the
  Functions host, and the trigger would silently watch an empty container.
- Everything lives in one `assets` container. `AssetProcessor.ResolveType` maps prefixes to types and ignores anything
  else, including `thumbnails/` (so generated thumbnails don't retrigger processing) and `recordings/`. Recordings are
  not processed yet, which is why `UPLOADABLE_ASSET_TYPES` in the client omits them. A new type needs changes in
  `BlobStorageService.PrefixFor`, `ResolveType`, and the client's asset model and i18n files.
- SAS signing has two paths in `BlobStorageService`: shared key for Azurite (it has no AAD) and user delegation key
  (managed identity) for real Azure. Which one runs depends on whether a connection string is configured.
- The Functions worker reads the connection from the bare `blobs` setting, while the API reads `ConnectionStrings:blobs`;
  `AddConfigurationModels` checks both.

### API startup

`Api/Program.cs` applies EF migrations, seeds the `Admin` role, creates the blob container, and sets CORS rules on the
storage account itself (needed for the browser's direct `PUT`). Functions does none of this. No code assigns the
`Admin` role to a user, so it has to be granted directly in the database to test admin flows.

### Request conventions

- Controllers extend `BaseController` and contain no logic. Each action is an expression-bodied one-liner that wraps
  `_mediator.Send` in a lambda and passes it to the helper matching the desired status code: `ExecuteQuery` (200),
  `ExecuteCommand` (202), or `ExecuteCommandWithResult` (202). The request is bound directly to the query or command
  type (`[FromQuery]`, `[FromRoute]`), or mapped from a request model when it comes from the body:

  ```csharp
  [HttpGet]
  [ProducesResponseType(typeof(Response<List<AssetModel>>), (int)HttpStatusCode.OK)]
  public async Task<ActionResult> GetAll([FromQuery] GetAssetsQuery query) =>
      await ExecuteQuery(async () => await _mediator.Send(query));
  ```
- CQRS features live in `Application/CQRS/<Feature>/{Commands,Queries}/<Name>/`, with the request, handler, and
  optional validator as separate files. Validators are discovered from the assembly and run by `ValidationBehavior`.
- Handlers return `Response<T>`, and the client unwraps `.result`. Errors are thrown, not returned:
  `ExceptionHandlingMiddleware` maps `ValidationException` to 400, `KeyNotFoundException` to 404, and anything else
  to 500.
- Enums are serialized as numbers (no `JsonStringEnumConverter`), so the TypeScript enums in
  `client/src/app/core/models/asset.model.ts` must match the C# ordinals.

### Persistence

- Entities with a key extend `BaseEntity<TKey>`, which makes them `ISoftDeletable`. `Repository.DeleteAsync` sets
  `IsActive = false`, and `BaseEntityConfiguration` applies a global query filter. Use `IgnoreQueryFilters()` to see
  deleted rows. The unique `BlobName` index still covers them.
- `ApplicationDbContext.SaveChangesAsync` stamps audit fields, using `"Azure Function"` as the email when there is no
  HTTP user. `SaveChangesAsyncWithoutUser` skips stamping.
- `AddScoped<IUserClaimsPrincipalFactory<...>>` must stay after `AddIdentityApiEndpoints`, because it overrides the
  default that call registers.

### Client

Angular 22 with lazy-loaded routes, organized as `core/` (services, guards, interceptor, models), `features/`
(routed pages), and `shared/` (dialogs).

- Auth uses opaque Identity tokens kept in `localStorage`. `authInterceptor` adds the bearer token only to API URLs and
  shares one in-flight refresh across concurrent 401s through module-level state.
- `provideAppInitializer` loads the current user before guards run.
- UI strings go through `ngx-translate`; add keys to both `client/public/i18n/en.json` and `pl.json`.
- In development the client calls `https://localhost:7120`, and the API allows CORS from `http://localhost:4200`
  (`appsettings.Development.json`). These have to stay in sync. The production `apiBaseUrl` is still empty.

## Tests

`tests/ElectronicLibrary.Tests` uses xUnit, FluentAssertions, and NSubstitute. Repository tests use the EF Core
InMemory provider. Handlers are tested against substituted interfaces.

## Configuration

Connection strings (`sqldb`, `blobs`) are injected by Aspire locally, so running the API on its own fails at startup
unless they are set manually. MediatR and AutoMapper license keys (`Licensing:*`) are optional; without them, the only
effect is a startup warning.
