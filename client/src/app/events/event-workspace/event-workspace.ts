import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatSnackBarModule } from '@angular/material/snack-bar';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AuthService } from '@app/authentication/auth.service';
import { EventCommands } from '@app/events/event-commands';
import { EventConnection } from '@app/events/event-connection';
import { InboxStore } from '@app/events/inbox-store';

@Component({
  selector: 'app-event-workspace',
  imports: [
    RouterLink,
    RouterLinkActive,
    RouterOutlet,
    MatButtonModule,
    MatSnackBarModule,
    DatePipe,
  ],
  providers: [EventConnection, EventCommands, InboxStore],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './event-workspace.html',
  styleUrl: './event-workspace.scss',
})
export class EventWorkspace {
  protected readonly live = inject(EventConnection);
  protected readonly commands = inject(EventCommands);
  protected readonly inbox = inject(InboxStore);
  protected readonly auth = inject(AuthService);
  constructor() {
    this.live.start();
  }
}
