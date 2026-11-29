import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { DatePipe } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  effect,
  inject,
  input,
  signal,
  untracked,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { form, FormField } from '@angular/forms/signals';
import { MatButtonModule } from '@angular/material/button';
import { AssignmentsService } from '@app/api/generated/api/assignments.service';
import { AssignmentRequestStatus } from '@app/api/generated/model/assignmentRequestStatus';
import { EventAction } from '@app/api/generated/model/eventAction';
import { EventCommandKind } from '@app/api/generated/model/eventCommandKind';
import type { RequestSummary } from '@app/api/generated/model/requestSummary';
import { EventCommands } from '@app/events/event-commands';
import { EventConnection } from '@app/events/event-connection';
import { labels } from '@app/events/event-labels';
import { enumValue } from '@app/events/event-values';
import { limits } from '@app/infrastructure/limits';
import { EMPTY, Subject, catchError, finalize, switchMap } from 'rxjs';

const DECISION_LABELS: Partial<Record<EventAction, string>> = {
  [EventAction.RequestApproved]: 'Approve',
  [EventAction.RequestRejected]: 'Reject',
  [EventAction.RequestWithdrawn]: 'Withdraw',
};

@Component({
  selector: 'app-assignment-requests',
  imports: [MatFormFieldModule, MatInputModule, DatePipe, MatButtonModule, FormField],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './assignment-requests.html',
  styleUrl: './assignment-requests.scss',
})
export class AssignmentRequests {
  readonly eventId = input<string>();
  protected readonly commands = inject(EventCommands);
  protected readonly labels = labels;
  protected readonly requestStatus = AssignmentRequestStatus;
  private readonly api = inject(AssignmentsService);
  private readonly live = inject(EventConnection);
  private readonly requests = new Subject<boolean>();
  protected readonly rows = signal<RequestSummary[]>([]);
  protected readonly total = signal(0);
  protected readonly skip = signal(0);
  protected readonly loading = signal(false);
  protected readonly error = signal('');
  protected readonly pageSize = limits.pageSize;
  private readonly model = signal({ status: String(AssignmentRequestStatus.Pending) });
  protected readonly statusForm = form(this.model);
  private appliedStatus = this.model().status;
  constructor() {
    const destroyRef = inject(DestroyRef);
    this.requests
      .pipe(
        switchMap((load) => {
          if (!load) return EMPTY;
          this.loading.set(true);
          this.error.set('');
          const eventId = this.eventId();
          const status = enumValue<AssignmentRequestStatus>(AssignmentRequestStatus, this.model().status);
          return this.api
            .listAssignmentRequests({
              skip: this.skip(),
              take: this.pageSize,
              ...(eventId ? { eventId } : {}),
              ...(status !== undefined ? { status } : {}),
            })
            .pipe(
              catchError(() => {
                this.rows.set([]);
                this.error.set('Requests could not be loaded. Retry.');
                return EMPTY;
              }),
              finalize(() => {
                this.loading.set(false);
              }),
            );
        }),
        takeUntilDestroyed(destroyRef),
      )
      .subscribe((page) => {
        this.rows.set(page.items);
        this.total.set(page.total);
      });
    this.live.changes.pipe(takeUntilDestroyed(destroyRef)).subscribe(() => {
      this.refresh();
    });
    this.live.ended.pipe(takeUntilDestroyed(destroyRef)).subscribe(() => {
      this.requests.next(false);
      this.rows.set([]);
      this.total.set(0);
    });
    // The status control owns its value; the parent reacts when the user changes it.
    effect(() => {
      const status = this.model().status;
      if (status === this.appliedStatus) return;
      this.appliedStatus = status;
      this.page(0);
    });
    effect(() => {
      this.eventId();
      this.skip.set(0);
      untracked(() => {
        this.refresh();
      });
    });
  }
  protected refresh(): void {
    this.requests.next(true);
  }
  protected page(skip: number): void {
    this.skip.set(Math.max(0, skip));
    this.refresh();
  }
  protected decideLabel(action: EventAction): string {
    return DECISION_LABELS[action] ?? '';
  }
  protected async decide(request: RequestSummary, action: EventAction): Promise<void> {
    const kind =
      action === EventAction.RequestApproved
        ? EventCommandKind.ApproveRequest
        : action === EventAction.RequestRejected
          ? EventCommandKind.RejectRequest
          : EventCommandKind.WithdrawRequest;
    await this.commands.execute(request.eventId, {
      expectedVersion: request.eventVersion,
      kind,
      requestId: request.id,
      requestVersion: request.version,
    });
  }
}
