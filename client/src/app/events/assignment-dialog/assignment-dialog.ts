import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { AssignmentsService } from '@app/api/generated/api/assignments.service';
import type { TechnicianSummary } from '@app/api/generated/model/technicianSummary';
import { labels } from '@app/events/event-labels';
import { limits } from '@app/infrastructure/limits';
import { EMPTY, Subject, catchError, finalize, switchMap } from 'rxjs';

export interface AssignmentDialogData {
  title: string;
  confirmation: string;
}

@Component({
  selector: 'app-assignment-dialog',
  imports: [MatFormFieldModule, MatInputModule, ReactiveFormsModule, MatDialogModule, MatButtonModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './assignment-dialog.html',
  styleUrl: './assignment-dialog.scss',
})
export class AssignmentDialog {
  protected readonly data = inject<AssignmentDialogData>(MAT_DIALOG_DATA);
  protected readonly labels = labels;
  private readonly dialog = inject<MatDialogRef<AssignmentDialog, TechnicianSummary>>(MatDialogRef);
  private readonly api = inject(AssignmentsService);
  private readonly requests = new Subject<void>();
  protected readonly selected = new FormControl('', {
    nonNullable: true,
    validators: [(control) => Validators.required(control)],
  });
  protected readonly technicians = signal<TechnicianSummary[]>([]);
  protected readonly loading = signal(false);
  protected readonly error = signal('');
  protected readonly skip = signal(0);
  protected readonly total = signal(0);
  protected readonly pageSize = limits.pageSize;
  constructor() {
    this.requests
      .pipe(
        switchMap(() => {
          this.loading.set(true);
          this.error.set('');
          this.selected.reset();
          return this.api.listTechnicians({ skip: this.skip(), take: this.pageSize }).pipe(
            catchError(() => {
              this.technicians.set([]);
              this.error.set('Technicians could not be loaded. Retry.');
              return EMPTY;
            }),
            finalize(() => {
              this.loading.set(false);
            }),
          );
        }),
        takeUntilDestroyed(inject(DestroyRef)),
      )
      .subscribe((page) => {
        this.technicians.set(page.items);
        this.total.set(page.total);
      });
    this.page(0);
  }
  protected page(skip: number): void {
    this.skip.set(Math.max(0, skip));
    this.requests.next();
  }
  protected assign(): void {
    const technician = this.technicians().find((value) => value.id === this.selected.value);
    if (technician && !this.loading()) this.dialog.close(technician);
  }
}
