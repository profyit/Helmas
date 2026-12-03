import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { AssignmentsService } from '@app/api/generated/api/assignments.service';
import type { TechnicianSummary } from '@app/api/generated/model/technicianSummary';
import { EventConnection } from '@app/events/event-connection';
import { labels } from '@app/events/event-labels';
import { TechnicianEventList } from '@app/events/technician-event-list/technician-event-list';
import { limits } from '@app/infrastructure/limits';
import { EMPTY, Subject, catchError, finalize, switchMap } from 'rxjs';

@Component({
  selector: 'app-technicians',
  imports: [MatButtonModule, TechnicianEventList],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './technicians.html',
  styleUrl: './technicians.scss',
})
export class Technicians {
  private readonly api = inject(AssignmentsService);
  protected readonly labels = labels;
  private readonly live = inject(EventConnection);
  private readonly requests = new Subject<boolean>();
  protected readonly rows = signal<TechnicianSummary[]>([]);
  protected readonly skip = signal(0);
  protected readonly total = signal(0);
  protected readonly loading = signal(false);
  protected readonly error = signal('');
  protected readonly expandedTechnician = signal<string | null>(null);
  protected readonly pageSize = limits.pageSize;
  constructor() {
    const destroyRef = inject(DestroyRef);
    this.requests
      .pipe(
        switchMap((load) => {
          if (!load) return EMPTY;
          this.loading.set(true);
          this.error.set('');
          return this.api.listTechnicians({ skip: this.skip(), take: this.pageSize }).pipe(
            catchError(() => {
              this.rows.set([]);
              this.error.set('Technicians could not be loaded. Retry.');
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
      this.expandedTechnician.set(null);
    });
    this.refresh();
  }
  protected refresh(): void {
    this.requests.next(true);
  }
  protected page(skip: number): void {
    this.expandedTechnician.set(null);
    this.skip.set(Math.max(0, skip));
    this.refresh();
  }
  protected toggleEvents(id: string): void {
    this.expandedTechnician.update((current) => (current === id ? null : id));
  }
}
