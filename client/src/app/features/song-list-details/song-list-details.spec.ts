import { CdkDragDrop, CdkDragHandle, CdkDropList } from '@angular/cdk/drag-drop';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { provideRouter } from '@angular/router';
import { provideTranslateService } from '@ngx-translate/core';
import { ToastrService } from 'ngx-toastr';
import { Subject, of, throwError } from 'rxjs';
import { AssetModel } from '../../core/models/asset.model';
import { SongListsService } from '../../core/services/song-lists.service';
import { SongListDetails } from './song-list-details';

describe('SongListDetails', () => {
  const api = { get: vi.fn(), changeOrder: vi.fn() };
  const toastr = { error: vi.fn() };
  let fixture: ComponentFixture<SongListDetails>;

  function open(canEdit = true): SongListDetails {
    api.get.mockReturnValue(
      of({ list: { id: '1', canEdit }, assets: ['a', 'b', 'c'].map((id) => ({ id, title: id }) as AssetModel) })
    );
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideTranslateService(),
        { provide: SongListsService, useValue: api },
        { provide: ToastrService, useValue: toastr }
      ]
    });
    fixture = TestBed.createComponent(SongListDetails);
    fixture.componentRef.setInput('id', '1');
    fixture.detectChanges();
    return fixture.componentInstance;
  }

  const drop = (previousIndex: number, currentIndex: number) =>
    ({ previousIndex, currentIndex }) as CdkDragDrop<unknown>;
  const order = (component: SongListDetails) => component.assets().map((asset) => asset.id);

  beforeEach(() => vi.resetAllMocks());

  it('shows the new order at once and saves it', () => {
    const component = open();
    const saved = new Subject<void>();
    api.changeOrder.mockReturnValue(saved);

    component.drop(drop(0, 2));

    expect(order(component)).toEqual(['b', 'c', 'a']);
    expect(api.changeOrder).toHaveBeenCalledWith('1', ['b', 'c', 'a']);
    expect(component.savingOrder()).toBe(true);
    saved.complete();
    expect(component.savingOrder()).toBe(false);
  });

  it('puts the previous order back when saving fails', () => {
    const component = open();
    api.changeOrder.mockReturnValue(throwError(() => new Error()));

    component.drop(drop(0, 2));

    expect(order(component)).toEqual(['a', 'b', 'c']);
    expect(toastr.error).toHaveBeenCalled();
  });

  it('saves nothing when a song is dropped where it was', () => {
    open().drop(drop(1, 1));

    expect(api.changeOrder).not.toHaveBeenCalled();
  });

  it.each([true, false])('lets a song be dragged only by those who can edit the list (%s)', (canEdit) => {
    open(canEdit);

    const table = fixture.debugElement.query(By.directive(CdkDropList));
    expect(table.queryAll(By.directive(CdkDragHandle)).length > 0).toBe(canEdit);
    expect(table.injector.get(CdkDropList).disabled).toBe(!canEdit);
  });
});
