import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, map } from 'rxjs';
import { environment } from '../../../environments/environment';
import { UserWithRolesModel } from '../models/auth.model';
import { ApiResponse } from '../models/response.model';

// Admin-only: who has which role. The same data can be changed directly in the database (AspNetUserRoles).
@Injectable({ providedIn: 'root' })
export class UsersService {
  private readonly http = inject(HttpClient);
  private readonly usersUrl = `${environment.apiBaseUrl}/api/users`;

  list(): Observable<UserWithRolesModel[]> {
    return this.http
      .get<ApiResponse<UserWithRolesModel[]>>(this.usersUrl)
      .pipe(map((response) => response.result));
  }

  setRoles(id: string, roles: string[]): Observable<UserWithRolesModel> {
    return this.http
      .put<ApiResponse<UserWithRolesModel>>(`${this.usersUrl}/${encodeURIComponent(id)}/roles`, { roles })
      .pipe(map((response) => response.result));
  }
}
