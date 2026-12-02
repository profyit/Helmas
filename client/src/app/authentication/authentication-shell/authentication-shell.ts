import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { initializeAuthentication } from '@app/authentication/initialize-authentication';

@Component({
  selector: 'app-authentication-shell',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterOutlet],
  templateUrl: './authentication-shell.html',
  styleUrl: './authentication-shell.scss',
})
export class AuthenticationShell {
  protected readonly initialization = initializeAuthentication();
}
