import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { EventStatus } from '@app/api/generated/model/eventStatus';
import { EventPriority } from '@app/api/generated/model/eventPriority';
import { labels } from '@app/events/event-labels';
import type { SummaryCounts } from '@app/api/generated/model/summaryCounts';

/** One bordered statistic card shown below the grid; `icon` names a sprite symbol. */
interface MetricCard {
  readonly label: string;
  readonly value: number;
  readonly icon: string;
}

const metricCards = (summary: SummaryCounts): MetricCard[] => [
  { label: 'Total', value: summary.total, icon: 'metric-total' },
  { label: 'Active', value: summary.active, icon: 'metric-active' },
  { label: labels.status(EventStatus.New), value: summary.new, icon: 'metric-new' },
  { label: labels.status(EventStatus.Assigned), value: summary.assigned, icon: 'metric-assigned' },
  {
    label: labels.status(EventStatus.InProgress),
    value: summary.inProgress,
    icon: 'metric-progress',
  },
  { label: labels.status(EventStatus.Waiting), value: summary.waiting, icon: 'metric-waiting' },
  { label: labels.status(EventStatus.Closed), value: summary.closed, icon: 'metric-closed' },
  {
    label: labels.status(EventStatus.Cancelled),
    value: summary.cancelled,
    icon: 'metric-cancelled',
  },
  { label: labels.priority(EventPriority.Low), value: summary.low, icon: 'metric-low' },
  { label: labels.priority(EventPriority.Normal), value: summary.normal, icon: 'metric-normal' },
  { label: labels.priority(EventPriority.High), value: summary.high, icon: 'metric-high' },
  {
    label: labels.priority(EventPriority.Critical),
    value: summary.critical,
    icon: 'metric-critical',
  },
];

/** The event totals every role event grid shows: one card per status and priority count. */
@Component({
  selector: 'app-event-metrics',
  imports: [DatePipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './event-metrics.html',
  styleUrl: './event-metrics.scss',
})
export class EventMetrics {
  /** Totals to render; no snapshot (a failed or not yet started read) renders no region. */
  readonly summary = input<SummaryCounts | null>(null);
  protected readonly metrics = computed(() => {
    const summary = this.summary();
    return summary === null ? [] : metricCards(summary);
  });
}
