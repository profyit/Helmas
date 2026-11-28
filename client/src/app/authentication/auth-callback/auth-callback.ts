import { ChangeDetectionStrategy, Component, effect, inject } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { OAuthService } from 'angular-oauth2-oidc';
import { AuthService } from '@app/authentication/auth.service';

@Component({
  selector: 'app-auth-callback',
  imports: [RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './auth-callback.html',
  styleUrl: './auth-callback.scss',
})
export class AuthCallback {
  protected readonly auth = inject(AuthService);
  private readonly oauth = inject(OAuthService);
  private readonly router = inject(Router);
  constructor() {
    effect(() => {
      if (
        this.auth.status() === 'authenticated' &&
        this.oauth.state === encodeURIComponent('/notifications')
      )
        void this.router.navigateByUrl('/notifications');
    });
  }
}
