import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { Router } from '@angular/router';
import type { EventSummary } from '@app/api/generated/model/eventSummary';
import { EventFilters } from '@app/events/event-filters/event-filters';
import {
  eventColumns,
  eventDefaultColumn,
  eventRowId,
  updatedAtColumn,
} from '@app/events/event-grid';
import { EventStore } from '@app/events/event-store';
import { AgGridAngular } from 'ag-grid-angular';
import type {
  CellKeyDownEvent,
  ColDef,
  FullWidthCellKeyDownEvent,
  GridReadyEvent,
} from 'ag-grid-community';
import { AllCommunityModule, themeQuartz } from 'ag-grid-community';

@Component({
  selector: 'app-technician-events',
  imports: [AgGridAngular, MatButtonModule, EventFilters],
  providers: [EventStore],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './technician-events.html',
  styleUrl: './technician-events.scss',
})
export class TechnicianEvents {
  protected readonly store = inject(EventStore);
  private readonly router = inject(Router);
  protected readonly modules = [AllCommunityModule];
  protected readonly theme = themeQuartz;
  protected readonly defaultColumn: ColDef<EventSummary> = eventDefaultColumn;
  protected readonly columns = eventColumns(updatedAtColumn);
  protected readonly rowId = eventRowId;
  constructor() {
    this.store.refresh();
  }
  /** AG Grid puts role="grid" on its internal viewport, so the name goes through the API. */
  protected gridReady(parameters: GridReadyEvent<EventSummary>): void {
    parameters.api.setGridAriaProperty('label', 'My events');
  }
  protected openRow(data: EventSummary | undefined): void {
    if (data) void this.router.navigate(['/technician/events', data.id]);
  }
  protected openKey(
    event: CellKeyDownEvent<EventSummary> | FullWidthCellKeyDownEvent<EventSummary>,
  ): void {
    if (event.event instanceof KeyboardEvent && event.event.key === 'Enter')
      this.openRow(event.data);
  }
}
