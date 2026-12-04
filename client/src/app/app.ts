import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { AuthService } from '@app/authentication/auth.service';
import { ROLES } from '@app/authentication/roles';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { MatToolbarModule } from '@angular/material/toolbar';
import { MatCardModule } from '@angular/material/card';
import { MatButtonModule } from '@angular/material/button';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { WorkspaceConnection } from '@app/infrastructure/http/workspace-connection';
import { ThemePreference } from '@app/infrastructure/theme/theme-preference';
import { AppUpdateService } from '@app/infrastructure/updates/app-update.service';
import { EventConnection } from '@app/events/event-connection';
import { PushPreferences } from '@app/notifications/push-preferences/push-preferences';

@Component({
  imports: [
    RouterOutlet,
    RouterLink,
    RouterLinkActive,
    MatToolbarModule,
    MatCardModule,
    MatButtonModule,
    MatProgressBarModule,
    PushPreferences,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  selector: 'app-root',
  styleUrl: './app.scss',
  templateUrl: './app.html',
})
export class App {
  protected readonly auth = inject(AuthService);
  protected readonly theme = inject(ThemePreference);
  protected readonly connection = inject(WorkspaceConnection);
  protected readonly updates = inject(AppUpdateService);
  protected readonly live = inject(EventConnection);
  private readonly router = inject(Router);
  protected readonly isDispatcher = computed(() => this.auth.roles().includes(ROLES.dispatcher));
  protected readonly isTechnician = computed(() => this.auth.roles().includes(ROLES.technician));
  protected readonly inWorkspace = computed(() => this.isDispatcher() || this.isTechnician());
  protected readonly showWelcome = computed(
    () => this.auth.status() !== 'authenticated' || !this.inWorkspace(),
  );
  protected readonly userInitial = computed(() =>
    this.auth.displayName().slice(0, 1).toUpperCase(),
  );
  protected readonly userRoles = computed(() => this.auth.roles().join(', '));

  protected login(): void {
    void this.auth.login();
  }
  protected logout(): void {
    // Leave the workspace immediately; revocation finishes in the background.
    const finishing = this.auth.logout();
    void this.router.navigateByUrl('/');
    void finishing;
  }
}
