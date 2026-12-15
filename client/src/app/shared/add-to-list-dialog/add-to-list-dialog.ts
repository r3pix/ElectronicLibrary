import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialog, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { MatTooltipModule } from '@angular/material/tooltip';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ToastrService } from 'ngx-toastr';
import { filter, finalize, forkJoin } from 'rxjs';
import { SongListModel } from '../../core/models/song-list.model';
import { SongListsService } from '../../core/services/song-lists.service';
import { SongListDialog, SongListDialogData } from '../song-list-dialog/song-list-dialog';

export interface AddToListDialogData {
  assetId: string;
  title: string;
}

// A multi-select of the lists the user can edit (their own and all public ones), with those the song is already on selected. The selection is applied on save;
// creating a new list puts the song on it straight away.
@Component({
  selector: 'app-add-to-list-dialog',
  imports: [
    MatButtonModule,
    MatDialogModule,
    MatFormFieldModule,
    MatIconModule,
    MatProgressBarModule,
    MatSelectModule,
    MatTooltipModule,
    TranslatePipe
  ],
  templateUrl: './add-to-list-dialog.html',
  styleUrl: './add-to-list-dialog.scss'
})
export class AddToListDialog implements OnInit {
  private readonly songLists = inject(SongListsService);
  private readonly toastr = inject(ToastrService);
  private readonly translate = inject(TranslateService);
  private readonly dialog = inject(MatDialog);
  private readonly dialogRef = inject(MatDialogRef<AddToListDialog>);
  readonly data = inject<AddToListDialogData>(MAT_DIALOG_DATA);

  readonly lists = signal<SongListModel[]>([]);
  readonly selected = signal<string[]>([]);
  readonly selectedNames = computed(() =>
    this.lists()
      .filter((list) => this.selected().includes(list.id))
      .map((list) => list.name)
      .join(', ')
  );
  readonly loading = signal(true);
  readonly saving = signal(false);

  // What saving has to change, compared to the lists the song is on now.
  private readonly toAdd = computed(() =>
    this.lists().filter((list) => !list.containsAsset && this.selected().includes(list.id))
  );
  private readonly toRemove = computed(() =>
    this.lists().filter((list) => list.containsAsset && !this.selected().includes(list.id))
  );
  readonly changed = computed(() => this.toAdd().length + this.toRemove().length > 0);

  ngOnInit(): void {
    this.load((lists) =>
      this.selected.set(lists.filter((list) => list.containsAsset).map((list) => list.id))
    );
  }

  save(): void {
    if (!this.changed() || this.saving()) return;

    this.saving.set(true);
    forkJoin([
      ...this.toAdd().map((list) => this.songLists.addAsset(list.id, this.data.assetId)),
      ...this.toRemove().map((list) => this.songLists.removeAsset(list.id, this.data.assetId))
    ])
      .pipe(finalize(() => this.saving.set(false)))
      .subscribe({
        next: () => {
          this.toastr.success(this.translate.instant('lists.toast.saved'));
          this.dialogRef.close();
        },
        error: () => {
          this.toastr.error(this.translate.instant('lists.toast.saveFailed'));
          // Some of the changes may have gone through. The selection stays, so saving again does only the rest.
          this.load();
        }
      });
  }

  openCreateDialog(event?: Event): void {
    // The button sits in the select's field, where a click would also open the select.
    event?.stopPropagation();

    this.dialog
      .open<SongListDialog, SongListDialogData, string>(SongListDialog, {
        data: { assetId: this.data.assetId },
        width: '420px'
      })
      .afterClosed()
      .pipe(filter((id): id is string => !!id))
      .subscribe((id) =>
        // Other changes in the selection may still wait to be saved, so the new list only joins it.
        this.load(() => this.selected.update((selected) => [...selected, id]))
      );
  }

  private load(loaded?: (lists: SongListModel[]) => void): void {
    this.loading.set(true);
    this.songLists
      .list(this.data.assetId)
      .pipe(finalize(() => this.loading.set(false)))
      .subscribe({
        next: (lists) => {
          this.lists.set(lists.filter((list) => list.canEdit));
          loaded?.(this.lists());
        },
        error: () => this.toastr.error(this.translate.instant('lists.toast.loadFailed'))
      });
  }
}
