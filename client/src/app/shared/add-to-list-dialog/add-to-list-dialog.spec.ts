import { TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialog, MatDialogRef } from '@angular/material/dialog';
import { provideTranslateService } from '@ngx-translate/core';
import { ToastrService } from 'ngx-toastr';
import { of, throwError } from 'rxjs';
import { SongListModel } from '../../core/models/song-list.model';
import { SongListsService } from '../../core/services/song-lists.service';
import { SongListDialog } from '../song-list-dialog/song-list-dialog';
import { AddToListDialog } from './add-to-list-dialog';

function list(overrides: Partial<SongListModel>): SongListModel {
  return {
    id: '1',
    name: 'Koncert',
    isPublic: false,
    ownerName: '',
    itemCount: 1,
    isMine: true,
    canEdit: true,
    canManage: true,
    containsAsset: false,
    ...overrides
  };
}

describe('AddToListDialog', () => {
  const api = { list: vi.fn(), addAsset: vi.fn(), removeAsset: vi.fn() };
  const matDialog = { open: vi.fn() };
  const dialogRef = { close: vi.fn() };
  const toastr = { success: vi.fn(), error: vi.fn() };

  function open(lists: SongListModel[]): AddToListDialog {
    api.list.mockReturnValue(of(lists));
    TestBed.configureTestingModule({
      providers: [
        provideTranslateService(),
        { provide: MAT_DIALOG_DATA, useValue: { assetId: 'song', title: 'Song' } },
        { provide: MatDialogRef, useValue: dialogRef },
        { provide: SongListsService, useValue: api },
        { provide: ToastrService, useValue: toastr }
      ]
    });
    const fixture = TestBed.createComponent(AddToListDialog);
    fixture.detectChanges();
    // The component's own imports (MatDialogModule) provide MatDialog, so a provider above would not reach it.
    vi.spyOn(fixture.debugElement.injector.get(MatDialog), 'open').mockImplementation(matDialog.open);
    return fixture.componentInstance;
  }

  beforeEach(() => vi.resetAllMocks());

  it("offers the lists the user can edit, also other people's", () => {
    const dialog = open([
      list({ id: 'mine' }),
      list({ id: 'public', isMine: false, isPublic: true, canManage: false }),
      list({ id: 'read-only', isMine: false, isPublic: true, canEdit: false, canManage: false })
    ]);

    expect(api.list).toHaveBeenCalledWith('song');
    expect(dialog.lists().map((l) => l.id)).toEqual(['mine', 'public']);
  });

  it('starts with the lists the song is on and saves only the differences', () => {
    const dialog = open([
      list({ id: 'stays', containsAsset: true }),
      list({ id: 'leaves', containsAsset: true }),
      list({ id: 'joins' }),
      list({ id: 'untouched' })
    ]);
    api.addAsset.mockReturnValue(of(undefined));
    api.removeAsset.mockReturnValue(of(undefined));
    expect(dialog.selected()).toEqual(['stays', 'leaves']);
    expect(dialog.changed()).toBe(false);

    dialog.selected.set(['stays', 'joins']);
    dialog.save();

    expect(api.addAsset.mock.calls).toEqual([['joins', 'song']]);
    expect(api.removeAsset.mock.calls).toEqual([['leaves', 'song']]);
    expect(dialogRef.close).toHaveBeenCalled();
  });

  it('stays open with the selection kept when saving fails', () => {
    const dialog = open([list({})]);
    api.addAsset.mockReturnValue(throwError(() => new Error()));

    dialog.selected.set(['1']);
    dialog.save();

    expect(toastr.error).toHaveBeenCalled();
    expect(dialogRef.close).not.toHaveBeenCalled();
    expect(dialog.selected()).toEqual(['1']);
    expect(dialog.changed()).toBe(true);
    expect(dialog.saving()).toBe(false);
  });

  it('selects a list created in the dialog without losing unsaved changes', () => {
    const dialog = open([list({ id: 'pending' })]);
    dialog.selected.set(['pending']);
    matDialog.open.mockReturnValue({ afterClosed: () => of('new') });
    api.list.mockReturnValue(of([list({ id: 'pending' }), list({ id: 'new', containsAsset: true })]));

    dialog.openCreateDialog();

    expect(matDialog.open).toHaveBeenCalledWith(
      SongListDialog,
      expect.objectContaining({ data: { assetId: 'song' } })
    );
    expect(dialog.selected()).toEqual(['pending', 'new']);
    expect(dialog.changed()).toBe(true);
  });

  it('changes nothing when the new-list dialog is cancelled', () => {
    const dialog = open([list({})]);
    matDialog.open.mockReturnValue({ afterClosed: () => of('') });

    dialog.openCreateDialog();

    expect(api.list).toHaveBeenCalledTimes(1);
    expect(dialog.selected()).toEqual([]);
  });
});
