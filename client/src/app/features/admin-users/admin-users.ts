import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatTableModule } from '@angular/material/table';
import { MatTooltipModule } from '@angular/material/tooltip';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ToastrService } from 'ngx-toastr';
import { finalize } from 'rxjs';
import { ADMIN_ROLE, READER_ROLE, UserWithRolesModel } from '../../core/models/auth.model';
import { AuthService } from '../../core/services/auth.service';
import { LayoutService } from '../../core/services/layout.service';
import { UsersService } from '../../core/services/users.service';

@Component({
  selector: 'app-admin-users',
  imports: [MatCheckboxModule, MatProgressBarModule, MatTableModule, MatTooltipModule, TranslatePipe],
  templateUrl: './admin-users.html',
  styleUrl: './admin-users.scss'
})
export class AdminUsers implements OnInit {
  private readonly usersService = inject(UsersService);
  private readonly authService = inject(AuthService);
  private readonly toastr = inject(ToastrService);
  private readonly translate = inject(TranslateService);

  readonly READER_ROLE = READER_ROLE;
  readonly ADMIN_ROLE = ADMIN_ROLE;
  private readonly layout = inject(LayoutService);

  readonly isHandset = this.layout.isHandset;
  // On a phone the name moves under the email instead of taking its own column.
  readonly displayedColumns = computed(() =>
    this.isHandset() ? ['email', 'reader', 'admin'] : ['email', 'name', 'reader', 'admin']
  );

  readonly users = signal<UserWithRolesModel[]>([]);
  readonly loading = signal(false);
  // Ids of rows with a save in flight, so their checkboxes can't be toggled twice.
  readonly saving = signal<ReadonlySet<string>>(new Set());

  ngOnInit(): void {
    this.loading.set(true);
    this.usersService
      .list()
      .pipe(finalize(() => this.loading.set(false)))
      .subscribe({
        next: (users) => this.users.set(users),
        error: () => this.toastr.error(this.translate.instant('users.toast.loadFailed'))
      });
  }

  hasRole(user: UserWithRolesModel, role: string): boolean {
    return user.roles.includes(role);
  }

  // The API refuses this too: an admin removing their own Admin role could leave nobody to manage access.
  isOwnAdminRole(user: UserWithRolesModel, role: string): boolean {
    return role === ADMIN_ROLE && user.email === this.authService.currentUser()?.email;
  }

  isSaving(user: UserWithRolesModel): boolean {
    return this.saving().has(user.id);
  }

  toggleRole(user: UserWithRolesModel, role: string, checked: boolean): void {
    const roles = checked ? [...new Set([...user.roles, role])] : user.roles.filter((r) => r !== role);

    this.setSaving(user.id, true);
    this.usersService
      .setRoles(user.id, roles)
      .pipe(finalize(() => this.setSaving(user.id, false)))
      .subscribe({
        next: (updated) => {
          this.users.update((users) => users.map((u) => (u.id === updated.id ? updated : u)));
          this.toastr.success(this.translate.instant('users.toast.saved', { email: updated.email }));
        },
        error: () => {
          // Re-set the list so the checkbox snaps back to the saved state.
          this.users.update((users) => [...users]);
          this.toastr.error(this.translate.instant('users.toast.saveFailed'));
        }
      });
  }

  displayName(user: UserWithRolesModel): string {
    return `${user.firstName} ${user.lastName}`.trim();
  }

  private setSaving(id: string, saving: boolean): void {
    this.saving.update((current) => {
      const next = new Set(current);
      if (saving) next.add(id);
      else next.delete(id);
      return next;
    });
  }
}
