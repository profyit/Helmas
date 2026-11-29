import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { ChangeDetectionStrategy, Component, inject, input, output, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import type { ListEventsRequestParams } from '@app/api/generated/api/events.service';
import { EventPriority } from '@app/api/generated/model/eventPriority';
import { EventSort } from '@app/api/generated/model/eventSort';
import { EventStatusFilter } from '@app/api/generated/model/eventStatusFilter';

import { MatDialog, MatDialogConfig } from '@angular/material/dialog';
import type { TechnicianSummary } from '@app/api/generated/model/technicianSummary';
import type { AssignmentDialogData } from '@app/events/assignment-dialog/assignment-dialog';
import { AssignmentDialog } from '@app/events/assignment-dialog/assignment-dialog';
import { limits } from '@app/infrastructure/limits';
import { firstValueFrom } from 'rxjs';

@Component({
  selector: 'app-event-filters',
  imports: [MatFormFieldModule, MatInputModule, ReactiveFormsModule, MatButtonModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './event-filters.html',
  styleUrl: './event-filters.scss',
})
export class EventFilters {
  private readonly dialogs = inject(MatDialog);
  protected readonly limits = limits;
  protected readonly statusFilter = EventStatusFilter;
  protected readonly priorityOption = EventPriority;
  protected readonly sortOption = EventSort;
  protected readonly selectedTechnician = signal('All technicians');
  readonly dispatcher = input(false);
  readonly applied = output<ListEventsRequestParams>();
  protected readonly form = new FormGroup({
    status: new FormControl<EventStatusFilter | ''>(EventStatusFilter.Active, { nonNullable: true }),
    priority: new FormControl<EventPriority | ''>('', { nonNullable: true }),
    search: new FormControl('', { nonNullable: true }),
    type: new FormControl('', { nonNullable: true }),
    technicianId: new FormControl('', { nonNullable: true }),
    sort: new FormControl<EventSort>(EventSort.ReceivedAtUtc, { nonNullable: true }),
    direction: new FormControl(true, { nonNullable: true }),
  });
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
      this.form.controls.technicianId.setValue(chosen.id);
      this.selectedTechnician.set(chosen.name);
    }
  }
  protected clearTechnician(): void {
    this.form.controls.technicianId.reset();
    this.selectedTechnician.set('All technicians');
  }
  protected apply(): void {
    const value = this.form.getRawValue();
    this.applied.emit({
      sort: value.sort,
      descending: value.direction,
      ...(value.status ? { status: value.status } : {}),
      ...(value.priority ? { priority: value.priority } : {}),
      ...(value.search ? { search: value.search } : {}),
      ...(value.type ? { type: value.type } : {}),
      ...(value.technicianId ? { technicianId: value.technicianId } : {}),
    });
  }
}
