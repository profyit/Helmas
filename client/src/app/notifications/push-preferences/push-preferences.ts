import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { PushEnrollmentStore } from '@app/notifications/push-enrollment-store';

@Component({
  selector: 'app-push-preferences',
  imports: [MatButtonModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './push-preferences.html',
  styleUrl: './push-preferences.scss',
})
export class PushPreferences {
  protected readonly push = inject(PushEnrollmentStore);
}
