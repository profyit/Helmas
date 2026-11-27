import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import type { OnInit } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { environment } from '@environments/environment';
import { AuthService } from '@app/authentication/auth.service';

@Component({
  selector: 'app-sign-out',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [MatButtonModule, RouterLink],
  templateUrl: './sign-out.html',
  styleUrl: './sign-out.scss',
})
export class SignOut implements OnInit {
  private readonly auth = inject(AuthService);
  private readonly route = inject(ActivatedRoute);
  protected readonly endpoint = new URL('/connect/logout', environment.oidcAuthority).href;
  protected readonly csrf = signal('');
  protected readonly error = signal('');
  protected readonly parameters = ['id_token_hint', 'client_id', 'post_logout_redirect_uri', 'state'].flatMap(name => {
    const value = this.route.snapshot.queryParamMap.get(name);
    return value === null ? [] : [{ name, value }];
  });

  ngOnInit(): void {
    void this.auth.csrfToken().then(token => { this.csrf.set(token); })
      .catch(() => { this.error.set('The identity service is unavailable. Retry when connected.'); });
  }
}
