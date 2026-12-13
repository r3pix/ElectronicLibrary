import { HttpErrorResponse } from '@angular/common/http';
import { Component, ElementRef, afterNextRender, inject, signal, viewChild } from '@angular/core';
import { Router } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatCardModule } from '@angular/material/card';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { Observable, finalize, switchMap } from 'rxjs';
import { AuthService } from '../../core/services/auth.service';
import { GoogleIdentityService } from '../../core/services/google-identity.service';
import { LanguageService } from '../../core/services/language.service';
import { ThemeService } from '../../core/services/theme.service';

@Component({
  selector: 'app-login',
  imports: [MatButtonModule, MatCardModule, MatIconModule, MatProgressBarModule, TranslatePipe],
  templateUrl: './login.html',
  styleUrl: './login.scss'
})
export class Login {
  private readonly authService = inject(AuthService);
  private readonly googleIdentity = inject(GoogleIdentityService);
  private readonly languageService = inject(LanguageService);
  private readonly themeService = inject(ThemeService);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);

  private readonly googleButton = viewChild<ElementRef<HTMLElement>>('googleButton');

  readonly configured = this.googleIdentity.isConfigured;
  readonly allowGuests = this.authService.allowGuests;
  readonly loading = signal(false);
  readonly errorMessage = signal<string | null>(null);

  constructor() {
    afterNextRender(() => {
      const button = this.googleButton()?.nativeElement;
      if (!button) return;

      const options = {
        locale: this.languageService.currentLang() ?? 'en',
        dark: this.themeService.theme() === 'dark',
        width: button.clientWidth
      };
      this.googleIdentity
        .renderButton(button, options, (idToken) => this.signIn(idToken))
        .catch(() => this.errorMessage.set(this.translate.instant('auth.login.googleUnavailable')));
    });
  }

  continueAsGuest(): void {
    this.completeSignIn(this.authService.loginAsGuest());
  }

  private signIn(idToken: string): void {
    this.completeSignIn(this.authService.loginWithGoogle(idToken));
  }

  private completeSignIn(tokens: Observable<unknown>): void {
    this.loading.set(true);
    this.errorMessage.set(null);

    tokens
      // The roles decide where to go (the library, or the no-access page), so load them before navigating.
      .pipe(
        switchMap(() => this.authService.loadCurrentUser()),
        finalize(() => this.loading.set(false))
      )
      .subscribe({
        next: () => void this.router.navigate(['/']),
        error: (error: unknown) => {
          this.authService.logout();
          // Status 0: no answer at all (API not running, wrong port, untrusted dev certificate), as opposed to the API
          // rejecting the Google token.
          const unreachable = error instanceof HttpErrorResponse && error.status === 0;
          this.errorMessage.set(this.translate.instant(unreachable ? 'auth.login.apiUnreachable' : 'auth.login.failed'));
        }
      });
  }
}
