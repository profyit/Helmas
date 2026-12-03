import type { EventPriority } from '@app/api/generated/model/eventPriority';
import type { EventStatus } from '@app/api/generated/model/eventStatus';
import type { EventSummary } from '@app/api/generated/model/eventSummary';
import { labels } from '@app/events/event-labels';
import type { ColDef, GetRowIdParams, IDateFilterParams, ValueFormatterParams } from 'ag-grid-community';

const priorityText = (parameters: ValueFormatterParams<EventSummary, EventPriority>): string =>
  parameters.value === undefined || parameters.value === null
    ? ''
    : labels.priority(parameters.value);
const statusText = (parameters: ValueFormatterParams<EventSummary, EventStatus>): string =>
  parameters.value === undefined || parameters.value === null ? '' : labels.status(parameters.value);

/** The date filter parses the picked day to local midnight and its default comparator compares
 *  exact instants, so `Equals` can never match a timestamp that carries a time component.
 *  Comparing UTC calendar days makes the whole picked day match; `inRangeInclusive` keeps
 *  `Between` covering its two boundary days. `isValidDate` keeps a malformed timestamp out of
 *  `Equals`, which the comparator would otherwise score as equal to every picked day. */
export const timestampFilterParams: IDateFilterParams = {
  inRangeInclusive: true,
  isValidDate: (value) => value instanceof Date && !Number.isNaN(value.getTime()),
  comparator: (filterDate, cellValue: Date) => {
    const cellDay = Date.UTC(cellValue.getUTCFullYear(), cellValue.getUTCMonth(), cellValue.getUTCDate());
    // The filter supplies local midnight of the picked day, so its local components are that day.
    const filterDay = Date.UTC(filterDate.getFullYear(), filterDate.getMonth(), filterDate.getDate());
    return cellDay === filterDay ? 0 : cellDay < filterDay ? -1 : 1;
  },
};

/** Timestamps arrive as ISO strings: the column owns the `Date` conversion for the filter and
 *  pins `cellDataType: false`, because an inferred `dateString` filter validates those `Date`
 *  values against its string rules and would then match no row at all. */
const timestampColumn = (
  field: 'occurredAtUtc' | 'receivedAtUtc' | 'updatedAtUtc',
  headerName: string,
): ColDef<EventSummary> => ({
  field,
  headerName,
  minWidth: 210,
  cellDataType: false,
  filter: 'agDateColumnFilter',
  filterParams: timestampFilterParams,
  filterValueGetter: (parameters) => (parameters.data ? new Date(parameters.data[field]) : null),
});

export const receivedAtColumn = timestampColumn('receivedAtUtc', 'Received (UTC)');
export const updatedAtColumn = timestampColumn('updatedAtUtc', 'Updated (UTC)');
const occurredAtColumn = timestampColumn('occurredAtUtc', 'Occurred (UTC)');

/** Technician names are dispatcher-only data (`/api/v1/technicians`), so the page supplies the
 *  resolver it refreshes once the list arrives; cells fall back to the stored identifier. */
export const assignedTechnicianColumn = (
  resolveName: (id: string) => string,
): ColDef<EventSummary> => {
  const nameOf = (id: string | null | undefined): string => (id ? resolveName(id) : '');
  return {
    field: 'assignedTechnicianId',
    headerName: 'Assigned technician',
    minWidth: 240,
    filter: 'agTextColumnFilter',
    valueFormatter: (parameters: ValueFormatterParams<EventSummary, string | null | undefined>) =>
      nameOf(parameters.value),
    filterValueGetter: (parameters) => nameOf(parameters.data?.assignedTechnicianId),
  };
};

/** Shared columns for the role event grids; each page supplies its timestamp column and
 *  dispatchers additionally supply the technician column. The enum columns pin the text filter:
 *  AG Grid infers `number` from their numeric models and would otherwise render spinbuttons that
 *  cannot accept a state or priority name. */
export const eventColumns = (
  timestamp: ColDef<EventSummary>,
  assignedTechnician?: ColDef<EventSummary>,
): ColDef<EventSummary>[] => [
  { field: 'title', headerName: 'Event', flex: 2, minWidth: 200 },
  {
    field: 'priority',
    headerName: 'Priority',
    minWidth: 110,
    filter: 'agTextColumnFilter',
    valueFormatter: priorityText,
    filterValueGetter: (parameters) =>
      parameters.data ? labels.priority(parameters.data.priority) : '',
  },
  {
    field: 'status',
    headerName: 'State',
    minWidth: 110,
    filter: 'agTextColumnFilter',
    valueFormatter: statusText,
    filterValueGetter: (parameters) =>
      parameters.data ? labels.status(parameters.data.status) : '',
  },
  ...(assignedTechnician ? [assignedTechnician] : []),
  { field: 'type', headerName: 'Category', minWidth: 120 },
  occurredAtColumn,
  timestamp,
];

export const eventDefaultColumn: ColDef<EventSummary> = {
  sortable: true,
  resizable: true,
  filter: true,
  floatingFilter: true,
};

export const eventRowId = (parameters: GetRowIdParams<EventSummary>): string => parameters.data.id;
