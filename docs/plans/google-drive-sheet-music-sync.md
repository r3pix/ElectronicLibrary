# Google Drive sheet music sync (index only)

## Context

The existing sheet music scans live in a Google Drive folder with one subfolder per letter
(shared as "anyone with the link can view", with a resource key in the link). People already add scans there,
so Drive stays the source of truth. The library only indexes it: a timer-triggered function lists the folder tree,
keeps an `Asset` row per file in sync, and caches a thumbnail in Blob Storage. The files themselves stay on Drive and
users open them through Drive's own link.

**Decisions made:**
- Index only, no copy of the files in Blob Storage. If serving from Drive turns out to be a problem (quotas, viewer UX,
  sharing changes), switch to the mirror variant described in the last section. The data model below already allows
  for it.
- Drive is the source of truth for these assets: adding, renaming and deleting happens on Drive. The app cannot delete
  a Drive-backed asset.
- Every Drive file is an `AssetType.Score`.
- Thumbnails are copied into the `assets` container under `thumbnails/gdrive/`, so the list view works the same as for
  uploaded assets.

- Scores can no longer be uploaded through the app: `CreateAssetUploadSasCommandValidator` rejects `AssetType.Score`,
  and the client's upload dialog no longer offers it (it points to the Drive folder instead). Scores uploaded before
  this change stay in Blob Storage and in the list. `AssetProcessor` still handles the `scores/` prefix, which the
  mirror variant would reuse.

## 1. Preflight (before writing code)

1. In a Google Cloud project, enable the Google Drive API and create an API key restricted to it (see
   `docs/setup/google.md`). Access to the folder itself comes from its share link; no service account is used.
2. Run the sync once (or a one-off listing) and record:
   - the number of files and folders, and how deep the tree goes below the letter folders;
   - the MIME types present (PDF, images, MusicXML, Google-native documents with no `md5Checksum` or `size`,
     shortcuts);
   - whether `thumbnailLink` is filled in for the PDFs, and whether it can be fetched without signing in;
   - whether `webViewLink` already carries the `resourcekey` parameter, and whether it opens for a signed-out user.

The numbers decide the sync interval and the per-run thumbnail cap below. A few thousand files is about one Drive API
call per 1000 files per folder, so a full listing every 15 minutes costs nothing.

## 2. Domain and persistence

- `Domain/Enums/AssetSource.cs`: `Blob = 0, GoogleDrive = 1`. Existing rows become `Blob`.
- `Asset` and `AssetModel`:
  - `Source` (`AssetSource`);
  - `ExternalId` (`string?`, the Drive file id);
  - `ExternalUrl` (`string?`, `webViewLink` as Drive returns it);
  - `ExternalChecksum` (`string?`, `md5Checksum`, falling back to `modifiedTime` for files without one);
  - `Folder` (`string?`, the path below the root folder, e.g. `A` or `A/Chopin`).
- `BlobName` becomes nullable: a Drive-backed asset has no blob until the mirror variant exists.
  - `AssetConfiguration`: drop `IsRequired()` from `BlobName`. EF Core on SQL Server adds the
    `[BlobName] IS NOT NULL` filter to the unique index on its own; check the generated migration.
  - `ExternalId`: `HasMaxLength(128)`, unique index filtered on `[ExternalId] IS NOT NULL`. Like `BlobName`, the
    index also covers soft-deleted rows.
  - `ExternalUrl`: `HasMaxLength(2048)`. `ExternalChecksum`: `HasMaxLength(64)`. `Folder`: `HasMaxLength(512)`.
- Migration: `dotnet ef migrations add AddGoogleDriveSource --project src/ElectronicLibrary.Persistence`.
- Code that assumes a blob: `GetAssetDownloadSasQueryHandler` (see section 5) and the client's
  `asset.title || asset.blobName` fallback.
- `IAssetRepository` / `AssetRepository`: `GetBySourceIncludingDeletedAsync(AssetSource source, ct)`, using
  `IgnoreQueryFilters()` so a file that comes back on Drive revives its old row instead of hitting the unique index.

## 3. Google Drive client

Access goes through the folder's share link, the same way a person with the link sees it: no Google account and no
service account. Requests carry an API key, which only identifies the app to Google (and its quota), plus the resource
keys of the folders on the way down, since the folder was shared by link before 2021.

`Application/Interfaces/IGoogleDriveClient.cs`, so the sync logic can be tested without Google:

```csharp
public interface IGoogleDriveClient
{
    IAsyncEnumerable<DriveFileInfo> ListFilesRecursiveAsync(DriveFolderLink root, CancellationToken ct = default);
    Task<DriveThumbnail?> DownloadThumbnailAsync(DriveFileInfo file, int size, CancellationToken ct = default);
    Task<Stream> DownloadContentAsync(DriveFileInfo file, CancellationToken ct = default);
}
```

