import { ChangeDetectionStrategy, Component, effect, inject } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '@app/authentication/auth.service';
import { notificationReturnPath } from '@app/notifications/notification-navigation';
import { OAuthService } from 'angular-oauth2-oidc';

@Component({
  selector: 'app-auth-callback',
  imports: [RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './auth-callback.html',
  styleUrl: './auth-callback.scss',
})
export class AuthCallback {
  protected readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly oauth = inject(OAuthService);
  constructor() {
    // The signed-in user lands directly in their workspace; the link below is the fallback.
    effect(() => {
      if (this.auth.status() === 'authenticated')
        void this.router.navigateByUrl(
          notificationReturnPath(this.oauth.state ?? '') ?? this.auth.homePath(),
        );
    });
  }
}
