import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { AuthService } from '@app/authentication/auth.service';
import { RouterOutlet } from '@angular/router';
import { MatToolbarModule } from '@angular/material/toolbar';
import { MatCardModule } from '@angular/material/card';
import { MatButtonModule } from '@angular/material/button';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { WorkspaceConnection } from '@app/infrastructure/http/workspace-connection';
import { ThemePreference } from '@app/infrastructure/theme/theme-preference';
import { AppUpdateService } from '@app/infrastructure/updates/app-update.service';

@Component({
  imports: [RouterOutlet, MatToolbarModule, MatCardModule, MatButtonModule, MatProgressBarModule],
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
}
