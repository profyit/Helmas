import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import type { InboxItem } from '@app/api/generated/model/inboxItem';
import type { NotificationKind } from '@app/api/generated/model/notificationKind';
import { timestampFilterParams } from '@app/events/event-grid';
import { labels } from '@app/events/event-labels';
import { InboxStore } from '@app/events/inbox-store';
import { AgGridAngular } from 'ag-grid-angular';
import type {
  ColDef,
  GetRowIdParams,
  GridReadyEvent,
  ValueFormatterParams,
} from 'ag-grid-community';
import { AllCommunityModule, themeQuartz } from 'ag-grid-community';
import { InboxRowActions } from './inbox-row-actions/inbox-row-actions';

const kindText = (parameters: ValueFormatterParams<InboxItem, NotificationKind>): string =>
  parameters.value === undefined || parameters.value === null
    ? ''
    : labels.notificationKind(parameters.value);
const stateText = (parameters: ValueFormatterParams<InboxItem, string | null | undefined>): string =>
  parameters.value ? 'Read' : 'Unread';

@Component({
  selector: 'app-notification-inbox',
  imports: [AgGridAngular, MatButtonModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './notification-inbox.html',
  styleUrl: './notification-inbox.scss',
})
export class NotificationInbox {
  protected readonly store = inject(InboxStore);
  protected readonly modules = [AllCommunityModule];
  protected readonly theme = themeQuartz;
  protected readonly defaultColumn: ColDef<InboxItem> = {
    sortable: true,
    resizable: true,
    filter: true,
    floatingFilter: true,
  };
  protected readonly columns: ColDef<InboxItem>[] = [
    { field: 'title', headerName: 'Notification', flex: 2, minWidth: 180 },
    { field: 'message', flex: 3, minWidth: 240 },
    // The enum and status columns pin the text filter: AG Grid infers `number` from the numeric
    // `kind` and `dateString` from the `readAtUtc` timestamp, which would render a spinbutton or
    // calendar for values their `filterValueGetter` supplies as label text.
    {
      field: 'kind',
      minWidth: 150,
      filter: 'agTextColumnFilter',
      valueFormatter: kindText,
      filterValueGetter: (parameters) =>
        parameters.data ? labels.notificationKind(parameters.data.kind) : '',
    },
    // The timestamp arrives as an ISO string: the column owns the `Date` conversion for the
    // filter and pins `cellDataType: false`, because an inferred `dateString` filter validates
    // those `Date` values against its string rules and would then match no row at all. The shared
    // filter params compare whole UTC days, so picking a date matches every row of that day.
    {
      field: 'createdAtUtc',
      headerName: 'Received (UTC)',
      minWidth: 210,
      cellDataType: false,
      filter: 'agDateColumnFilter',
      filterParams: timestampFilterParams,
      filterValueGetter: (parameters) =>
        parameters.data ? new Date(parameters.data.createdAtUtc) : null,
    },
    {
      field: 'readAtUtc',
      headerName: 'State',
      minWidth: 110,
      filter: 'agTextColumnFilter',
      valueFormatter: stateText,
      filterValueGetter: (parameters) => (parameters.data?.readAtUtc ? 'Read' : 'Unread'),
    },
    {
      colId: 'actions',
      headerName: 'Actions',
      minWidth: 210,
      sortable: false,
      filter: false,
      cellRenderer: InboxRowActions,
    },
  ];
  protected readonly rowId = (parameters: GetRowIdParams<InboxItem>): string => parameters.data.id;
  /** AG Grid puts role="grid" on its internal viewport, so the name goes through the API. */
  protected gridReady(parameters: GridReadyEvent<InboxItem>): void {
    parameters.api.setGridAriaProperty('label', 'Notifications');
  }
}
