import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { AuthConfig, OAuthService, OAuthStorage } from 'angular-oauth2-oidc';
import { AuthPanel } from '@app/authentication/auth-panel/auth-panel';
import { AuthService } from '@app/authentication/auth.service';
import { environment } from '@environments/environment';

@Component({
  selector: 'app-authentication-shell',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AuthPanel, RouterOutlet],
  templateUrl: './authentication-shell.html',
  styleUrl: './authentication-shell.scss',
})
export class AuthenticationShell {
  private readonly oauth = inject(OAuthService);
  private readonly auth = inject(AuthService);
  private readonly storage = inject(OAuthStorage);

  constructor() {
    this.oauth.configure(Object.assign(new AuthConfig(), {
      issuer: environment.oidcAuthority,
      clientId: environment.oidcClientId,
      redirectUri: `${location.origin}/auth/callback`,
      postLogoutRedirectUri: `${location.origin}/`,
      responseType: 'code',
      scope: 'openid profile roles offline_access events.api',
      requireHttps: true,
      strictDiscoveryDocumentValidation: true,
      showDebugInformation: false,
      sessionChecksEnabled: false,
      useSilentRefresh: false,
      clockSkewInSec: 0,
    }));
    void this.auth.initialize(this.oauth, this.storage);
  }
}