- `DriveFolderLink.TryParse` reads the folder id and `resourcekey` from the share link (or takes a bare id).
- `DriveFileInfo.ResourceKeys` is the `X-Goog-Drive-Resource-Keys` header value for that file: `<id>/<key>` pairs for
  the root, every folder below it, and the file itself, for those that have a key.

`Infrastructure/Services/GoogleDriveClient.cs` is plain REST over a typed `HttpClient` (Drive API v3), not the Google
SDK, so the headers are explicit and the client can be tested with a fake handler:
- Sends only GET requests. The API key goes in the `X-Goog-Api-Key` header, not `?key=`, so it stays out of logged URLs.
- Walks the tree breadth-first, one `files.list` per folder:
  `q = "'<id>' in parents and trashed = false"`, `pageSize = 1000`, and only the fields `DriveFileInfo` needs
  (including `resourceKey`). Folders are queued with their accumulated resource keys. Shortcuts and Google-native
  documents are skipped and logged.
- `webViewLink` gets `resourcekey=` appended when the file has a key and the link lacks it, so the link works for
  people who only reach the file through the shared folder.
- `DownloadThumbnailAsync` swaps the `=s220` size suffix of `thumbnailLink` for `=s{size}` and fetches it without the
  key (it is a pre-signed URL on another host). It returns `null` when Drive won't serve it, and the sync then renders
  the PDF itself (`DownloadContentAsync`, `alt=media` with the resource keys).
- A non-success answer from the API throws with Drive's error body (API not enabled, bad key, missing resource key),
  which ends the run before anything is removed.

`Infrastructure/Models/GoogleDriveOptions.cs`, bound in `AddConfigurationModels` from the `GoogleDrive` section:
`FolderUrl` (the share link), `ApiKey`, `MaxThumbnailsPerRun` (default 100; every PDF is downloaded once to render its preview, so 574 files take six runs), `PreviewWidth` (default 1600), `ThumbnailSize` (default 320). Unlike
storage, it is optional: the API never touches Drive and must start without it, and `DriveSyncService` returns early
while the link or the key is missing.

## 4. Sync

### Thumbnails

Move the PDF rendering out of `AssetProcessor.TryGenerateThumbnailAsync` into `IThumbnailGenerator`
(`Task<Stream?> RenderPdfFirstPageAsync(Stream pdf, CancellationToken ct)`), so both paths share it. `AssetProcessor`
keeps its current behaviour.

### `DriveSyncService` (Infrastructure, behind `Application/Interfaces/IDriveSyncService`)

One run:

1. List all Drive files and load every `GoogleDrive` row, deleted ones included, keyed by `ExternalId`.
2. For each Drive file:
   - **No row:** insert one with `Source = GoogleDrive`, `Type = Score`, `Status = Pending`, `Title = Name`,
     `Folder`, `ContentType = MimeType`, `SizeBytes = Size ?? 0`, `ExternalUrl`, `ExternalChecksum`.
   - **Row exists and is soft-deleted:** set `IsActive = true` again, then treat it as changed.
   - **Checksum, name or folder changed:** update the fields, clear `ThumbnailBlobName`, set `Status = Pending`.
3. For each active row whose file is no longer listed: soft delete it (`Repository.DeleteAsync`) and delete its
   thumbnail blob. Drive is the source of truth, so this applies even when the listing is empty. Only our metadata
   goes: the app is a read-only consumer and never changes anything on Drive. A listing that fails (e.g. a 403 after
   the folder is unshared) throws before this step and removes nothing.
4. Thumbnails, for up to `MaxThumbnailsPerRun` rows with `Status = Pending`, oldest first:
   - try `DownloadThumbnailAsync(file, 300)`;
   - if that gives nothing and the file is a PDF, download it and use `IThumbnailGenerator`;
   - upload the PNG to `thumbnails/gdrive/<fileId>.png` (`AssetProcessor.ResolveType` already ignores
     `thumbnails/`, so this does not trigger processing);
   - set `ThumbnailBlobName` if it worked, and `Status = Ready` either way. A failed thumbnail falls back to the
     placeholder icon, as it does for uploads.
5. Save in batches, not once per row, so the first import of thousands of files does not take thousands of round trips.

The cap keeps every run short. The first import shows all files straight away (as `Pending`) and the thumbnails catch
up over the following runs. Raise the cap if preflight shows the backlog would take too long.

Without a stored sync state, each run is a full reconciliation: it detects additions, changes and removals alike, and
a failed run simply gets repaired by the next one. If the library grows to the point where a full listing gets slow,
switch to the Drive Changes API (`changes.getStartPageToken` + `changes.list`), keeping the full listing as a nightly
safety net. The changes feed belongs to a signed-in account, though, so with link-only access it would need one.

