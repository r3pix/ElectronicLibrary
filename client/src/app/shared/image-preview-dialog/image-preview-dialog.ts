import { Component, OnInit, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { AssetsService } from '../../core/services/assets.service';

export interface ImagePreviewDialogData {
  // Shown straight away (the list thumbnail, already in the browser cache).
  imageUrl: string;
  title: string;
  // When set, the sharp first-page preview is fetched and swapped in once it has loaded.
  assetId?: string;
}

@Component({
  selector: 'app-image-preview-dialog',
  imports: [MatDialogModule, MatButtonModule, MatIconModule, MatProgressBarModule],
  templateUrl: './image-preview-dialog.html',
  styleUrl: './image-preview-dialog.scss'
})
export class ImagePreviewDialog implements OnInit {
  private readonly dialogRef = inject(MatDialogRef<ImagePreviewDialog>);
  private readonly assetsService = inject(AssetsService);
  readonly data = inject<ImagePreviewDialogData>(MAT_DIALOG_DATA);

  readonly imageUrl = signal(this.data.imageUrl);
  readonly loadingFullSize = signal(!!this.data.assetId);

  ngOnInit(): void {
    if (!this.data.assetId) return;

    this.assetsService.getPreviewSas(this.data.assetId).subscribe({
      next: (url) => {
        // Loaded off-screen first, so the thumbnail stays visible until the sharp image is ready to paint.
        const image = new Image();
        image.onload = () => {
          this.imageUrl.set(url);
          this.loadingFullSize.set(false);
        };
        image.onerror = () => this.loadingFullSize.set(false);
        image.src = url;
      },
      // Keep showing the thumbnail.
      error: () => this.loadingFullSize.set(false)
    });
  }

  close(): void {
    this.dialogRef.close();
  }
}
