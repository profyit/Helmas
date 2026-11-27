import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { EMPTY, catchError, forkJoin, switchMap } from 'rxjs';
import { EventsService } from '@app/api/generated/api/events.service';
import type { EventDetail as EventDetailModel } from '@app/api/generated/model/eventDetail';
import type { HistoryEntry } from '@app/api/generated/model/historyEntry';

@Component({
  selector: 'app-event-detail',
  imports: [RouterLink, DatePipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './event-detail.html',
  styleUrl: './event-detail.scss',
})
export class EventDetail {
  private readonly api = inject(EventsService);
  private readonly route = inject(ActivatedRoute);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly detail = signal<EventDetailModel | null>(null);
  protected readonly history = signal<HistoryEntry[]>([]);
  protected readonly error = signal('');
  constructor() {
    this.route.paramMap.pipe(switchMap(parameters => {
      const id = parameters.get('id');
      if (!id) return EMPTY;
      this.detail.set(null); this.error.set('');
      return forkJoin({ detail: this.api.getEvent({ id }), history: this.api.getEventHistory({ id, skip: 0, take: 100 }) })
        .pipe(catchError(() => { this.error.set('This event is unavailable or you no longer have access.'); return EMPTY; }));
    }), takeUntilDestroyed(this.destroyRef)).subscribe(value => { this.detail.set(value.detail); this.history.set(value.history.items); });
  }
}
