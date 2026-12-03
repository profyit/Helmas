import { ChangeDetectionStrategy, Component, effect, inject } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { AuthService } from '@app/authentication/auth.service';
import { notificationPath } from '@app/notifications/notification-navigation';

@Component({
  selector: 'app-notification-landing',
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './notification-landing.html',
  styleUrl: './notification-landing.scss',
})
export class NotificationLanding {
  protected readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  constructor() {
    effect(() => {
      const id = this.route.snapshot.paramMap.get('id');
      if (this.auth.status() === 'authenticated') {
        const destination =
          id && notificationPath(`/events/${id}`) && this.auth.homePath() !== '/'
            ? `${this.auth.homePath()}/${id}`
            : this.auth.inboxPath();
        void this.router.navigateByUrl(destination);
      }
    });
  }
}
