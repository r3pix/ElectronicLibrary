import { Component, computed, inject } from '@angular/core';
import { Router, RouterLink, RouterOutlet } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatMenuModule } from '@angular/material/menu';
import { MatToolbarModule } from '@angular/material/toolbar';
import { MatTooltipModule } from '@angular/material/tooltip';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { AuthService } from './core/services/auth.service';
import { GoogleIdentityService } from './core/services/google-identity.service';
import { LayoutService } from './core/services/layout.service';
import { LanguageService, SupportedLanguage } from './core/services/language.service';
import { ThemeService } from './core/services/theme.service';

@Component({
  selector: 'app-root',
  imports: [
    RouterOutlet,
    RouterLink,
    MatToolbarModule,
    MatButtonModule,
    MatIconModule,
    MatMenuModule,
    MatTooltipModule,
    TranslatePipe
  ],
  templateUrl: './app.html',
  styleUrl: './app.scss'
})
export class App {
  protected readonly authService = inject(AuthService);
  protected readonly languageService = inject(LanguageService);
  protected readonly themeService = inject(ThemeService);
  protected readonly layout = inject(LayoutService);
  private readonly router = inject(Router);
  private readonly googleIdentity = inject(GoogleIdentityService);
  private readonly translate = inject(TranslateService);

  protected readonly displayName = computed(() => {
    const user = this.authService.currentUser();
    if (!user) return '';
    if (this.authService.isGuest()) return this.translate.instant('app.guest');
    const fullName = `${user.firstName} ${user.lastName}`.trim();
    return fullName || user.email;
  });

  setLanguage(lang: SupportedLanguage): void {
    this.languageService.use(lang);
  }

  logout(): void {
    this.authService.logout();
    this.googleIdentity.disableAutoSelect();
    void this.router.navigate(['/login']);
  }
}
