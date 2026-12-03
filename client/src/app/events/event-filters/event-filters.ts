import { ChangeDetectionStrategy, Component, inject, output, signal } from '@angular/core';
import { form, FormRoot } from '@angular/forms/signals';
import { MatButtonModule } from '@angular/material/button';
import type { ListEventsRequestParams } from '@app/api/generated/api/events.service';

import { MatDialog, MatDialogConfig } from '@angular/material/dialog';
import type { TechnicianSummary } from '@app/api/generated/model/technicianSummary';
import type { AssignmentDialogData } from '@app/events/assignment-dialog/assignment-dialog';
import { AssignmentDialog } from '@app/events/assignment-dialog/assignment-dialog';
import { firstValueFrom } from 'rxjs';

interface EventFilterModel {
  technicianId: string;
}

@Component({
  selector: 'app-event-filters',
  imports: [MatButtonModule, FormRoot],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './event-filters.html',
  styleUrl: './event-filters.scss',
})
export class EventFilters {
  private readonly dialogs = inject(MatDialog);
  protected readonly selectedTechnician = signal('All technicians');
  readonly applied = output<ListEventsRequestParams>();
  private readonly model = signal<EventFilterModel>({ technicianId: '' });
  // Parent coordinator: runs the one submit action; every other filter lives in the grid.
  protected readonly filters = form(this.model, {
    submission: {
      action: () => {
        this.apply();
        return Promise.resolve(undefined);
      },
    },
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
      this.model.update((value) => ({ ...value, technicianId: chosen.id }));
      this.selectedTechnician.set(chosen.name);
    }
  }
  protected clearTechnician(): void {
    this.model.update((value) => ({ ...value, technicianId: '' }));
    this.selectedTechnician.set('All technicians');
  }
  private apply(): void {
    const technicianId = this.model().technicianId;
    this.applied.emit(technicianId ? { technicianId } : {});
  }
}
