import { Component, OnDestroy, OnInit, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatMenuModule } from '@angular/material/menu';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatTableModule } from '@angular/material/table';
import { MatTooltipModule } from '@angular/material/tooltip';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ToastrService } from 'ngx-toastr';
import { Subscription, filter, finalize, interval } from 'rxjs';
import { AddToListDialog } from '../../shared/add-to-list-dialog/add-to-list-dialog';
import { ConfirmDialog } from '../../shared/confirm-dialog/confirm-dialog';
import { ImagePreviewDialog } from '../../shared/image-preview-dialog/image-preview-dialog';
import { UploadDialog } from '../../shared/upload-dialog/upload-dialog';
import { AuthService } from '../../core/services/auth.service';
import { AssetsService } from '../../core/services/assets.service';
import { LayoutService } from '../../core/services/layout.service';
import {
  ALL_ASSET_TYPES,
  AssetModel,
  AssetSource,
  AssetStatus,
  AssetType,
  assetDisplayName,
  assetStatusLabelKey,
  assetTopFolder,
  assetTypeLabelKey
} from '../../core/models/asset.model';
import { formatBytes } from '../../core/utils/format.util';

const POLL_INTERVAL_MS = 4000;

@Component({
  selector: 'app-asset-list',
  imports: [
    MatButtonModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatMenuModule,
    MatProgressBarModule,
    MatTableModule,
    MatTooltipModule,
    TranslatePipe
  ],
  templateUrl: './asset-list.html',
  styleUrl: './asset-list.scss'
})
export class AssetList implements OnInit, OnDestroy {
  private readonly assetsService = inject(AssetsService);
  private readonly authService = inject(AuthService);
  private readonly toastr = inject(ToastrService);
  private readonly translate = inject(TranslateService);
  private readonly dialog = inject(MatDialog);
  private readonly layout = inject(LayoutService);

  readonly AssetStatus = AssetStatus;
  readonly typeOptions = ALL_ASSET_TYPES;
  // Narrower screens drop the columns that matter least; on a phone the size moves under the title.
  readonly displayedColumns = computed(() => {
    switch (this.layout.size()) {
      case 'handset':
        return ['thumbnail', 'title', 'actions'];
      case 'tablet':
        return ['thumbnail', 'title', 'status', 'sizeBytes', 'actions'];
      default:
        return ['thumbnail', 'title', 'type', 'status', 'sizeBytes', 'uploadedBy', 'actions'];
    }
  });
  readonly isHandset = this.layout.isHandset;
  readonly assetTypeLabelKey = assetTypeLabelKey;
  readonly assetStatusLabelKey = assetStatusLabelKey;
  readonly formatBytes = formatBytes;
  readonly displayName = assetDisplayName;

  readonly assets = signal<AssetModel[]>([]);
  readonly loading = signal(false);
  // Scores (the sheet music) are what the library is mostly used for, so the list opens on them.
  readonly selectedType = signal<AssetType | undefined>(AssetType.Score);
  readonly searchTerm = signal('');
  readonly selectedFolder = signal<string | undefined>(undefined);
  // Thumbnails the browser couldn't load (e.g. the blob is gone); they fall back to the placeholder icon. Keyed by URL,
  // so a refreshed list with a new SAS URL gets another try.
  readonly failedThumbnails = signal<ReadonlySet<string>>(new Set());
  readonly isAdmin = this.authService.isAdmin;

  // Top-level Google Drive folders (one per letter) present in the loaded list. Derived from the data rather than
  // hard-coded, since the folder names on Drive are not fixed.
  readonly folders = computed(() =>
    [...new Set(this.assets().map(assetTopFolder).filter((folder): folder is string => folder !== null))].sort(
      (a, b) => a.localeCompare(b, 'pl')
    )
  );

  readonly filteredAssets = computed(() => {
    const folder = this.selectedFolder();
    const term = this.searchTerm().trim().toLowerCase();

    let assets = this.assets();
    if (folder !== undefined) assets = assets.filter((asset) => assetTopFolder(asset) === folder);
    if (!term) return assets;

    return assets.filter((asset) => {
      const name = assetDisplayName(asset).toLowerCase();
      return name.includes(term) || name.replace(' ', '').includes(term);
    });
  });

  // Google Drive assets stay Pending while their thumbnail waits for the next sync run (minutes, or longer during the
  // first import), so they don't count here: polling every few seconds would not show anything new.
  readonly hasPending = computed(() =>
    this.assets().some((asset) => asset.source === AssetSource.Blob && asset.status === AssetStatus.Pending)
  );
  // Only the "nothing to show yet" case (first load, or a type switch before any data has arrived) —
  // a background refresh of an already-populated list keeps the existing table visible instead of
  // collapsing it, which is what caused the empty-table flash.
  readonly initialLoading = computed(() => this.loading() && this.assets().length === 0);

