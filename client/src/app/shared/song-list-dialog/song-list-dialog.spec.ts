import { TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { provideTranslateService } from '@ngx-translate/core';
import { ToastrService } from 'ngx-toastr';
import { of, throwError } from 'rxjs';
import { SongListModel } from '../../core/models/song-list.model';
import { SongListsService } from '../../core/services/song-lists.service';
import { SongListDialog, SongListDialogData } from './song-list-dialog';

describe('SongListDialog', () => {
  const api = { create: vi.fn(), update: vi.fn() };
  const toastr = { error: vi.fn() };
  const dialogRef = { close: vi.fn() };

  function open(data: SongListDialogData | null): SongListDialog {
    TestBed.configureTestingModule({
      providers: [
        provideTranslateService(),
        { provide: MAT_DIALOG_DATA, useValue: data },
        { provide: MatDialogRef, useValue: dialogRef },
        { provide: SongListsService, useValue: api },
        { provide: ToastrService, useValue: toastr }
      ]
    });
    return TestBed.createComponent(SongListDialog).componentInstance;
  }

  beforeEach(() => vi.resetAllMocks());

  it('creates a list with the song on it and closes with its id', () => {
    const dialog = open({ assetId: 'song' });
    api.create.mockReturnValue(of('new'));

    dialog.form.setValue({ name: ' Msza ', isPublic: true });
    dialog.save();

    expect(api.create).toHaveBeenCalledWith({ name: 'Msza', isPublic: true }, 'song');
    expect(dialogRef.close).toHaveBeenCalledWith('new');
  });

  it('updates the list it was given', () => {
    const dialog = open({ list: { id: '1', name: 'Koncert', isPublic: true } as SongListModel });
    api.update.mockReturnValue(of(undefined));
    expect(dialog.form.getRawValue()).toEqual({ name: 'Koncert', isPublic: true });

    dialog.form.controls.isPublic.setValue(false);
    dialog.save();

    expect(api.update).toHaveBeenCalledWith('1', { name: 'Koncert', isPublic: false });
    expect(dialogRef.close).toHaveBeenCalledWith('1');
  });

  it.each([true, false])('shows the visibility only to those who can manage the list (%s)', (canManage) => {
    expect(open({ list: { id: '1', name: 'Koncert', isPublic: true, canManage } as SongListModel }).canSetVisibility).toBe(
      canManage
    );
  });

  it('does not save without a name, and stays open when saving fails', () => {
    const dialog = open(null);
    dialog.form.setValue({ name: '   ', isPublic: false });
    dialog.save();
    expect(api.create).not.toHaveBeenCalled();

    api.create.mockReturnValue(throwError(() => new Error()));
    dialog.form.setValue({ name: 'Msza', isPublic: false });
    dialog.save();
    expect(toastr.error).toHaveBeenCalled();
    expect(dialogRef.close).not.toHaveBeenCalled();
  });
});
