import { ChangeDetectionStrategy, Component, computed, inject, signal, viewChild } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatSlideToggle, MatSlideToggleModule } from '@angular/material/slide-toggle';
import type { MatSlideToggleChange } from '@angular/material/slide-toggle';
import { PushEnrollmentStore } from '@app/notifications/push-enrollment-store';

@Component({
  selector: 'app-push-preferences',
  imports: [MatButtonModule, MatSlideToggleModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './push-preferences.html',
  styleUrl: './push-preferences.scss',
})
export class PushPreferences {
  protected readonly push = inject(PushEnrollmentStore);
  private readonly switch = viewChild(MatSlideToggle);
  /** Shows the gesture at once; dropped when the action settles so the store decides the rest. */
  private readonly pending = signal<boolean | null>(null);
  /** Push counts as on only while this browser's subscription is bound to the current session. */
  protected readonly active = computed(
    () => this.pending() ?? this.push.current()?.boundToCurrentSession === true,
  );
  protected toggle(change: MatSlideToggleChange): void {
    this.pending.set(change.checked);
    const action = change.checked ? this.push.enable() : this.push.disable();
    void action.finally(() => {
      this.pending.set(null);
      // The switch flips its own state on click and Angular only rewrites a bound input when the
      // expression changes, so an action that leaves the store untouched would strand it in the
      // clicked position. The settled value is applied directly; its setter marks for check.
      const settled = this.switch();
      if (settled) settled.checked = this.active();
    });
  }
}
