export interface GoogleLoginRequest {
  idToken: string;
}

// Shape of the API's /api/auth/google and /api/auth/refresh responses (the Identity bearer token response).
export interface AccessTokenResponse {
  tokenType: string;
  accessToken: string;
  expiresIn: number;
  refreshToken: string;
}

export interface RefreshRequest {
  refreshToken: string;
}

export interface CurrentUserModel {
  email: string;
  firstName: string;
  lastName: string;
  roles: string[];
}

// From GET /api/auth/config, loaded before anyone signs in.
export interface AuthConfigModel {
  allowGuests: boolean;
}

export const ADMIN_ROLE = 'Admin';
export const READER_ROLE = 'Reader';
// Only in guest tokens (POST /api/auth/guest); never assigned to an account.
export const GUEST_ROLE = 'Guest';
export const ALL_ROLES = [READER_ROLE, ADMIN_ROLE] as const;

export interface UserWithRolesModel {
  id: string;
  email: string;
  firstName: string;
  lastName: string;
  roles: string[];
}
