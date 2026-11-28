import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  inject,
  input,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog, MatDialogConfig } from '@angular/material/dialog';
import { EventCommandKind } from '@app/api/generated/model/eventCommandKind';
import type { EventDetail } from '@app/api/generated/model/eventDetail';
import type { TechnicianSummary } from '@app/api/generated/model/technicianSummary';
import type { AssignmentDialogData } from '@app/events/assignment-dialog/assignment-dialog';
import { AssignmentDialog } from '@app/events/assignment-dialog/assignment-dialog';
import { ConfirmationDialog } from '@app/events/confirmation-dialog/confirmation-dialog';
import { EventCommands } from '@app/events/event-commands';
import { firstValueFrom } from 'rxjs';

@Component({
  selector: 'app-event-actions',
  imports: [ReactiveFormsModule, MatButtonModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './event-actions.html',
  styleUrl: './event-actions.scss',
})
export class EventActions {
  readonly detail = input.required<EventDetail>();
  protected readonly commands = inject(EventCommands);
  private readonly dialogs = inject(MatDialog);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly preparing = signal(false);
  protected readonly error = signal('');
  protected readonly comment = new FormControl('', {
    nonNullable: true,
    validators: [(control) => Validators.required(control), Validators.maxLength(2000)],
  });
  protected readonly commentForm = new FormGroup({ comment: this.comment });
  readonly loading = input(false);
  protected readonly priority = new FormControl('High', { nonNullable: true });
  protected allowed(action: string): boolean {
    return this.detail().event.allowedActions?.includes(action) ?? false;
  }
  protected async assign(reassign: boolean): Promise<void> {
    this.preparing.set(true);
    this.error.set('');
    try {
      const configuration = new MatDialogConfig<AssignmentDialogData>();
      configuration.data = {
        title: reassign ? 'Reassign event' : 'Assign event',
        confirmation: 'Confirm assignment',
      };
      const dialog = this.dialogs.open<AssignmentDialog, AssignmentDialogData, TechnicianSummary>(
        AssignmentDialog,
        configuration,
      );
      // Enable the trigger before Material restores focus at the end of closing.
      dialog
        .beforeClosed()
        .pipe(takeUntilDestroyed(this.destroyRef))
        .subscribe(() => {
          this.preparing.set(false);
        });
      const chosen = await firstValueFrom(dialog.afterClosed());
      if (chosen)
        await this.commands.execute(this.detail().event.id, {
          expectedVersion: this.detail().event.version,
          kind: reassign ? EventCommandKind.Reassign : EventCommandKind.Assign,
          technicianId: chosen.id,
        });
    } catch {
      this.error.set('Technicians could not be loaded. Retry.');
    } finally {
      this.preparing.set(false);
    }
  }
  protected async transition(trigger: string): Promise<void> {
    if (trigger === 'Close' || trigger === 'Cancel') {
      const configuration = new MatDialogConfig<string>();
      configuration.data = trigger;
      const confirmed = await firstValueFrom(
        this.dialogs
          .open<ConfirmationDialog, string, boolean>(ConfirmationDialog, configuration)
          .afterClosed(),
      );
      if (!confirmed) return;
    }
    await this.commands.execute(this.detail().event.id, {
      expectedVersion: this.detail().event.version,
      kind: EventCommandKind.Transition,
      trigger,
    });
  }
  protected async changePriority(): Promise<void> {
    await this.commands.execute(this.detail().event.id, {
      expectedVersion: this.detail().event.version,
      kind: EventCommandKind.ChangePriority,
      priority: this.priority.value,
    });
  }
  protected async addComment(): Promise<void> {
    if (this.comment.invalid) {
      this.comment.markAsTouched();
      return;
    }
    if (
      await this.commands.execute(this.detail().event.id, {
        expectedVersion: this.detail().event.version,
        kind: EventCommandKind.AddComment,
        text: this.comment.value,
      })
    )
      this.comment.reset();
  }
}
