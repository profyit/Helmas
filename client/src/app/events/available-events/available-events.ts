import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { form, FormField, FormRoot, maxLength } from '@angular/forms/signals';
import { MatButtonModule } from '@angular/material/button';
import { AssignmentsService } from '@app/api/generated/api/assignments.service';
import type { AvailableEvent } from '@app/api/generated/model/availableEvent';
import { EventCommandKind } from '@app/api/generated/model/eventCommandKind';
import { EventCommands } from '@app/events/event-commands';
import { EventConnection } from '@app/events/event-connection';
import { EMPTY, Subject, catchError, finalize, switchMap } from 'rxjs';

@Component({
  selector: 'app-available-events',
  imports: [MatButtonModule, FormField, FormRoot],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './available-events.html',
  styleUrl: './available-events.scss',
})
export class AvailableEvents {
  private readonly api = inject(AssignmentsService);
  private readonly live = inject(EventConnection);
  protected readonly commands = inject(EventCommands);
  private readonly requests = new Subject<boolean>();
  protected readonly rows = signal<AvailableEvent[]>([]);
  protected readonly total = signal(0);
  protected readonly skip = signal(0);
  protected readonly loading = signal(false);
  protected readonly error = signal('');
  protected readonly pageSize = 25;
  private readonly searchModel = signal({ title: '' });
  protected readonly searchForm = form(
    this.searchModel,
    (schema) => {
      maxLength(schema.title, 200);
    },
    {
      submission: {
        action: () => {
          this.filter();
          return Promise.resolve(undefined);
        },
      },
    },
  );
  private search = '';
  constructor() {
    const destroyRef = inject(DestroyRef);
    this.requests
      .pipe(
        switchMap((load) => {
          if (!load) return EMPTY;
          this.loading.set(true);
          this.error.set('');
          return this.api
            .listAvailableEvents({
              skip: this.skip(),
              take: this.pageSize,
              ...(this.search ? { search: this.search } : {}),
            })
            .pipe(
              catchError(() => {
                this.rows.set([]);
                this.error.set('Available events could not be loaded. Retry.');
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
    this.refresh();
  }
  protected filter(): void {
    this.search = this.searchModel().title;
    this.page(0);
  }
  protected refresh(): void {
    this.requests.next(true);
  }
  protected page(skip: number): void {
    this.skip.set(Math.max(0, skip));
    this.refresh();
  }
  protected async request(event: AvailableEvent): Promise<void> {
    await this.commands.execute(event.id, {
      expectedVersion: event.version,
      kind: EventCommandKind.CreateRequest,
    });
  }
}
