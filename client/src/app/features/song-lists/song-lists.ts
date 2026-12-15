import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ToastrService } from 'ngx-toastr';
import { filter, finalize } from 'rxjs';
import { SongListModel } from '../../core/models/song-list.model';
import { AuthService } from '../../core/services/auth.service';
import { SongListsService } from '../../core/services/song-lists.service';
import { SongListDialog } from '../../shared/song-list-dialog/song-list-dialog';

// The user's own lists, then the public lists of others. Guests only get the second part.
@Component({
  selector: 'app-song-lists',
  imports: [RouterLink, MatButtonModule, MatIconModule, MatProgressBarModule, TranslatePipe],
  templateUrl: './song-lists.html',
  styleUrl: './song-lists.scss'
})
export class SongLists implements OnInit {
  private readonly songLists = inject(SongListsService);
  private readonly toastr = inject(ToastrService);
  private readonly translate = inject(TranslateService);
  private readonly dialog = inject(MatDialog);
  readonly canOwnLists = inject(AuthService).canOwnLists;

  readonly lists = signal<SongListModel[]>([]);
  readonly loading = signal(false);
  readonly sections = computed(() => {
    const mine = this.lists().filter((list) => list.isMine);
    const others = this.lists().filter((list) => !list.isMine);
    // The user's own public lists are in the first section, so the second one is about other people's.
    return this.canOwnLists()
      ? [
          { titleKey: 'lists.mine', emptyKey: 'lists.noneMine', lists: mine },
          { titleKey: 'lists.othersPublic', emptyKey: 'lists.noneOthers', lists: others }
        ]
      : [{ titleKey: 'lists.publicLists', emptyKey: 'lists.nonePublic', lists: others }];
  });

  ngOnInit(): void {
    this.load();
  }

  openCreateDialog(): void {
    this.dialog
      .open(SongListDialog, { width: '420px' })
      .afterClosed()
      .pipe(filter(Boolean))
      .subscribe(() => this.load());
  }

  private load(): void {
    this.loading.set(true);
    this.songLists
      .list()
      .pipe(finalize(() => this.loading.set(false)))
      .subscribe({
        next: (lists) => this.lists.set(lists),
        error: () => this.toastr.error(this.translate.instant('lists.toast.loadFailed'))
      });
  }
}
