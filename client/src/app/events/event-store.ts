import { DestroyRef, inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatSnackBar } from '@angular/material/snack-bar';
import { EMPTY, Subject, catchError, finalize, forkJoin, switchMap } from 'rxjs';
import { EventsService } from '@app/api/generated/api/events.service';
import { NotificationsService } from '@app/api/generated/api/notifications.service';
import type { EventSummary } from '@app/api/generated/model/eventSummary';
import type { InboxItem } from '@app/api/generated/model/inboxItem';

@Injectable()
export class EventStore {
  private readonly eventsApi = inject(EventsService);
  private readonly inboxApi = inject(NotificationsService);
  private readonly snackbar = inject(MatSnackBar);
  private readonly destroyRef = inject(DestroyRef);
  private readonly requests = new Subject<boolean>();
  private readonly rowsState = signal<EventSummary[]>([]);
  private readonly inboxState = signal<InboxItem[]>([]);
  private readonly totalState = signal(0);
  private readonly skipState = signal(0);
  private readonly loadingState = signal(false);
  private readonly errorState = signal('');
  private readonly pendingNotices = new Set<string>();
  private readonly shownNotices = new Set<string>();
  readonly rows = this.rowsState.asReadonly();
  readonly inbox = this.inboxState.asReadonly();
  readonly total = this.totalState.asReadonly();
  readonly skip = this.skipState.asReadonly();
  readonly loading = this.loadingState.asReadonly();
  readonly error = this.errorState.asReadonly();
  readonly pageSize = 25;

  constructor() {
    this.requests.pipe(switchMap(load => {
      if (!load) return EMPTY;
      this.loadingState.set(true);
      this.errorState.set('');
      return forkJoin({ page: this.eventsApi.listEvents({ skip: this.skipState(), take: this.pageSize }),
        inbox: this.inboxApi.listNotifications({ skip: 0, take: this.pageSize }) }).pipe(
        catchError(() => { this.errorState.set('Events could not be loaded. Retry when the connection is available.'); return EMPTY; }),
        finalize(() => { this.loadingState.set(false); }));
    }), takeUntilDestroyed(this.destroyRef)).subscribe(({ page, inbox }) => {
      this.rowsState.set(page.items);
      this.totalState.set(page.total);
      this.inboxState.set(inbox.items);
      for (const item of inbox.items) {
        if (this.pendingNotices.delete(item.id) && !this.shownNotices.has(item.id)) {
          this.remember(this.shownNotices, item.id);
          this.snackbar.open(item.message, 'Dismiss');
        }
      }
    });
  }

  clear(): void {
    this.requests.next(false);
    this.rowsState.set([]); this.inboxState.set([]); this.totalState.set(0); this.skipState.set(0);
    this.errorState.set(''); this.pendingNotices.clear(); this.shownNotices.clear();
  }
  private remember(history: Set<string>, id: string): void {
    history.add(id);
    if (history.size > this.noticeHistorySize) {
      const oldest = history.values().next().value;
      if (oldest !== undefined) history.delete(oldest);
    }
  }
  private readonly noticeHistorySize = 100;

  refresh(): void { this.requests.next(true); }
  page(skip: number): void { this.skipState.set(Math.max(0, skip)); this.refresh(); }
  notification(id: string): void { this.remember(this.pendingNotices, id); this.refresh(); }
}
