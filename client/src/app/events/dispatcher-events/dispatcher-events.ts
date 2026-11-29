import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { Router } from '@angular/router';
import type { EventPriority } from '@app/api/generated/model/eventPriority';
import type { EventStatus } from '@app/api/generated/model/eventStatus';
import type { EventSummary } from '@app/api/generated/model/eventSummary';
import { EventFilters } from '@app/events/event-filters/event-filters';
import { labels } from '@app/events/event-labels';
import { EventStore } from '@app/events/event-store';
import { AgGridAngular } from 'ag-grid-angular';
import type {
  CellKeyDownEvent,
  ColDef,
  FullWidthCellKeyDownEvent,
  GetRowIdParams,
  ValueFormatterParams,
} from 'ag-grid-community';
import { AllCommunityModule, themeQuartz } from 'ag-grid-community';

const priorityText = (parameters: ValueFormatterParams<EventSummary, EventPriority>): string =>
  parameters.value === undefined || parameters.value === null
    ? ''
    : labels.priority(parameters.value);
const statusText = (parameters: ValueFormatterParams<EventSummary, EventStatus>): string =>
  parameters.value === undefined || parameters.value === null ? '' : labels.status(parameters.value);

@Component({
  selector: 'app-dispatcher-events',
  imports: [AgGridAngular, MatButtonModule, DatePipe, EventFilters],
  providers: [EventStore],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './dispatcher-events.html',
  styleUrl: './dispatcher-events.scss',
})
export class DispatcherEvents {
  protected readonly store = inject(EventStore);
  private readonly router = inject(Router);
  protected readonly modules = [AllCommunityModule];
  protected readonly theme = themeQuartz;
  protected readonly defaultColumn: ColDef<EventSummary> = { sortable: false, resizable: true };
  protected readonly columns: ColDef<EventSummary>[] = [
    { field: 'title', headerName: 'Event', flex: 2, minWidth: 200 },
    { field: 'priority', minWidth: 110, valueFormatter: priorityText },
    { field: 'status', minWidth: 110, valueFormatter: statusText },
    { field: 'type', minWidth: 120 },
    { field: 'receivedAtUtc', headerName: 'Received (UTC)', minWidth: 210 },
  ];
  protected readonly rowId = (parameters: GetRowIdParams<EventSummary>): string =>
    parameters.data.id;
  constructor() {
    this.store.refresh();
  }
  protected openRow(data: EventSummary | undefined): void {
    if (data) void this.router.navigate(['/dispatcher/events', data.id]);
  }
  protected openKey(
    event: CellKeyDownEvent<EventSummary> | FullWidthCellKeyDownEvent<EventSummary>,
  ): void {
    if (event.event instanceof KeyboardEvent && event.event.key === 'Enter')
      this.openRow(event.data);
  }
}