  private pollSubscription?: Subscription;

  ngOnInit(): void {
    this.refresh();
    this.pollSubscription = interval(POLL_INTERVAL_MS)
      .pipe(filter(() => this.hasPending()))
      .subscribe(() => this.refresh(true));
  }

  ngOnDestroy(): void {
    this.pollSubscription?.unsubscribe();
  }

  hasThumbnail(asset: AssetModel): boolean {
    return !!asset.thumbnailUrl && !this.failedThumbnails().has(asset.thumbnailUrl);
  }

  onThumbnailError(asset: AssetModel): void {
    const url = asset.thumbnailUrl;
    if (!url) return;
    this.failedThumbnails.update((failed) => new Set(failed).add(url));
  }

  openThumbnailPreview(asset: AssetModel): void {
    if (!asset.thumbnailUrl || !this.hasThumbnail(asset)) return;

    this.dialog.open(ImagePreviewDialog, {
      data: { imageUrl: asset.thumbnailUrl, title: assetDisplayName(asset), assetId: asset.id },
      maxWidth: '95vw',
      maxHeight: '95vh'
    });
  }

  // Lists are for songs, so posters and diplomas don't get the button.
  canAddToList(asset: AssetModel): boolean {
    return asset.type === AssetType.Score && this.authService.canOwnLists();
  }

  openAddToListDialog(asset: AssetModel): void {
    this.dialog.open(AddToListDialog, {
      data: { assetId: asset.id, title: assetDisplayName(asset) },
      width: '420px'
    });
  }

  openUploadDialog(): void {
    this.dialog
      .open(UploadDialog)
      .afterClosed()
      .subscribe((uploaded) => {
        if (uploaded) this.refresh();
      });
  }

  selectType(type: AssetType | undefined): void {
    if (this.selectedType() === type) return;
    this.selectedType.set(type);
    this.selectedFolder.set(undefined);
    this.refresh();
  }

  selectFolder(folder: string | undefined): void {
    this.selectedFolder.set(folder);
  }

  isDriveAsset(asset: AssetModel): boolean {
    return asset.source === AssetSource.GoogleDrive;
  }

  // Drive is the source of truth for Drive assets: the next sync would restore a row deleted here.
  canDelete(asset: AssetModel): boolean {
    return this.isAdmin() && !this.isDriveAsset(asset);
  }

  hasMoreActions(asset: AssetModel): boolean {
    return this.canAddToList(asset) || this.isDriveAsset(asset) || this.canDelete(asset);
  }

  onSearchInput(event: Event): void {
    this.searchTerm.set((event.target as HTMLInputElement).value);
  }

  refresh(silent = false): void {
    if (!silent) this.loading.set(true);
    this.assetsService
      .list(this.selectedType())
      .pipe(finalize(() => this.loading.set(false)))
      .subscribe({
        next: (assets) => this.assets.set(assets),
        error: () => this.toastr.error(this.translate.instant('assets.toast.loadFailed'))
      });
  }

  download(asset: AssetModel): void {
    // Both kinds of URL answer with the file as an attachment (Content-Disposition on the SAS for uploads, Drive's
    // own download link for Drive files; see GetAssetDownloadSasQueryHandler), so the browser downloads it without
    // leaving the page, and nothing here is subject to popup blocking.
    this.assetsService.getDownloadSas(asset.id).subscribe({
      next: (url) => {
        window.location.href = url;
      },
      error: () => this.toastr.error(this.translate.instant('assets.toast.downloadFailed'))
    });
  }

  confirmDelete(asset: AssetModel): void {
    this.dialog
      .open(ConfirmDialog, {
        data: {
          title: this.translate.instant('assets.confirmDelete.title'),
          message: this.translate.instant('assets.confirmDelete.message', {
            name: assetDisplayName(asset)
          })
        }
      })
      .afterClosed()
      .subscribe((confirmed) => {
        if (confirmed) this.delete(asset);
      });
  }

  private delete(asset: AssetModel): void {
    this.assetsService.delete(asset.id).subscribe({
      next: () => {
        this.toastr.success(this.translate.instant('assets.toast.deleted'));
        this.refresh();
      },
      error: () => this.toastr.error(this.translate.instant('assets.toast.deleteFailed'))
    });
  }
}
