import {
  ChangeDetectionStrategy,
  Component,
  effect,
  inject,
  input,
  untracked,
} from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { RouterLink } from '@angular/router';
import { EventStatusFilter } from '@app/api/generated/model/eventStatusFilter';
import { labels } from '@app/events/event-labels';
import { EventStore } from '@app/events/event-store';

@Component({
  selector: 'app-technician-event-list',
  imports: [RouterLink, MatButtonModule],
  providers: [EventStore],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './technician-event-list.html',
  styleUrl: './technician-event-list.scss',
})
export class TechnicianEventList {
  readonly technicianId = input.required<string>();
  readonly technicianName = input.required<string>();
  protected readonly store = inject(EventStore);
  protected readonly labels = labels;

  constructor() {
    effect(() => {
      const technicianId = this.technicianId();
      // Paging reads inside the store must not become dependencies of the input filter effect.
      untracked(() => {
        this.store.filter({ technicianId, status: EventStatusFilter.Active });
      });
    });
  }
}
