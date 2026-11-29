import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { RouterLink } from '@angular/router';
import { EventFilters } from '@app/events/event-filters/event-filters';
import { labels } from '@app/events/event-labels';
import { EventStore } from '@app/events/event-store';

@Component({
  selector: 'app-technician-events',
  imports: [DatePipe, RouterLink, MatButtonModule, EventFilters],
  providers: [EventStore],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './technician-events.html',
  styleUrl: './technician-events.scss',
})
export class TechnicianEvents {
  protected readonly store = inject(EventStore);
  protected readonly labels = labels;
  constructor() {
    this.store.refresh();
  }
}
