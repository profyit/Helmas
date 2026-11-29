import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { AuthService } from '@app/authentication/auth.service';
import { ROLES } from '@app/authentication/roles';

@Component({
  selector: 'app-auth-panel',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [MatButtonModule, RouterLink],
  templateUrl: './auth-panel.html',
  styleUrl: './auth-panel.scss',
})
export class AuthPanel {
  protected readonly auth = inject(AuthService);
  protected readonly roleNames = ROLES;
  protected logout(): void { void this.auth.logout(); }
  protected login(): void { void this.auth.login(); }
}
