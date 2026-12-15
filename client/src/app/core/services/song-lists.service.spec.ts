import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { environment } from '../../../environments/environment';
import { SongListsService } from './song-lists.service';

describe('SongListsService', () => {
  let service: SongListsService;
  let httpMock: HttpTestingController;
  const listsUrl = `${environment.apiBaseUrl}/api/songlists`;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(SongListsService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpMock.verify());

  it('list() sends the asset id only when one is given', () => {
    service.list().subscribe();
    service.list('song').subscribe();

    const [all, forAsset] = httpMock.match((r) => r.url === listsUrl);
    expect(all.request.params.has('assetId')).toBe(false);
    expect(forAsset.request.params.get('assetId')).toBe('song');
  });

  it('create() posts the list with its first song and unwraps the new id', () => {
    let id: string | undefined;
    service.create({ name: 'Koncert', isPublic: true }, 'song').subscribe((r) => (id = r));

    const req = httpMock.expectOne(listsUrl);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ name: 'Koncert', isPublic: true, assetId: 'song' });
    req.flush({ result: 'new', code: 200, message: '', isError: false });

    expect(id).toBe('new');
  });

  it('changeOrder() sends the songs in their new order', () => {
    service.changeOrder('l', ['b', 'a']).subscribe();

    const req = httpMock.expectOne({ method: 'PUT', url: `${listsUrl}/changeOrder` });
    expect(req.request.body).toEqual({
      songListId: 'l',
      items: [{ assetId: 'b' }, { assetId: 'a' }]
    });
    req.flush(null);
  });

  it('addAsset() and removeAsset() use the item url', () => {
    service.addAsset('l', 'a').subscribe();
    httpMock.expectOne({ method: 'PUT', url: `${listsUrl}/l/items/a` }).flush(null);

    service.removeAsset('l', 'a').subscribe();
    httpMock.expectOne({ method: 'DELETE', url: `${listsUrl}/l/items/a` }).flush(null);
  });
});
