import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { RouterLink } from '@angular/router';
import type { InboxItem } from '@app/api/generated/model/inboxItem';
import { AuthService } from '@app/authentication/auth.service';
import { ROLES } from '@app/authentication/roles';
import { InboxStore } from '@app/events/inbox-store';
import type { ICellRendererParams } from 'ag-grid-community';
import type { ICellRendererAngularComp } from 'ag-grid-angular';

/** Row actions of the inbox grid: open the linked event and mark a notice read. */
@Component({
  selector: 'app-inbox-row-actions',
  imports: [RouterLink, MatButtonModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './inbox-row-actions.html',
  styleUrl: './inbox-row-actions.scss',
})
export class InboxRowActions implements ICellRendererAngularComp {
  private readonly inbox = inject(InboxStore);
  private readonly auth = inject(AuthService);
  protected readonly item = signal<InboxItem | undefined>(undefined);
  protected readonly eventPath = computed(() =>
    this.auth.roles().includes(ROLES.dispatcher) ? '/dispatcher/events' : '/technician/events',
  );
  agInit(parameters: ICellRendererParams<InboxItem>): void {
    this.item.set(parameters.data);
  }
  refresh(parameters: ICellRendererParams<InboxItem>): boolean {
    // Hand the row back to the grid: a fresh instance always shows the new state.
    this.item.set(parameters.data);
    return false;
  }
  protected markRead(): void {
    const item = this.item();
    if (item) this.inbox.markRead(item.id);
  }
}
