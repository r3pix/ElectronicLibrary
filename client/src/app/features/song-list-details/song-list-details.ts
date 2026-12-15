import { Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { CdkDrag, CdkDragDrop, CdkDragHandle, CdkDropList, moveItemInArray } from '@angular/cdk/drag-drop';
import { Router, RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatMenuModule } from '@angular/material/menu';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatTableModule } from '@angular/material/table';
import { MatTooltipModule } from '@angular/material/tooltip';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ToastrService } from 'ngx-toastr';
import { filter, finalize } from 'rxjs';
import { AssetModel, assetDisplayName } from '../../core/models/asset.model';
import { SongListDetailsModel } from '../../core/models/song-list.model';
import { AssetsService } from '../../core/services/assets.service';
import { LayoutService } from '../../core/services/layout.service';
import { SongListsService } from '../../core/services/song-lists.service';
import { ConfirmDialog } from '../../shared/confirm-dialog/confirm-dialog';
import { ImagePreviewDialog } from '../../shared/image-preview-dialog/image-preview-dialog';
import { SongListDialog } from '../../shared/song-list-dialog/song-list-dialog';

@Component({
  selector: 'app-song-list-details',
  imports: [
    CdkDrag,
    CdkDragHandle,
    CdkDropList,
    RouterLink,
    MatButtonModule,
    MatIconModule,
    MatMenuModule,
    MatProgressBarModule,
    MatTableModule,
    MatTooltipModule,
    TranslatePipe
  ],
  templateUrl: './song-list-details.html',
  styleUrl: './song-list-details.scss'
})
export class SongListDetails implements OnInit {
  private readonly songLists = inject(SongListsService);
  private readonly assetsService = inject(AssetsService);
  private readonly toastr = inject(ToastrService);
  private readonly translate = inject(TranslateService);
  private readonly dialog = inject(MatDialog);
  private readonly router = inject(Router);

  // From the route (withComponentInputBinding).
  readonly id = input.required<string>();

  readonly isHandset = inject(LayoutService).isHandset;
  readonly displayName = assetDisplayName;
  readonly details = signal<SongListDetailsModel | null>(null);
  readonly list = computed(() => this.details()?.list);
  readonly assets = computed(() => this.details()?.assets ?? []);
  readonly displayedColumns = computed(() =>
    this.list()?.canEdit ? ['handle', 'thumbnail', 'title', 'actions'] : ['thumbnail', 'title', 'actions']
  );
  readonly loading = signal(false);
  // One save at a time, so an earlier order can't arrive at the API after a later one.
  readonly savingOrder = signal(false);
  readonly failedThumbnails = signal<ReadonlySet<string>>(new Set());

  ngOnInit(): void {
    this.load();
  }

  hasThumbnail(asset: AssetModel): boolean {
    return !!asset.thumbnailUrl && !this.failedThumbnails().has(asset.thumbnailUrl);
  }

  onThumbnailError(asset: AssetModel): void {
    this.failedThumbnails.update((failed) => new Set(failed).add(asset.thumbnailUrl!));
  }

  openPreview(asset: AssetModel): void {
    this.dialog.open(ImagePreviewDialog, {
      data: { imageUrl: asset.thumbnailUrl, title: assetDisplayName(asset), assetId: asset.id },
      maxWidth: '95vw',
      maxHeight: '95vh'
    });
  }

  download(asset: AssetModel): void {
    this.assetsService.getDownloadSas(asset.id).subscribe({
      next: (url) => {
        window.location.href = url;
      },
      error: () => this.toastr.error(this.translate.instant('assets.toast.downloadFailed'))
    });
  }

  remove(asset: AssetModel): void {
    this.songLists.removeAsset(this.id(), asset.id).subscribe({
      next: () => {
        this.toastr.success(this.translate.instant('lists.toast.removed', { name: this.list()?.name }));
        this.load();
      },
      error: () => this.toastr.error(this.translate.instant('lists.toast.saveFailed'))
    });
  }

  openEditDialog(): void {
    this.dialog
      .open(SongListDialog, { data: { list: this.list() }, width: '420px' })
      .afterClosed()
      .pipe(filter(Boolean))
      .subscribe(() => this.load());
  }

  confirmDelete(): void {
    this.dialog
      .open(ConfirmDialog, {
        data: {
          title: this.translate.instant('lists.confirmDelete.title'),
          message: this.translate.instant('lists.confirmDelete.message', { name: this.list()?.name })
        }
      })
      .afterClosed()
      .pipe(filter(Boolean))
      .subscribe(() => this.delete());
  }

  private delete(): void {
    this.songLists.delete(this.id()).subscribe({
      next: () => {
        this.toastr.success(this.translate.instant('lists.toast.deleted'));
        void this.router.navigate(['/lists']);
      },
      error: () => this.toastr.error(this.translate.instant('lists.toast.saveFailed'))
    });
  }

  private load(): void {
    this.loading.set(true);
    this.songLists
      .get(this.id())
      .pipe(finalize(() => this.loading.set(false)))
      .subscribe({
        next: (details) => this.details.set(details),
        error: () => {
          // Also the answer to a link to a private or deleted list, and to an admin who just made somebody else's
          // list private.
          this.toastr.error(this.translate.instant('lists.toast.unavailable'));
          void this.router.navigate(['/lists']);
        }
      });
  }

  drop(event: CdkDragDrop<unknown>): void {
    const details = this.details();
    if (!details || event.previousIndex === event.currentIndex) return;
    const assets = [...details.assets];
    moveItemInArray(assets, event.previousIndex, event.currentIndex);

    // Shown straight away and put back if saving fails.
    this.details.set({ ...details, assets });
    this.savingOrder.set(true);
    this.songLists
      .changeOrder(this.id(), assets.map((asset) => asset.id))
      .pipe(finalize(() => this.savingOrder.set(false)))
      .subscribe({
        error: () => {
          this.details.set(details);
          this.toastr.error(this.translate.instant('lists.toast.saveFailed'));
        }
      });
  }
}
