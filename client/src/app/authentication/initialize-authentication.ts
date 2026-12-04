import { inject } from '@angular/core';
import { AuthConfig, OAuthService, OAuthStorage } from 'angular-oauth2-oidc';
import { AuthService } from './auth.service';
import { environment } from '@environments/environment';

const authentication = new WeakMap<OAuthService, Promise<void>>();

export function initializeAuthentication(): Promise<void> {
  const oauth = inject(OAuthService);
  // Configuration runs once: reconfiguring would reset discovery-derived fields
  // such as the token endpoint and break later token renewal.
  let initialization = authentication.get(oauth);
  if (!initialization) {
    initialization = configureAndInitialize(oauth);
    authentication.set(oauth, initialization);
  }
  return initialization;
}

function configureAndInitialize(oauth: OAuthService): Promise<void> {
  const auth = inject(AuthService);
  const storage = inject(OAuthStorage);
  oauth.configure(
    Object.assign(new AuthConfig(), {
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
    }),
  );
  return auth.initialize(oauth, storage);
}
