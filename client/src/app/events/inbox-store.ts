import { DestroyRef, inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatSnackBar } from '@angular/material/snack-bar';
import { NotificationsService } from '@app/api/generated/api/notifications.service';
import type { InboxItem } from '@app/api/generated/model/inboxItem';
import { limits } from '@app/infrastructure/limits';
import { catchError, EMPTY, finalize, Subject, switchMap, takeUntil } from 'rxjs';
import { EventConnection } from './event-connection';

@Injectable()
export class InboxStore {
  private readonly api = inject(NotificationsService);
  private readonly live = inject(EventConnection);
  private readonly snackbar = inject(MatSnackBar);
  private readonly destroyRef = inject(DestroyRef);
  private readonly requests = new Subject<boolean>();
  private readonly rows = signal<InboxItem[]>([]);
  private readonly failure = signal('');
  private readonly waiting = signal(false);
  private readonly offset = signal(0);
  private readonly count = signal(0);
  private readonly pending = new Set<string>();
  private readonly acknowledged = new Set<string>();
  private readonly acknowledging = new Set<string>();
  private readonly shown = new Set<string>();
  private readonly noticeHistorySize = 100;
  readonly items = this.rows.asReadonly();
  readonly error = this.failure.asReadonly();
  readonly loading = this.waiting.asReadonly();
  readonly skip = this.offset.asReadonly();
  readonly total = this.count.asReadonly();
  readonly pageSize = limits.pageSize;
  constructor() {
    this.requests
      .pipe(
        switchMap((load) => {
          if (!load) return EMPTY;
          this.waiting.set(true);
          this.failure.set('');
          return this.api.listNotifications({ skip: this.offset(), take: this.pageSize }).pipe(
            catchError(() => {
              this.failure.set('Notifications could not be loaded. Retry.');
              return EMPTY;
            }),
            finalize(() => {
              this.waiting.set(false);
            }),
          );
        }),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((page) => {
        this.rows.set(page.items);
        this.count.set(page.total);
        for (const item of page.items) {
          if (item.acknowledgementEligible && !item.acknowledgedAtUtc) this.acknowledge(item.id);
          if (this.pending.delete(item.id) && !this.shown.has(item.id)) {
            this.remember(this.shown, item.id);
            this.snackbar.open(item.message, 'Dismiss');
          }
        }
      });
    this.live.changes.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => {
      this.refresh();
    });
    this.live.notifications.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((id) => {
      this.remember(this.pending, id);
      this.offset.set(0);
      this.refresh();
    });
    this.live.ended.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => {
      this.requests.next(false);
      this.rows.set([]);
      this.offset.set(0);
      this.count.set(0);
      this.failure.set('');
      this.acknowledged.clear();
      this.acknowledging.clear();
      this.pending.clear();
      this.shown.clear();
    });
    this.refresh();
  }
  refresh(): void {
    this.requests.next(true);
  }
  page(skip: number): void {
    this.offset.set(Math.max(0, skip));
    this.refresh();
  }
  markRead(id: string): void {
    this.api
      .markNotificationRead({ id })
      .pipe(takeUntil(this.live.ended), takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.refresh();
        },
        error: () => {
          this.failure.set('Read status could not be saved. Retry.');
        },
      });
  }
  private acknowledge(id: string): void {
    if (this.acknowledged.has(id) || this.acknowledging.has(id)) return;
    this.acknowledging.add(id);
    this.api
      .acknowledgeNotification({ id })
      .pipe(
        takeUntil(this.live.ended),
        takeUntilDestroyed(this.destroyRef),
        finalize(() => {
          this.acknowledging.delete(id);
        }),
      )
      .subscribe({
        next: () => {
          this.remember(this.acknowledged, id);
        },
        // Fallback remains eligible. A later snapshot/reconnect retries this ACK.
        error: () => {
          this.acknowledging.delete(id);
        },
      });
  }
  private remember(history: Set<string>, id: string): void {
    history.add(id);
    if (history.size > this.noticeHistorySize) {
      const oldest = history.values().next().value;
      if (oldest !== undefined) history.delete(oldest);
    }
  }
}
