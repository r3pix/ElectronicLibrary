# Azure deployment

## Context

Everything runs locally under Aspire today. This plan puts it on Azure in two phases: first by hand, with `az` commands
(`docs/setup/azure-reczny-deploy.md`), to learn what each piece needs; then the same thing as Bicep plus a GitHub
Actions pipeline. Images go through our own Azure Container Registry and are tagged with a version (`1.1.0`).

**Decisions made:**
- **API** and **Functions** run as Azure Container Apps (ACA), from images in ACR.
- **SPA** goes to Azure Static Web Apps (Free): it is static files, so a container would only add cost.
- **Database:** Azure SQL Database on the free offer (serverless General Purpose, auto-pause).
- **Identity:** one user-assigned managed identity (`id-elib`) for both container apps. It pulls from ACR and reaches
  Blob Storage, queues and SQL, so no keys or passwords are stored. User-assigned rather than system-assigned because
  an app needs the identity *while it is being created*, to pull its first image.
- **Secrets** (the Drive API key and folder link) are Container Apps secrets in phase 1 and move to Key Vault in phase 2.
- **Region:** Poland Central for everything that runs there, West Europe for Static Web Apps (it isn't offered in
  Poland Central). Fall back to West Europe for all of it if a resource type is missing in Poland Central.

## Architecture

```
Browser ──> Static Web Apps (Angular)
   │
   └──HTTPS──> ca-elib-api (ACA, scale 0..2) ──┬──> Azure SQL (free, serverless)
                                               └──> Storage: assets container (SAS for the browser)
              ca-elib-functions (ACA, exactly 1) ──┬──> same SQL and Storage
                                                   └──> Google Drive API (link + API key)
ACR (Basic) ──images──> both container apps, pulled with id-elib
```

### Functions on ACA: one always-on replica, polling blob trigger

The timer (Drive sync) has to wake up on its own, which a scaled-to-zero container app doesn't do. The Functions app
therefore runs as a plain container app with exactly one replica and no ingress (nothing calls it over HTTP).

With an always-on replica the **polling** blob trigger (`AssetBlobTrigger_Polling`) handles uploads, so no Event Grid
subscription is needed. The Event Grid trigger stays in the code but stays idle without a subscription. This reverses the
earlier note that production disables polling; CLAUDE.md is updated with the code changes.

One replica of 0.5 vCPU / 1 GiB at the idle rate costs a few USD a month, mostly covered by ACA's monthly free grant.
If that changes, the alternative is a Functions Flex Consumption app (zip deploy, scales to zero with timers), which
gives up the container image for the Functions part.

### Cost (rough, low traffic)

| Resource | Monthly |
| --- | --- |
| ACR Basic | about 5 USD |
| ACA: API scaled to zero, Functions one idle replica | 0–5 USD (free grant: 180k vCPU-s, 360k GiB-s, 2M requests) |
| Azure SQL free offer | 0 (100k vCore-seconds and 32 GB per month, then auto-pause) |
| Storage (thumbnails and previews, ~300 MB) | < 1 USD |
| Static Web Apps Free | 0 |
| Log Analytics | 0–2 USD (first 5 GB per month free) |

## 0. Code changes before the first deployment (done)

All of these are in the repo. Both images build for `linux/amd64` on an Apple Silicon Mac, the API image starts, and the
sample score renders inside the Functions image (Ubuntu 24.04 base) exactly as on macOS: 1600×2520, ~400 KB.


1. **Dockerfiles** for `ElectronicLibrary.Api` (base `mcr.microsoft.com/dotnet/aspnet:10.0`) and
   `ElectronicLibrary.Functions` (base `mcr.microsoft.com/azure-functions/dotnet-isolated:4-dotnet-isolated10.0`,
   checked to exist), built from the repo root, plus a `.dockerignore` (client, tests, `bin`, `obj`).
   - Build stage `FROM --platform=$BUILDPLATFORM` with `dotnet publish -a $TARGETARCH`, so an `linux/amd64` image builds
     natively on an Apple Silicon Mac instead of under emulation.
   - PDF rendering: PDFtoImage depends on `bblanchon.PDFium.Linux` and `SkiaSharp.NativeAssets.Linux.NoDependencies`,
     so the natives come with the publish output. Verify by rendering one PDF inside the built Functions image.
2. **Cache the user delegation key** in `BlobStorageService`. Today every SAS calls `GetUserDelegationKeyAsync`, so a
   list of 574 assets makes 574 extra Storage calls per page load in Azure (locally the shared-key path hides this).
   A key valid for a few hours, cached as a singleton and renewed well before it expires, signs all SAS in between.
3. **Storage CORS** is set by the API at startup. In Azure that needs management rights on the account, which the
   identity should not have. Do it only against Azurite (connection string present); in Azure it is set once with
   `az storage cors add` (later in Bicep).
