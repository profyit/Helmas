import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { EventsService } from '@app/api/generated/api/events.service';
import type { CommentSummary } from '@app/api/generated/model/commentSummary';
import type { EventDetail as EventDetailModel } from '@app/api/generated/model/eventDetail';
import type { HistoryEntry } from '@app/api/generated/model/historyEntry';
import { AuthService } from '@app/authentication/auth.service';
import { ROLES } from '@app/authentication/roles';
import { AssignmentRequests } from '@app/events/assignment-requests/assignment-requests';
import { EventActions } from '@app/events/event-actions/event-actions';
import { EventConnection } from '@app/events/event-connection';
import { EventHistory } from '@app/events/event-history/event-history';
import { labels } from '@app/events/event-labels';
import { limits } from '@app/infrastructure/limits';
import { EMPTY, Subject, catchError, finalize, forkJoin, switchMap } from 'rxjs';

@Component({
  selector: 'app-event-detail',
  imports: [RouterLink, DatePipe, MatButtonModule, EventActions, AssignmentRequests, EventHistory],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './event-detail.html',
  styleUrl: './event-detail.scss',
})
export class EventDetail {
  private readonly api = inject(EventsService);
  private readonly live = inject(EventConnection);
  protected readonly labels = labels;
  protected readonly roleNames = ROLES;
  protected readonly auth = inject(AuthService);
  private readonly route = inject(ActivatedRoute);
  private readonly requests = new Subject<boolean>();
  private id = '';
  protected readonly detail = signal<EventDetailModel | null>(null);
  protected readonly history = signal<HistoryEntry[]>([]);
  protected readonly comments = signal<CommentSummary[]>([]);
  protected readonly historySkip = signal(0);
  protected readonly commentSkip = signal(0);
  protected readonly historyTotal = signal(0);
  protected readonly commentTotal = signal(0);
  protected readonly loading = signal(false);
  protected readonly error = signal('');
  protected readonly pageSize = limits.pageSize;
  constructor() {
    const destroyRef = inject(DestroyRef);
    this.requests
      .pipe(
        switchMap((load) => {
          if (!load || !this.id) return EMPTY;
          this.loading.set(true);
          this.error.set('');
          const id = this.id;
          return forkJoin({
            detail: this.api.getEvent({ id }),
            history: this.api.getEventHistory({
              id,
              skip: this.historySkip(),
              take: this.pageSize,
            }),
            comments: this.api.getEventComments({
              id,
              skip: this.commentSkip(),
              take: this.pageSize,
            }),
          }).pipe(
            catchError(() => {
              this.clear();
              this.error.set(
                'This event is unavailable or you no longer have access. Retry to check access.',
              );
              return EMPTY;
            }),
            finalize(() => {
              this.loading.set(false);
            }),
          );
        }),
        takeUntilDestroyed(destroyRef),
      )
      .subscribe((value) => {
        this.detail.set(value.detail);
        this.history.set(value.history.items);
        this.historyTotal.set(value.history.total);
        this.comments.set(value.comments.items);
        this.commentTotal.set(value.comments.total);
      });
    this.route.paramMap.pipe(takeUntilDestroyed(destroyRef)).subscribe((parameters) => {
      this.clear();
      this.id = parameters.get('id') ?? '';
      this.historySkip.set(0);
      this.commentSkip.set(0);
      this.refresh();
    });
    this.live.changes.pipe(takeUntilDestroyed(destroyRef)).subscribe(() => {
      this.refresh();
    });
    this.live.ended.pipe(takeUntilDestroyed(destroyRef)).subscribe(() => {
      this.requests.next(false);
      this.clear();
    });
  }
  private clear(): void {
    this.detail.set(null);
    this.history.set([]);
    this.comments.set([]);
    this.historyTotal.set(0);
    this.commentTotal.set(0);
  }
  protected refresh(): void {
    this.requests.next(true);
  }
  protected historyPage(skip: number): void {
    this.historySkip.set(Math.max(0, skip));
    this.refresh();
  }
  protected commentPage(skip: number): void {
    this.commentSkip.set(Math.max(0, skip));
    this.refresh();
  }
}
