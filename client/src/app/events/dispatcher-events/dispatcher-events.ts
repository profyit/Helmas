import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { Router } from '@angular/router';
import { AssignmentsService } from '@app/api/generated/api/assignments.service';
import type { EventSummary } from '@app/api/generated/model/eventSummary';
import { EventFilters } from '@app/events/event-filters/event-filters';
import {
  assignedTechnicianColumn,
  eventColumns,
  eventDefaultColumn,
  eventRowId,
  receivedAtColumn,
} from '@app/events/event-grid';
import { EventMetrics } from '@app/events/event-metrics/event-metrics';
import { EventStore } from '@app/events/event-store';
import { limits } from '@app/infrastructure/limits';
import { AgGridAngular } from 'ag-grid-angular';
import type { CellKeyDownEvent, ColDef, FullWidthCellKeyDownEvent, GridApi, GridReadyEvent } from 'ag-grid-community';
import { AllCommunityModule, themeQuartz } from 'ag-grid-community';

@Component({
  selector: 'app-dispatcher-events',
  imports: [AgGridAngular, EventFilters, EventMetrics, MatButtonModule],
  providers: [EventStore],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './dispatcher-events.html',
  styleUrl: './dispatcher-events.scss',
})
export class DispatcherEvents {
  protected readonly store = inject(EventStore);
  private readonly router = inject(Router);
  private readonly assignments = inject(AssignmentsService);
  protected readonly modules = [AllCommunityModule];
  protected readonly theme = themeQuartz;
  protected readonly defaultColumn: ColDef<EventSummary> = eventDefaultColumn;
  private readonly technicianNames = signal<ReadonlyMap<string, string>>(new Map());
  private gridApi: GridApi<EventSummary> | null = null;
  protected readonly columns = eventColumns(
    receivedAtColumn,
    assignedTechnicianColumn((id) => this.technicianNames().get(id) ?? id),
  );
  protected readonly rowId = eventRowId;
  constructor() {
    this.store.refresh();
    this.assignments
      .listTechnicians({ take: limits.maxPageSize })
      .pipe(takeUntilDestroyed(inject(DestroyRef)))
      .subscribe({
        next: (page) => {
          this.technicianNames.set(
            new Map(page.items.map((technician) => [technician.id, technician.name])),
          );
          // The columns stay fixed so a late name list cannot reset the grid's filter and sort
          // state; re-rendering makes the formatter resolve the names that just arrived.
          this.gridApi?.refreshCells({ force: true });
        },
        // Without a name the cell falls back to the stored technician identifier.
        error: () => undefined,
      });
  }
  /** AG Grid puts role="grid" on its internal viewport, so the name goes through the API. */
  protected gridReady(parameters: GridReadyEvent<EventSummary>): void {
    this.gridApi = parameters.api;
    parameters.api.setGridAriaProperty('label', 'Field events');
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
