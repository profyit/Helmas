import { DestroyRef, inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import type { ListEventsRequestParams } from '@app/api/generated/api/events.service';
import { EventsService } from '@app/api/generated/api/events.service';
import type { EventSummary } from '@app/api/generated/model/eventSummary';
import type { SummaryCounts } from '@app/api/generated/model/summaryCounts';
import { AuthService } from '@app/authentication/auth.service';
import { ROLES } from '@app/authentication/roles';
import { limits } from '@app/infrastructure/limits';
import { catchError, EMPTY, finalize, forkJoin, of, Subject, switchMap } from 'rxjs';
import { EventConnection } from './event-connection';

@Injectable()
export class EventStore {
  private readonly auth = inject(AuthService);
  private readonly summaryState = signal<SummaryCounts | null>(null);
  readonly summary = this.summaryState.asReadonly();
  private readonly api = inject(EventsService);
  private readonly live = inject(EventConnection, { optional: true });
  private readonly destroyRef = inject(DestroyRef);
  private readonly requests = new Subject<boolean>();
  private readonly rowsState = signal<EventSummary[]>([]);
  private readonly totalState = signal(0);
  private readonly skipState = signal(0);
  private readonly loadingState = signal(false);
  private readonly errorState = signal('');
  // The grid owns filtering and sorting: the first page loads every state, newest first, until
  // the dispatcher form narrows it to one technician.
  private filters: ListEventsRequestParams = {};
  readonly rows = this.rowsState.asReadonly();
  readonly total = this.totalState.asReadonly();
  readonly skip = this.skipState.asReadonly();
  readonly loading = this.loadingState.asReadonly();
  readonly error = this.errorState.asReadonly();
  readonly pageSize = limits.pageSize;
  constructor() {
    this.requests
      .pipe(
        switchMap((load) => {
          if (!load) return EMPTY;
          this.loadingState.set(true);
          this.errorState.set('');
          return forkJoin({
            page: this.api.listEvents({
              ...this.filters,
              skip: this.skipState(),
              take: this.pageSize,
            }),
            summary: this.auth.roles().includes(ROLES.dispatcher)
              ? this.api.getEventSummary(this.filters)
              : of(null),
          }).pipe(
            catchError(() => {
              this.rowsState.set([]);
              this.totalState.set(0);
              this.summaryState.set(null);
              this.errorState.set(
                'Events could not be loaded. Retry when the connection is available.',
              );
              return EMPTY;
            }),
            finalize(() => {
              this.loadingState.set(false);
            }),
          );
        }),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe(({ page, summary }) => {
        this.rowsState.set(page.items);
        this.totalState.set(page.total);
        this.summaryState.set(summary);
      });
    this.live?.changes.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => {
      this.refresh();
    });
    this.live?.ended.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => {
      this.clear();
    });
  }
  clear(): void {
    this.requests.next(false);
    this.rowsState.set([]);
    this.summaryState.set(null);
    this.totalState.set(0);
    this.skipState.set(0);
    this.errorState.set('');
  }
  refresh(): void {
    this.requests.next(true);
  }
  page(skip: number): void {
    this.skipState.set(Math.max(0, skip));
    this.refresh();
  }
  filter(filters: ListEventsRequestParams): void {
    this.filters = filters;
    this.skipState.set(0);
    this.refresh();
  }
}
