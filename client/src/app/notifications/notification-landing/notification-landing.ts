import { ChangeDetectionStrategy, Component, effect, inject } from '@angular/core';
import { Router } from '@angular/router';
import { AuthService } from '@app/authentication/auth.service';

@Component({
  selector: 'app-notification-landing',
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './notification-landing.html',
  styleUrl: './notification-landing.scss',
})
export class NotificationLanding {
  protected readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  constructor() {
    effect(() => {
      if (this.auth.status() === 'authenticated')
        void this.router.navigateByUrl(
          this.auth.roles().includes('Dispatcher') ? '/dispatcher/events' : '/technician/events',
        );
    });
  }
}
