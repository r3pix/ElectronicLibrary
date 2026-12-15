import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ToastrService } from 'ngx-toastr';
import { Observable, finalize, map } from 'rxjs';
import { SONG_LIST_NAME_MAX_LENGTH, SongListModel } from '../../core/models/song-list.model';
import { SongListsService } from '../../core/services/song-lists.service';

export interface SongListDialogData {
  // The list to edit; without it a new one is created.
  list?: SongListModel;
  // New lists only: a song to put on the list straight away.
  assetId?: string;
}

// Closes with the list's id once saved.
@Component({
  selector: 'app-song-list-dialog',
  imports: [
    ReactiveFormsModule,
    MatButtonModule,
    MatCheckboxModule,
    MatDialogModule,
    MatFormFieldModule,
    MatInputModule,
    TranslatePipe
  ],
  templateUrl: './song-list-dialog.html',
  styleUrl: './song-list-dialog.scss'
})
export class SongListDialog {
  private readonly songLists = inject(SongListsService);
  private readonly toastr = inject(ToastrService);
  private readonly translate = inject(TranslateService);
  private readonly dialogRef = inject(MatDialogRef<SongListDialog>);
  private readonly data = inject<SongListDialogData | null>(MAT_DIALOG_DATA);
  readonly list = this.data?.list;
  // Others may rename a public list, but not take it away from everybody.
  readonly canSetVisibility = !this.list || this.list.canManage;
  readonly addsSong = !!this.data?.assetId;

  readonly nameMaxLength = SONG_LIST_NAME_MAX_LENGTH;
  readonly form = inject(FormBuilder).nonNullable.group({
    name: [this.list?.name ?? '', [Validators.required, Validators.pattern(/\S/)]],
    isPublic: [this.list?.isPublic ?? false]
  });
  readonly saving = signal(false);

  save(): void {
    if (this.form.invalid || this.saving()) return;

    const { name, isPublic } = this.form.getRawValue();
    const request = { name: name.trim(), isPublic };
    const list = this.list;
    const saved: Observable<string> = list
      ? this.songLists.update(list.id, request).pipe(map(() => list.id))
      : this.songLists.create(request, this.data?.assetId);

    this.saving.set(true);
    saved.pipe(finalize(() => this.saving.set(false))).subscribe({
      next: (id) => this.dialogRef.close(id),
      error: () => this.toastr.error(this.translate.instant('lists.toast.saveFailed'))
    });
  }
}