### Trigger

`Functions/Triggers/GoogleDriveSyncTrigger.cs` (package `Microsoft.Azure.Functions.Worker.Extensions.Timer`):

```csharp
[Function("GoogleDriveSync")]
public Task RunAsync([TimerTrigger("%GoogleDriveSyncSchedule%")] TimerInfo timer, CancellationToken ct) =>
    driveSync.SyncAsync(ct);
```

- The `GoogleDriveSyncSchedule` app setting defaults to `0 */15 * * * *`. Locally it can be `0 */2 * * * *` for
  testing.
- The timer trigger takes a singleton lock in `AzureWebJobsStorage`, so two runs never overlap, even when scaled out.
- If `GoogleDrive:FolderUrl` or `GoogleDrive:ApiKey` is not set, the run logs a warning and returns.

### Aspire

`AppHost.cs` passes a 2-minute schedule to Functions, plus `GoogleDrive:FolderUrl` and `GoogleDrive:ApiKey` from the
AppHost's user secrets when they are set. The link stays out of the repo because its resource key is what grants access.
Setup steps: `docs/setup/google.md`.

In production both go into the Function App settings, the API key as a Key Vault reference.

## 5. API

- `GetAssetDownloadSasQueryHandler`: for `Source == GoogleDrive`, return `ExternalUrl` instead of a SAS. If a
  `BlobName` is set (the mirror variant), the SAS wins.
- `DeleteAssetCommandHandler`: throw a `ValidationException` for `GoogleDrive` rows ("delete it on Google Drive"),
  which the middleware turns into a 400. Otherwise the next run would bring the row back.
- No server-side folder filter: the list already loads every asset of a type, so the client filters by letter the same
  way it filters by search term, and derives the letters from the data instead of hard-coding them.

## 6. Client

- `asset.model.ts`: `AssetSource` enum matching the C# ordinals; `AssetModel` gains `source`, `folder`,
  `externalUrl`, and `blobName: string | null`.
- `asset-list`:
  - for Drive assets, the download button is replaced by a plain link to `externalUrl` (new tab). Opening a tab from an
    async callback would be caught by popup blockers, and the file is available whatever the thumbnail status;
  - Drive assets don't count as pending for the 4-second list polling: their thumbnails wait for the next sync run;
  - the delete action is hidden for Drive assets;
  - a letter filter above the table, and the folder path under the title.
- i18n keys in both `en.json` and `pl.json`: "Open on Google Drive", "All" and "Folders" for the letter filter.

## 7. Tests

- `DriveSyncService` with substituted `IGoogleDriveClient`, `IAssetRepository` and `IThumbnailGenerator`:
  - a new file inserts a `Pending` row;
  - a changed checksum updates the row and clears its thumbnail;
  - a file missing from the listing soft-deletes its row and deletes its thumbnail;
  - an empty listing removes every row, while a failed listing removes none;
  - the sync only ever reads from Drive;
  - a file that reappears revives its soft-deleted row instead of inserting a new one;
  - no more than `MaxThumbnailsPerRun` thumbnails are made per run;
  - a missing `thumbnailLink` falls back to rendering for PDFs only;
  - a failed thumbnail still ends in `Ready`.
- `GetAssetDownloadSasQueryHandler`: a Drive asset returns `ExternalUrl`.
- `DeleteAssetCommandHandler`: a Drive asset is refused.
- `AssetRepository.GetBySourceIncludingDeletedAsync` against the InMemory provider.
- Client: the folder and display-name helpers in `asset.model.ts`.

## Later: switching to the mirror variant

If serving from Drive works poorly, keep the sync and add a copy step: for each new or changed file, download it into
the `assets` container. The row must get its `BlobName` before the upload, so that `AssetProcessor` finds it by
`BlobName` instead of inserting a second row; it then fills in size, content type and the rendered thumbnail as for
any upload. Downloads then go through a SAS automatically (section 5), and `ExternalUrl` stays as a link back to the
source.

## Added later: sharp previews

Drive's own thumbnails are fine for the list but blurry when enlarged. The sync now downloads each PDF once and renders
its first page itself (`IPdfPageRenderer`, PDFium via PDFtoImage) as a 1600px JPEG under `previews/gdrive/<fileId>`.
The list keeps Drive's small thumbnail; the preview dialog shows it straight away and swaps in the render fetched from
`GET /api/assets/{id}/preview-sas`. `Asset.RenderVersion` records which version of this processing made a row's images,
so changing the rendering (and bumping `DriveSyncService.CurrentRenderVersion`) redoes every row once.
