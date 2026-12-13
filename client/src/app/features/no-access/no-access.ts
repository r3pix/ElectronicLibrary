import { Component, inject } from '@angular/core';
import { Router } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { TranslatePipe } from '@ngx-translate/core';
import { AuthService } from '../../core/services/auth.service';
import { GoogleIdentityService } from '../../core/services/google-identity.service';

// Signed in with Google, but the account has neither Reader nor Admin (an admin took the access away).
@Component({
  selector: 'app-no-access',
  imports: [MatButtonModule, MatCardModule, TranslatePipe],
  template: `
    <div class="page">
      <mat-card class="card">
        <mat-card-header>
          <mat-card-title>{{ 'noAccess.title' | translate }}</mat-card-title>
        </mat-card-header>
        <mat-card-content>
          <p>{{ 'noAccess.message' | translate: { email: authService.currentUser()?.email ?? '' } }}</p>
        </mat-card-content>
        <mat-card-actions align="end">
          <button mat-button (click)="logout()">{{ 'app.logout' | translate }}</button>
        </mat-card-actions>
      </mat-card>
    </div>
  `,
  styles: `
    .page {
      display: flex;
      justify-content: center;
      padding-top: 4rem;
    }

    @media (max-width: 599.98px) {
      .page {
        padding-top: 1.5rem;
      }
    }

    .card {
      width: 100%;
      max-width: 420px;
    }
  `
})
export class NoAccess {
  protected readonly authService = inject(AuthService);
  private readonly googleIdentity = inject(GoogleIdentityService);
  private readonly router = inject(Router);

  logout(): void {
    this.authService.logout();
    this.googleIdentity.disableAutoSelect();
    void this.router.navigate(['/login']);
  }
}
