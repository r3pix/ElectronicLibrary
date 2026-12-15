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

`ngx-toastr` has no release for Angular 22 yet, so `package.json` has an `overrides` entry that lets it use the
project's Angular; drop it once a compatible version is out.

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
  does not fire against Azurite, so local dev uses polling. In Azure the Functions container app runs exactly one
  always-on replica (the Drive sync timer needs it), so polling is used there too and no Event Grid subscription
  exists; the Event Grid trigger stays idle. Delivery is at-least-once, so processing must stay
  idempotent (the `Ready` check and the unique `BlobName` index handle this).
- Both triggers use `Connection = "blobs"`. Do not use `AzureWebJobsStorage`: that is a separate account for the
  Functions host, and the trigger would silently watch an empty container.
- Everything lives in one `assets` container. `AssetProcessor.ResolveType` maps prefixes to types and ignores anything
  else, including `thumbnails/` and `previews/` (so generated images don't retrigger processing) and `recordings/`. Recordings are
  not processed yet, which is why `UPLOADABLE_ASSET_TYPES` in the client omits them. Scores are not uploadable either
  (they come from the Google Drive sync below), and `CreateAssetUploadSasCommandValidator` rejects `AssetType.Score`. A new type needs changes in
  `BlobStorageService.PrefixFor`, `ResolveType`, and the client's asset model and i18n files.
- SAS signing has two paths in `BlobStorageService`: shared key for Azurite (it has no AAD) and user delegation key
  (managed identity) for real Azure. Which one runs depends on whether a connection string is configured. The user
  delegation key is cached by the singleton `UserDelegationKeyProvider` (6 hours, renewed an hour early), since a list
  signs one SAS per thumbnail.
- The Functions worker reads the connection from the bare `blobs` setting, while the API reads `ConnectionStrings:blobs`;
  `AddConfigurationModels` checks both.

### Google Drive sheet music sync

The scanned sheet music stays on Google Drive. `GoogleDriveSyncTrigger` (timer, schedule from the
`GoogleDriveSyncSchedule` app setting, which must be set or the host can't index it) calls `DriveSyncService`, which
lists the whole folder tree and keeps one `Asset` row per file (`Source = GoogleDrive`, `ExternalId` = Drive file id,
`BlobName` null). Each file gets Drive's thumbnail (`thumbnails/gdrive/<fileId>`, for the list) and a 1600px JPEG
render of its first page (`previews/gdrive/<fileId>`, fetched on demand through `GET /api/assets/{id}/preview-sas`),
at most `GoogleDrive:MaxThumbnailsPerRun` files per run. Rows whose images are missing from storage, or come from an
older `DriveSyncService.CurrentRenderVersion`, are redone automatically; bump that constant after changing the rendering.
A file gone from Drive gets its row soft-deleted and its thumbnail removed. Access is through the folder's share link,
with no Google account: `GoogleDriveClient` sends GET requests with an API key (`X-Goog-Api-Key`) and the resource keys
of the folders on the way down (`X-Goog-Drive-Resource-Keys`). The app never changes anything on Drive, users can't
delete Drive assets in the app, and the client links to `externalUrl` instead of downloading. Without
`GoogleDrive:FolderUrl` and `GoogleDrive:ApiKey` the sync does nothing; locally both come from the AppHost's user
secrets. Design: `docs/plans/google-drive-sheet-music-sync.md`; setup: `docs/setup/google.md`.

### API startup

`Api/Program.cs` applies EF migrations, seeds the `Reader` and `Admin` roles, creates the blob container, and, against
Azurite only, sets CORS rules on the storage account itself (needed for the browser's direct `PUT`). In Azure the
managed identity may not change account settings, so CORS is set with `az storage cors add`. Functions does none of this.

### Deployment

Azure Container Apps for the API and Functions (images from ACR, tagged with the version), Static Web Apps for the
SPA, Azure SQL (free offer) and one user-assigned managed identity for everything. Plan: `docs/plans/azure-deployment.md`;
manual steps: `docs/setup/azure-reczny-deploy.md`. Images are built from the repo root with
`src/ElectronicLibrary.Api/Dockerfile` and `src/ElectronicLibrary.Functions/Dockerfile` (`docker buildx build
--platform linux/amd64`, cross-published, so they build natively on Apple Silicon). A release is a git tag `vX.Y.Z` on a
commit; `scripts/push-images.sh` builds both images from it and pushes them as `X.Y.Z` (the commit is in the image
labels). `client/public/staticwebapp.config.json`
makes deep links work on Static Web Apps.

### Sign-in and roles

Sign-in is Google only; there is no registration or password login, and `MapIdentityApi` is not mapped (it would expose
both). The SPA gets a Google ID token from Google Identity Services and posts it to `POST /api/auth/google`.
`GoogleIdTokenValidator` checks it against `Auth:GoogleClientId` and requires a verified email, then
`ExternalUserProvisioner` finds the user by Google subject (or links an existing account by email) and the API answers
with the same opaque Identity bearer tokens as before. `POST /api/auth/refresh` is a copy of MapIdentityApi's refresh.

- Google only proves identity; roles live in `AspNetUserRoles`. A new account gets `Reader`.
- Reading assets (list, previews, downloads) uses the `AuthPolicies.CanRead` policy, which always needs a token: an
  account with `Reader` or `Admin`, or a guest token. Removing `Reader` revokes an account's access, and signing in
  again does not give it back. Uploads, deletes and the users page always need `Admin`.
- Guests: with `Auth:AllowGuests` (default `true`, read by the SPA from `GET /api/auth/config`) the login page offers
  "browse as a guest", which calls `POST /api/auth/guest`. That token carries only the `Guest` role
  (`AuthPolicies.CreateGuestPrincipal`, no account in the database, never assignable on the admin page); `/refresh`
  renews it while guests are allowed, and `/api/users/me` answers it with `roles: ["Guest"]`. Turning the flag off
  stops new guest tokens, their refresh, and reading with existing ones.
- `Auth:AdminEmails` gets `Admin` on sign-in (bootstrap). Otherwise roles are changed on the admin page
  (`/admin/users`, `UserAdministrationService`) or directly in the database. Changing roles updates the security stamp,
  so the refresh token stops working; the current access token stays valid until it expires (1 hour).
- Locally, `Auth:GoogleClientId` and `Auth:AdminEmails` come from the AppHost's user secrets. The SPA needs the same
  client id in `client/src/environments/environment.development.ts`. Setup: `docs/setup/google.md`.

### Song lists

`SongList` (name, `IsPublic`, `OwnerId` = the account's id) holds scores through `SongListItem`; only `AssetType.Score` is
accepted. The rules are in `SongListRules`: a private list exists only for its owner (404 for anyone else, admins
included), a public one is visible to everybody who passes `CanRead`, guests too. Every account can edit a public list
(`CanEdit`: songs, order, name); deleting a list and changing its visibility is for the owner, and for admins on public
lists (`CanManage`). Guests can't create or edit lists. `SongListItem` has a query filter on both ends, so a
song whose Drive file disappears is hidden from its lists and comes back if the sync revives the asset. Songs are shown by
`SongListItem.Order`; new ones go to the end, and dragging rows on the list page saves the whole visible order through
`PUT /api/songlists/changeOrder`.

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
  `ExceptionHandlingMiddleware` maps `ValidationException` to 400, `KeyNotFoundException` to 404,
  `ForbiddenException` to 403, and anything else to 500.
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

- Auth uses opaque Identity tokens kept in `localStorage`, obtained by exchanging a Google ID token
  (`GoogleIdentityService` loads Google's script and renders its button). `authInterceptor` adds the bearer token only to API URLs and
  shares one in-flight refresh across concurrent 401s through module-level state.
- `provideAppInitializer` loads the current user before guards run. Until then (seconds, when the API has scaled to zero)
  the static loading screen in `index.html` is shown; it has its own texts, since translations aren't loaded yet.
- UI strings go through `ngx-translate`; add keys to both `client/public/i18n/en.json` and `pl.json`.
- Responsive breakpoints: phones below 600px, tablets up to 1024px. `LayoutService` exposes them to templates (table
  columns, the toolbar's mobile menu); pure styling uses the same widths in SCSS media queries.
- In development the client calls `https://localhost:7120`, and the API allows CORS from `http://localhost:4200`
  (`appsettings.Development.json`). These have to stay in sync. The production `apiBaseUrl` is still empty.

## Tests

`tests/ElectronicLibrary.Tests` uses xUnit, FluentAssertions, and NSubstitute. Repository tests use the EF Core
InMemory provider. Handlers are tested against substituted interfaces.

## Configuration

Connection strings (`sqldb`, `blobs`) are injected by Aspire locally, so running the API on its own fails at startup
unless they are set manually. MediatR and AutoMapper license keys (`Licensing:*`) are optional; without them, the only
effect is a startup warning.
