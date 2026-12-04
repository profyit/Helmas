import { HttpClient } from '@angular/common/http';
import { computed, DestroyRef, inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { BrowserPush } from '@app/notifications/browser-push';
import { notificationPath } from '@app/notifications/notification-navigation';
import { environment } from '@environments/environment';
import type { OAuthService, OAuthStorage } from 'angular-oauth2-oidc';
import { filter, firstValueFrom } from 'rxjs';
import { ROLES } from './roles';

interface HumanSession {
  userId: string;
  name: string;
  sessionId: string;
  expiresAtUtc: string;
  roles: string[];
}

@Injectable({ providedIn: 'root' })
export class AuthService {
  private oauth: OAuthService | undefined;
  private readonly browserPush = inject(BrowserPush);
  readonly userId = computed(() => this.session()?.userId ?? '');
  private readonly http = inject(HttpClient);
  private readonly destroyRef = inject(DestroyRef);
  private readonly session = signal<HumanSession | null>(null);
  private refreshing: Promise<string> | undefined;
  private generation = 0;
  private initialization: Promise<void> | undefined;
  private readonly statusState = signal<'loading' | 'signed-out' | 'authenticated' | 'error'>(
    'signed-out',
  );
  readonly status = this.statusState.asReadonly();
  private readonly messageState = signal('Sign in to access your workspace.');
  readonly message = this.messageState.asReadonly();
  readonly displayName = computed(() => this.session()?.name ?? '');
  readonly roles = computed(() => this.session()?.roles ?? []);
  /** The signed-in user's workspace root; '/' when no workspace role applies. */
  readonly homePath = computed(() => {
    if (this.roles().includes(ROLES.dispatcher)) return '/dispatcher/events';
    if (this.roles().includes(ROLES.technician)) return '/technician/events';
    return '/';
  });
  /** The signed-in user's notification inbox; '/' when no workspace role applies. */
  readonly inboxPath = computed(() => {
    if (this.roles().includes(ROLES.dispatcher)) return '/dispatcher/inbox';
    if (this.roles().includes(ROLES.technician)) return '/technician/inbox';
    return '/';
  });

  private get client(): OAuthService {
    if (!this.oauth) throw new Error('Authentication has not initialized.');
    return this.oauth;
  }

  /** Shares one initialization result so route guards cannot restart the PKCE flow. */
  initialize(oauth: OAuthService, storage: OAuthStorage): Promise<void> {
    this.initialization ??= this.initializeSession(oauth, storage);
    return this.initialization;
  }

  private async initializeSession(oauth: OAuthService, storage: OAuthStorage): Promise<void> {
    if (this.oauth) return;
    this.oauth = oauth;
    oauth.events
      .pipe(
        filter((event) => event.type === 'token_expires'),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe(() => {
        void this.renew().catch(() => undefined);
      });
    this.statusState.set('loading');
    try {
      if (location.pathname === '/auth/callback')
        await this.client.loadDiscoveryDocumentAndTryLogin();
      else await this.client.loadDiscoveryDocument();
      if (this.client.hasValidAccessToken()) {
        this.session.set(
          await firstValueFrom(
            this.http.get<HumanSession>(`${environment.apiBaseUrl}/api/v1/auth/session`),
          ),
        );
        this.statusState.set('authenticated');
        this.messageState.set('Signed in.');
      } else this.statusState.set('signed-out');
    } catch {
      this.clear();
      this.statusState.set('error');
      this.messageState.set(
        'Sign-in is unavailable or the sign-in response was rejected. Try again.',
      );
    } finally {
      // The Angular login page is an intermediate navigation in the same PKCE flow.
      if (location.pathname !== '/sign-in') {
        storage.removeItem('nonce');
        storage.removeItem('PKCE_verifier');
      }
    }
  }

  async login(): Promise<void> {
    this.statusState.set('loading');
    try {
      await this.client.loadDiscoveryDocument();
      this.client.initCodeFlow(notificationPath(location.pathname) ?? '');
    } catch {
      this.statusState.set('error');
      this.messageState.set('The sign-in service is unavailable. Try again.');
    }
  }

  async csrfToken(): Promise<string> {
    const result = await firstValueFrom(
      this.http.get<{ requestToken: string }>(
        `${environment.apiBaseUrl}/api/v1/account/antiforgery`,
        { withCredentials: true },
      ),
    );
    return result.requestToken;
  }

  /** Establishes the Identity cookie; the OIDC callback obtains the workspace tokens separately. */
  async submitCredentials(email: string, password: string): Promise<void> {
    const token = await this.csrfToken();
    await firstValueFrom(
      this.http.post(
        `${environment.apiBaseUrl}/api/v1/account/login`,
        { email, password },
        { withCredentials: true, headers: { 'X-CSRF-TOKEN': token } },
      ),
    );
  }

  /** Returns a usable bearer token, renewing when possible; an empty string means none is available. */
  token(): Promise<string> {
    if (!this.oauth) return Promise.resolve('');
    if (this.client.hasValidAccessToken()) return Promise.resolve(this.client.getAccessToken());
    if (!this.client.getRefreshToken()) return Promise.resolve('');
    return this.renew();
  }

  /** Shares one refresh within this tab and rejects results from a session ended during renewal. */
  renew(): Promise<string> {
    if (this.refreshing) return this.refreshing;
    const generation = this.generation;
    this.refreshing = this.client
      .refreshToken()
      .then(() => {
        if (generation !== this.generation) {
          this.client.logOut(true);
          throw new Error('The session ended during renewal.');
        }
        return this.client.getAccessToken();
      })
      .catch(() => {
        if (generation !== this.generation) throw new Error('The session ended during renewal.');
        this.clear();
        this.statusState.set('error');
        this.messageState.set('Your session could not be renewed. Sign in again.');
        throw new Error('Authentication renewal failed.');
      })
      .finally(() => {
        this.refreshing = undefined;
      });
    return this.refreshing;
  }

  /** Ends local access and attempts remote revocation; browser unsubscribe requires server approval. */
  async logout(): Promise<void> {
    const cleanup = this.browserPush.captureCleanup(this.userId());
    this.generation++;
    this.session.set(null);
    this.statusState.set('loading');
    let revoked = false;
    try {
      const response = await firstValueFrom(
        this.http.post<unknown>(`${environment.apiBaseUrl}/api/v1/auth/logout`, null, {
          observe: 'response',
          timeout: environment.timing.logoutTimeoutMs,
        }),
      );
      revoked = true;
      if (response.headers.get('X-Push-Unsubscribe-Allowed') === 'true') {
        try {
          await cleanup();
        } catch {
          this.messageState.set(
            'The server session was revoked; browser push cleanup could not be confirmed.',
          );
        }
      }
    } catch {
      this.messageState.set(
        'Signed out locally. Remote session and push revocation are unconfirmed; reconnect to the identity service to finish sign-out.',
      );
    }
    this.browserPush.clearOwner();
    if (revoked) {
      try {
        await this.endIdentitySession();
        this.messageState.set('Signed out.');
      } catch {
        this.messageState.set(
          'Signed out of the workspace. The identity service session could not be cleared; sign in again to finish sign-out.',
        );
      }
    }
    this.statusState.set('signed-out');
    this.client.logOut(true);
  }

  /** Ends the Identity SSO session with an antiforgery-protected POST. */
  private async endIdentitySession(): Promise<void> {
    const parameters = new URLSearchParams({ client_id: environment.oidcClientId });
    const idToken = this.client.getIdToken();
    if (idToken) {
      parameters.set('id_token_hint', idToken);
      parameters.set('post_logout_redirect_uri', `${location.origin}/`);
    }
    const requestToken = await this.csrfToken();
    await firstValueFrom(
      this.http.post<string>(
        new URL('/connect/logout', environment.oidcAuthority).href,
        parameters.toString(),
        {
          headers: {
            'Content-Type': 'application/x-www-form-urlencoded',
            'X-CSRF-TOKEN': requestToken,
          },
          withCredentials: true,
          observe: 'response',
          responseType: 'text',
          timeout: environment.timing.logoutTimeoutMs,
        },
      ),
    );
  }

  /** Invalidates in-flight renewal and clears local credentials without claiming remote revocation. */
  private clear(): void {
    this.browserPush.clearOwner();
    this.generation++;
    this.session.set(null);
    this.client.logOut(true);
  }
}
