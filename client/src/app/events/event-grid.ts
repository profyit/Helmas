import type { EventPriority } from '@app/api/generated/model/eventPriority';
import type { EventStatus } from '@app/api/generated/model/eventStatus';
import type { EventSummary } from '@app/api/generated/model/eventSummary';
import { labels } from '@app/events/event-labels';
import type { ColDef, GetRowIdParams, ValueFormatterParams } from 'ag-grid-community';

const priorityText = (parameters: ValueFormatterParams<EventSummary, EventPriority>): string =>
  parameters.value === undefined || parameters.value === null
    ? ''
    : labels.priority(parameters.value);
const statusText = (parameters: ValueFormatterParams<EventSummary, EventStatus>): string =>
  parameters.value === undefined || parameters.value === null ? '' : labels.status(parameters.value);

/** Shared columns for the role event grids; each page supplies its own timestamp column. */
export const eventColumns = (timestamp: ColDef<EventSummary>): ColDef<EventSummary>[] => [
  { field: 'title', headerName: 'Event', flex: 2, minWidth: 200 },
  {
    field: 'priority',
    headerName: 'Priority',
    minWidth: 110,
    valueFormatter: priorityText,
    filterValueGetter: (parameters) =>
      parameters.data ? labels.priority(parameters.data.priority) : '',
  },
  {
    field: 'status',
    headerName: 'State',
    minWidth: 110,
    valueFormatter: statusText,
    filterValueGetter: (parameters) =>
      parameters.data ? labels.status(parameters.data.status) : '',
  },
  { field: 'type', headerName: 'Category', minWidth: 120 },
  timestamp,
];

export const receivedAtColumn: ColDef<EventSummary> = {
  field: 'receivedAtUtc',
  headerName: 'Received (UTC)',
  minWidth: 210,
  filter: 'agDateColumnFilter',
  filterValueGetter: (parameters) =>
    parameters.data ? new Date(parameters.data.receivedAtUtc) : null,
};

export const updatedAtColumn: ColDef<EventSummary> = {
  field: 'updatedAtUtc',
  headerName: 'Updated (UTC)',
  minWidth: 210,
  filter: 'agDateColumnFilter',
  filterValueGetter: (parameters) =>
    parameters.data ? new Date(parameters.data.updatedAtUtc) : null,
};

export const eventDefaultColumn: ColDef<EventSummary> = {
  sortable: true,
  resizable: true,
  filter: true,
  floatingFilter: true,
};

export const eventRowId = (parameters: GetRowIdParams<EventSummary>): string => parameters.data.id;
