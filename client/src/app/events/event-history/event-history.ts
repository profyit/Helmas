import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import type { HistoryEntry } from '@app/api/generated/model/historyEntry';
import { labels } from '@app/events/event-labels';
import { limits } from '@app/infrastructure/limits';

/**
 * Event history as a flow of boxes: every entry is a card and consecutive cards are joined by a
 * connector, so the page reads top to bottom as one timeline. The boxes are HTML/CSS (layout,
 * wrapping, theming and semantics) and the connector is a straight CSS line with a triangle
 * arrowhead — SVG would only earn its keep for curved or coordinate-based connections.
 */
@Component({
  selector: 'app-event-history',
  imports: [DatePipe, MatButtonModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './event-history.html',
  styleUrl: './event-history.scss',
})
export class EventHistory {
  protected readonly labels = labels;
  protected readonly pageSize = limits.pageSize;
  /** One page of entries, oldest first, so the flow reads from the first to the latest change. */
  readonly entries = input<HistoryEntry[]>([]);
  readonly total = input(0);
  readonly skip = input(0);
  readonly loading = input(false);
  /** Asks the owner for another history page; the emitted value is the new skip. */
  readonly page = output<number>();
}
