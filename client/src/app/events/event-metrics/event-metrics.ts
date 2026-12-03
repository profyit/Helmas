import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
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
  { label: 'New', value: summary.new, icon: 'metric-new' },
  { label: 'Assigned', value: summary.assigned, icon: 'metric-assigned' },
  { label: 'In progress', value: summary.inProgress, icon: 'metric-progress' },
  { label: 'Waiting', value: summary.waiting, icon: 'metric-waiting' },
  { label: 'Closed', value: summary.closed, icon: 'metric-closed' },
  { label: 'Cancelled', value: summary.cancelled, icon: 'metric-cancelled' },
  { label: 'Low', value: summary.low, icon: 'metric-low' },
  { label: 'Normal', value: summary.normal, icon: 'metric-normal' },
  { label: 'High', value: summary.high, icon: 'metric-high' },
  { label: 'Critical', value: summary.critical, icon: 'metric-critical' },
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
  /** Opening words of the as-of note: the dispatcher page names its filter form. */
  readonly scopeNote = input('Totals');
  protected readonly metrics = computed(() => {
    const summary = this.summary();
    return summary === null ? [] : metricCards(summary);
  });
}
