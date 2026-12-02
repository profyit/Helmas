import type { ElementRef } from '@angular/core';
import { ChangeDetectionStrategy, Component, DestroyRef, inject, viewChild } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatSnackBarModule } from '@angular/material/snack-bar';
import { RouterOutlet } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { BrowserPush } from '@app/notifications/browser-push';
import { PushPreferences } from '@app/notifications/push-preferences/push-preferences';
import { EventCommands } from '@app/events/event-commands';
import { EventConnection } from '@app/events/event-connection';
import { InboxStore } from '@app/events/inbox-store';

@Component({
  selector: 'app-event-workspace',
  imports: [RouterOutlet, MatButtonModule, MatSnackBarModule, PushPreferences],
  // Workspace-wide on purpose: the inbox feed ACKs live notices and raises
  // snackbars on every section, while its grid lives on the inbox route.
  providers: [EventCommands, InboxStore],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './event-workspace.html',
  styleUrl: './event-workspace.scss',
})
export class EventWorkspace {
  private readonly routeContent = viewChild<ElementRef<HTMLElement>>('routeContent');
  protected focusView(): void {
    this.routeContent()?.nativeElement.focus();
  }
  private readonly live = inject(EventConnection);
  protected readonly commands = inject(EventCommands);
  // Injected eagerly (not only by the inbox route) so the live feed ACKs
  // notices and raises snackbars from every section of the workspace.
  protected readonly inbox = inject(InboxStore);
  constructor() {
    inject(BrowserPush)
      .messages.pipe(takeUntilDestroyed(inject(DestroyRef)))
      .subscribe(() => {
        this.live.invalidate();
      });
  }
}
