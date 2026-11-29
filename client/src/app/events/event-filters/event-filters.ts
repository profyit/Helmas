import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { ChangeDetectionStrategy, Component, inject, input, output, signal } from '@angular/core';
import { apply, form, FormField, FormRoot, maxLength, schema } from '@angular/forms/signals';
import { MatButtonModule } from '@angular/material/button';
import type { ListEventsRequestParams } from '@app/api/generated/api/events.service';
import { EventPriority } from '@app/api/generated/model/eventPriority';
import { EventSort } from '@app/api/generated/model/eventSort';
import { EventStatusFilter } from '@app/api/generated/model/eventStatusFilter';

import { MatDialog, MatDialogConfig } from '@angular/material/dialog';
import type { TechnicianSummary } from '@app/api/generated/model/technicianSummary';
import type { AssignmentDialogData } from '@app/events/assignment-dialog/assignment-dialog';
import { AssignmentDialog } from '@app/events/assignment-dialog/assignment-dialog';
import { enumValue } from '@app/events/event-values';
import { limits } from '@app/infrastructure/limits';
import { firstValueFrom } from 'rxjs';

interface EventFilterModel {
  status: string;
  priority: string;
  search: string;
  type: string;
  technicianId: string;
  sort: string;
  direction: string;
}

// Each filtered control owns its own validation rules; the form applies them below.
const titleSchema = schema<string>((path) => {
  maxLength(path, limits.titleLength, {
    message: `Search titles are limited to ${limits.titleLength.toString()} characters.`,
  });
});
const categorySchema = schema<string>((path) => {
  maxLength(path, limits.typeLength, {
    message: `Categories are limited to ${limits.typeLength.toString()} characters.`,
  });
});

@Component({
  selector: 'app-event-filters',
  imports: [MatFormFieldModule, MatInputModule, FormField, FormRoot, MatButtonModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './event-filters.html',
  styleUrl: './event-filters.scss',
})
export class EventFilters {
  private readonly dialogs = inject(MatDialog);
  protected readonly statusFilter = EventStatusFilter;
  protected readonly priorityOption = EventPriority;
  protected readonly sortOption = EventSort;
  protected readonly selectedTechnician = signal('All technicians');
  readonly dispatcher = input(false);
  readonly applied = output<ListEventsRequestParams>();
  private readonly model = signal<EventFilterModel>({
    status: String(EventStatusFilter.Active),
    priority: '',
    search: '',
    type: '',
    technicianId: '',
    sort: String(EventSort.ReceivedAtUtc),
    direction: 'desc',
  });
  // Parent coordinator: applies each control's schema and runs the one submit action.
  protected readonly filters = form(
    this.model,
    (root) => {
      apply(root.search, titleSchema);
      apply(root.type, categorySchema);
    },
    {
      submission: {
        action: () => {
          this.apply();
          return Promise.resolve(undefined);
        },
      },
    },
  );
  protected async chooseTechnician(): Promise<void> {
    const configuration = new MatDialogConfig<AssignmentDialogData>();
    configuration.data = { title: 'Filter by technician', confirmation: 'Use technician' };
    const chosen = await firstValueFrom(
      this.dialogs
        .open<AssignmentDialog, AssignmentDialogData, TechnicianSummary>(
          AssignmentDialog,
          configuration,
        )
        .afterClosed(),
    );
    if (chosen) {
      this.model.update((value) => ({ ...value, technicianId: chosen.id }));
      this.selectedTechnician.set(chosen.name);
    }
  }
  protected clearTechnician(): void {
    this.model.update((value) => ({ ...value, technicianId: '' }));
    this.selectedTechnician.set('All technicians');
  }
  private apply(): void {
    const value = this.model();
    const status = enumValue<EventStatusFilter>(EventStatusFilter, value.status);
    const priority = enumValue<EventPriority>(EventPriority, value.priority);
    this.applied.emit({
      sort: enumValue<EventSort>(EventSort, value.sort) ?? EventSort.ReceivedAtUtc,
      descending: value.direction === 'desc',
      ...(status !== undefined ? { status } : {}),
      ...(priority !== undefined ? { priority } : {}),
      ...(value.search ? { search: value.search } : {}),
      ...(value.type ? { type: value.type } : {}),
      ...(value.technicianId ? { technicianId: value.technicianId } : {}),
    });
  }
}
