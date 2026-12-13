import { Injectable } from '@angular/core';
import { environment } from '../../../environments/environment';

const SCRIPT_URL = 'https://accounts.google.com/gsi/client';

// The subset of Google Identity Services (https://developers.google.com/identity/gsi/web) used here.
interface GoogleCredentialResponse {
  credential: string;
}

interface GoogleAccountsId {
  initialize(config: { client_id: string; callback: (response: GoogleCredentialResponse) => void }): void;
  renderButton(parent: HTMLElement, options: Record<string, string | number>): void;
  disableAutoSelect(): void;
}

declare global {
  interface Window {
    google?: { accounts?: { id?: GoogleAccountsId } };
  }
}

export interface GoogleButtonOptions {
  locale: string;
  dark: boolean;
  // Google accepts 200–400 px; the button is centred inside that width.
  width: number;
}

@Injectable({ providedIn: 'root' })
export class GoogleIdentityService {
  private loading?: Promise<GoogleAccountsId>;

  readonly isConfigured = environment.googleClientId.length > 0;

  // Renders Google's own "Sign in with Google" button into `parent`. `onCredential` gets the ID token (a JWT) that
  // the API verifies before issuing our tokens.
  async renderButton(
    parent: HTMLElement,
    options: GoogleButtonOptions,
    onCredential: (idToken: string) => void
  ): Promise<void> {
    const accountsId = await this.load();
    accountsId.initialize({
      client_id: environment.googleClientId,
      callback: (response) => onCredential(response.credential)
    });
    accountsId.renderButton(parent, {
      type: 'standard',
      theme: options.dark ? 'filled_black' : 'outline',
      size: 'large',
      shape: 'pill',
      text: 'signin_with',
      logo_alignment: 'left',
      locale: options.locale,
      width: Math.round(Math.min(400, Math.max(200, options.width)))
    });
  }

  // After logout, stops Google from signing the same account straight back in.
  disableAutoSelect(): void {
    window.google?.accounts?.id?.disableAutoSelect();
  }

  private load(): Promise<GoogleAccountsId> {
    this.loading ??= new Promise<GoogleAccountsId>((resolve, reject) => {
      const existing = window.google?.accounts?.id;
      if (existing) {
        resolve(existing);
        return;
      }

      const script = document.createElement('script');
      script.src = SCRIPT_URL;
      script.async = true;
      script.onload = () => {
        const accountsId = window.google?.accounts?.id;
        if (accountsId) resolve(accountsId);
        else reject(new Error('Google Identity Services did not initialise.'));
      };
      script.onerror = () => {
        this.loading = undefined;
        script.remove();
        reject(new Error('Failed to load Google Identity Services.'));
      };
      document.head.appendChild(script);
    });
    return this.loading;
  }
}
