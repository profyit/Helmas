import { ChangeDetectionStrategy, Component, effect, inject } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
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
  private readonly router = inject(Router);
  constructor() {
    // The signed-in user lands directly in their workspace; the link below is the fallback.
    effect(() => {
      if (this.auth.status() === 'authenticated')
        void this.router.navigateByUrl(this.auth.homePath());
    });
  }
}
