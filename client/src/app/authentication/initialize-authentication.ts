import { inject } from '@angular/core';
import { AuthConfig, OAuthService, OAuthStorage } from 'angular-oauth2-oidc';
import { AuthService } from './auth.service';
import { environment } from '@environments/environment';

export function initializeAuthentication(): Promise<void> {
  const oauth = inject(OAuthService);
  const auth = inject(AuthService);
  const storage = inject(OAuthStorage);
  oauth.configure(Object.assign(new AuthConfig(), {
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
  return auth.initialize(oauth, storage);
}
