import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { AuthPanel } from '@app/authentication/auth-panel/auth-panel';
import { initializeAuthentication } from '@app/authentication/initialize-authentication';

@Component({
  selector: 'app-authentication-shell',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AuthPanel, RouterOutlet],
  templateUrl: './authentication-shell.html',
  styleUrl: './authentication-shell.scss',
})
export class AuthenticationShell {
  protected readonly initialization = initializeAuthentication();
}
