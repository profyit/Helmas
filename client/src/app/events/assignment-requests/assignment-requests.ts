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
import { MatButtonModule } from '@angular/material/button';
import { AssignmentsService } from '@app/api/generated/api/assignments.service';
import { EventCommandKind } from '@app/api/generated/model/eventCommandKind';
import type { RequestSummary } from '@app/api/generated/model/requestSummary';
import { EventCommands } from '@app/events/event-commands';
import { EventConnection } from '@app/events/event-connection';
import { EMPTY, Subject, catchError, finalize, switchMap } from 'rxjs';

@Component({
  selector: 'app-assignment-requests',
  imports: [DatePipe, MatButtonModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './assignment-requests.html',
  styleUrl: './assignment-requests.scss',
})
export class AssignmentRequests {
  readonly eventId = input<string>();
  protected readonly commands = inject(EventCommands);
  private readonly api = inject(AssignmentsService);
  private readonly live = inject(EventConnection);
  private readonly requests = new Subject<boolean>();
  protected readonly rows = signal<RequestSummary[]>([]);
  protected readonly total = signal(0);
  protected readonly skip = signal(0);
  protected readonly loading = signal(false);
  protected readonly error = signal('');
  protected readonly pageSize = 25;
  private status = 'Pending';
  constructor() {
    const destroyRef = inject(DestroyRef);
    this.requests
      .pipe(
        switchMap((load) => {
          if (!load) return EMPTY;
          this.loading.set(true);
          this.error.set('');
          const eventId = this.eventId();
          return this.api
            .listAssignmentRequests({
              skip: this.skip(),
              take: this.pageSize,
              ...(eventId ? { eventId } : {}),
              ...(this.status ? { status: this.status } : {}),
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
  protected filter(status: string): void {
    this.status = status;
    this.page(0);
  }
  protected page(skip: number): void {
    this.skip.set(Math.max(0, skip));
    this.refresh();
  }
  protected async decide(request: RequestSummary, action: string): Promise<void> {
    const kind =
      action === 'ApproveRequest'
        ? EventCommandKind.ApproveRequest
        : action === 'RejectRequest'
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
