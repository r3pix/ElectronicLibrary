import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, map } from 'rxjs';
import { environment } from '../../../environments/environment';
import { ApiResponse } from '../models/response.model';
import { SongListDetailsModel, SongListModel, SongListRequest } from '../models/song-list.model';

@Injectable({ providedIn: 'root' })
export class SongListsService {
  private readonly http = inject(HttpClient);
  private readonly listsUrl = `${environment.apiBaseUrl}/api/songlists`;

  // The user's own lists and everyone's public ones. With an asset id, containsAsset tells which lists it is on.
  list(assetId?: string): Observable<SongListModel[]> {
    const params: Record<string, string> = assetId ? { assetId } : {};
    return this.http
      .get<ApiResponse<SongListModel[]>>(this.listsUrl, { params })
      .pipe(map((response) => response.result));
  }

  get(id: string): Observable<SongListDetailsModel> {
    return this.http
      .get<ApiResponse<SongListDetailsModel>>(`${this.listsUrl}/${id}`)
      .pipe(map((response) => response.result));
  }

  // Answers with the new list's id. The asset, if any, is put on the list in the same step.
  create(request: SongListRequest, assetId?: string): Observable<string> {
    return this.http
      .post<ApiResponse<string>>(this.listsUrl, { ...request, assetId })
      .pipe(map((response) => response.result));
  }

  update(id: string, request: SongListRequest): Observable<void> {
    return this.http.put<void>(`${this.listsUrl}/${id}`, request);
  }

  delete(id: string): Observable<void> {
    return this.http.delete<void>(`${this.listsUrl}/${id}`);
  }

  addAsset(id: string, assetId: string): Observable<void> {
    return this.http.put<void>(`${this.listsUrl}/${id}/items/${assetId}`, null);
  }

  // All songs of the list, in their new order.
  changeOrder(id: string, assetIds: string[]): Observable<void> {
    return this.http.put<void>(`${this.listsUrl}/changeOrder`, {
      songListId: id,
      items: assetIds.map((assetId) => ({ assetId }))
    });
  }

  removeAsset(id: string, assetId: string): Observable<void> {
    return this.http.delete<void>(`${this.listsUrl}/${id}/items/${assetId}`);
  }
}
