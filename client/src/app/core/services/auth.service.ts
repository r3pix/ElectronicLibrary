import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Observable, map, tap } from 'rxjs';
import { environment } from '../../../environments/environment';
import {
  ADMIN_ROLE,
  AccessTokenResponse,
  AuthConfigModel,
  CurrentUserModel,
  GUEST_ROLE,
  GoogleLoginRequest,
  READER_ROLE,
  RefreshRequest
} from '../models/auth.model';
import { ApiResponse } from '../models/response.model';

const STORAGE_KEY = 'electroniclibrary.auth';

interface StoredTokens {
  accessToken: string;
  refreshToken: string;
}

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);

  private readonly accessTokenSig = signal<string | null>(this.readStoredTokens()?.accessToken ?? null);
  private readonly refreshTokenSig = signal<string | null>(this.readStoredTokens()?.refreshToken ?? null);
  readonly currentUser = signal<CurrentUserModel | null>(null);

  readonly isAuthenticated = computed(() => this.accessTokenSig() !== null);
  readonly isAdmin = computed(() => this.currentUser()?.roles.includes(ADMIN_ROLE) ?? false);
  readonly isGuest = computed(() => this.currentUser()?.roles.includes(GUEST_ROLE) ?? false);

  // Auth:AllowGuests on the API: the login page offers browsing with a guest token.
  readonly allowGuests = signal(false);

  // Every account gets Reader on its first Google sign-in; an admin can take it away to revoke access. A guest token
  // reads while guests are allowed. The API applies the same rule (AuthPolicies.CanRead).
  readonly hasAccess = computed(() => {
    const roles = this.currentUser()?.roles ?? [];
    return roles.includes(READER_ROLE) || roles.includes(ADMIN_ROLE) || (roles.includes(GUEST_ROLE) && this.allowGuests());
  });
  readonly canBrowse = computed(() => this.isAuthenticated() && this.hasAccess());
  // Song lists belong to an account, so guests can only look at the public ones.
  readonly canOwnLists = computed(() => this.canBrowse() && !this.isGuest());

  loadConfig(): Observable<AuthConfigModel> {
    return this.http
      .get<ApiResponse<AuthConfigModel>>(`${environment.apiBaseUrl}/api/auth/config`)
      .pipe(
        map((response) => response.result),
        tap((config) => this.allowGuests.set(config.allowGuests))
      );
  }

  accessToken(): string | null {
    return this.accessTokenSig();
  }

  refreshToken(): string | null {
    return this.refreshTokenSig();
  }

  // Exchanges the ID token from Google Identity Services for our own tokens. Google only proves who the user is;
  // the roles come from our database.
  loginWithGoogle(idToken: string): Observable<AccessTokenResponse> {
    const body: GoogleLoginRequest = { idToken };
    return this.http
      .post<AccessTokenResponse>(`${environment.apiBaseUrl}/api/auth/google`, body)
      .pipe(tap((tokens) => this.setTokens(tokens)));
  }

  // A token for browsing without a Google account (only the Guest role, no account behind it).
  loginAsGuest(): Observable<AccessTokenResponse> {
    return this.http
      .post<AccessTokenResponse>(`${environment.apiBaseUrl}/api/auth/guest`, {})
      .pipe(tap((tokens) => this.setTokens(tokens)));
  }

  refresh(): Observable<AccessTokenResponse> {
    const refreshToken = this.refreshTokenSig();
    if (!refreshToken) {
      throw new Error('No refresh token available.');
    }
    const body: RefreshRequest = { refreshToken };
    return this.http
      .post<AccessTokenResponse>(`${environment.apiBaseUrl}/api/auth/refresh`, body)
      .pipe(tap((tokens) => this.setTokens(tokens)));
  }

  loadCurrentUser(): Observable<CurrentUserModel> {
    return this.http
      .get<ApiResponse<CurrentUserModel>>(`${environment.apiBaseUrl}/api/users/me`)
      .pipe(
        map((response) => response.result),
        tap((user) => this.currentUser.set(user))
      );
  }

  logout(): void {
    this.accessTokenSig.set(null);
    this.refreshTokenSig.set(null);
    this.currentUser.set(null);
    localStorage.removeItem(STORAGE_KEY);
  }

  private setTokens(tokens: AccessTokenResponse): void {
    this.accessTokenSig.set(tokens.accessToken);
    this.refreshTokenSig.set(tokens.refreshToken);
    localStorage.setItem(
      STORAGE_KEY,
      JSON.stringify({ accessToken: tokens.accessToken, refreshToken: tokens.refreshToken })
    );
  }

  private readStoredTokens(): StoredTokens | null {
    const raw = localStorage.getItem(STORAGE_KEY);
    if (!raw) return null;
    try {
      return JSON.parse(raw) as StoredTokens;
    } catch {
      return null;
    }
  }
}
