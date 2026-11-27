import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { DatePipe } from '@angular/common';
import { Router } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatSnackBarModule } from '@angular/material/snack-bar';
import { AgGridAngular } from 'ag-grid-angular';
import { AllCommunityModule, themeQuartz } from 'ag-grid-community';
import type { ColDef, GetRowIdParams, CellKeyDownEvent, FullWidthCellKeyDownEvent } from 'ag-grid-community';
import type { EventSummary } from '@app/api/generated/model/eventSummary';
import { EventStore } from '@app/events/event-store';
import { EventConnection } from '@app/events/event-connection';

@Component({
  selector: 'app-dispatcher-events',
  imports: [AgGridAngular, MatButtonModule, MatSnackBarModule, DatePipe],
  providers: [EventStore, EventConnection],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './dispatcher-events.html',
  styleUrl: './dispatcher-events.scss',
})
export class DispatcherEvents {
  protected readonly store = inject(EventStore);
  protected readonly live = inject(EventConnection);
  private readonly router = inject(Router);
  protected readonly modules = [AllCommunityModule];
  protected readonly theme = themeQuartz;
  protected readonly defaultColumn: ColDef<EventSummary> = { sortable: false, resizable: true };
  protected readonly columns: ColDef<EventSummary>[] = [
    { field: 'title', headerName: 'Event', flex: 2, minWidth: 200 },
    { field: 'priority', minWidth: 110 }, { field: 'status', minWidth: 110 },
    { field: 'type', minWidth: 120 }, { field: 'receivedAtUtc', headerName: 'Received (UTC)', minWidth: 210 },
  ];
  protected readonly rowId = (parameters: GetRowIdParams<EventSummary>): string => parameters.data.id;
  constructor() { this.live.start(); }
  protected openRow(data: EventSummary | undefined): void {
    if (data) void this.router.navigate(['/dispatcher/events', data.id]);
  }
  protected openKey(event: CellKeyDownEvent<EventSummary> | FullWidthCellKeyDownEvent<EventSummary>): void {
    if (event.event instanceof KeyboardEvent && event.event.key === 'Enter') this.openRow(event.data);
  }
}