4. **SPA**:
   - `client/src/environments/environment.ts`: `apiBaseUrl` = the API's ACA URL, `googleClientId` = the Google client id.
   - `client/public/staticwebapp.config.json` with a `navigationFallback` to `index.html`, so deep links such as
     `/admin/users` don't 404 on Static Web Apps.
5. **CLAUDE.md**: production uses the polling blob trigger (see above); describe the Azure settings below.

## 1. Phase 1: manual deployment

Step by step in `docs/setup/azure-reczny-deploy.md`. In short:

1. Resource group, managed identity, ACR (identity gets `AcrPull`).
2. Storage account and `assets` container; identity gets `Storage Blob Data Owner` and `Storage Queue Data Contributor`
   (the Functions host keeps its locks and blob receipts in the same account).
3. SQL server with Microsoft Entra-only authentication (you as admin), free-offer database, the identity as a database
   user with `db_owner` (the API applies EF migrations at startup).
4. Container Apps environment (creates its Log Analytics workspace), Static Web App.
5. Tag the commit (`v1.1.0`), then build and push both images with `scripts/push-images.sh`.
6. Create both container apps with their settings and secrets (below).
7. Build and deploy the SPA; add its origin to Storage CORS, the API's `Cors:AllowedOrigins` and the Google OAuth
   client's JavaScript origins.

### Settings

API (`ca-elib-api`, ingress external, port 8080, replicas 0–2):

| Setting | Value |
| --- | --- |
| `ASPNETCORE_ENVIRONMENT` | `Production` |
| `AZURE_CLIENT_ID` | client id of `id-elib` (DefaultAzureCredential picks the user-assigned identity by it) |
| `ConnectionStrings__sqldb` | secret: `Server=tcp:<server>.database.windows.net,1433;Database=library;Authentication=Active Directory Managed Identity;User Id=<client id>;Encrypt=True;` |
| `Storage__BlobServiceUri` | `https://<account>.blob.core.windows.net` |
| `Cors__AllowedOrigins__0` | `https://<static web app host>` |
| `Auth__GoogleClientId` | the OAuth client id |
| `Auth__AdminEmails__0` | the first admin's email |
| `Auth__AllowGuests` | `true` |

Functions (`ca-elib-functions`, no ingress, exactly 1 replica, 0.5 vCPU / 1 GiB for PDF rendering):

| Setting | Value |
| --- | --- |
| `AZURE_CLIENT_ID`, `ConnectionStrings__sqldb`, `Storage__BlobServiceUri` | as for the API |
| `AzureWebJobsStorage__accountName` | storage account name |
| `AzureWebJobsStorage__credential` / `__clientId` | `managedidentity` / client id |
| `blobs__blobServiceUri` / `blobs__queueServiceUri` | `https://<account>.blob…` / `https://<account>.queue…` (the trigger's `Connection = "blobs"`) |
| `blobs__credential` / `blobs__clientId` | `managedidentity` / client id |
| `GoogleDrive__FolderUrl`, `GoogleDrive__ApiKey` | secrets |
| `GoogleDriveSyncSchedule` | `0 */15 * * * *` |

### Updating and rolling back

A release is a git tag `vMAJOR.MINOR.PATCH`; both images get the same version (`1.1.0`), and their
`org.opencontainers.image.revision` label holds the commit. `az containerapp update --image …:1.1.0` creates a new
revision. Rolling back is updating to the previous version (single revision mode). Versions are never reused and `latest`
is not deployed.

## 2. Phase 2: automation

1. **Bicep** in `infra/` describing everything from phase 1, with the Key Vault and secret references added, and
   Storage CORS, role assignments and the SQL firewall in code. `az deployment group create` must be idempotent
   against the resources made by hand (same names), so phase 1 resources are adopted rather than recreated.
   The SQL database user for the identity stays a one-off T-SQL step (Bicep can't create database users).
2. **GitHub Actions**, authenticated to Azure with OIDC (a federated credential on an app registration with
   `AcrPush` on the registry and `Contributor` on the resource group; no secrets in the repo):
   - on pull requests: build and test (`dotnet test`, `ng test`);
   - on a `v*` tag: build both images, tag them with the version, push to ACR, `az containerapp update` both apps,
     build the SPA and deploy it with the Static Web Apps deployment token (a GitHub secret);
   - infrastructure (`infra/**` changes): `az deployment group what-if`, then `create` after approval.
3. Optional: a custom domain on Static Web Apps (free certificate), and min replicas 1 for the API if the cold start
   (a few seconds, migrations included) bothers people.

## Open questions

- Custom domain for the library? (Needs the domain's DNS.)
- Backups: the SQL free offer keeps point-in-time restore for 7 days; enough? Thumbnails and previews can always be
  regenerated from Drive, so Storage needs no backup.
