import { inject } from '@angular/core';
import { AuthConfig, OAuthService, OAuthStorage } from 'angular-oauth2-oidc';
import { AuthService } from './auth.service';
import { environment } from '@environments/environment';

let authentication: Promise<void> | undefined;

export function initializeAuthentication(): Promise<void> {
  // Configuration runs once: reconfiguring would reset discovery-derived fields
  // such as the token endpoint and break later token renewal.
  authentication ??= configureAndInitialize();
  return authentication;
}

function configureAndInitialize(): Promise<void> {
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
