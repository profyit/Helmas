import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  inject,
  input,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import {
  apply,
  form,
  FormField,
  FormRoot,
  maxLength,
  required,
  schema,
} from '@angular/forms/signals';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog, MatDialogConfig } from '@angular/material/dialog';
import { EventAction } from '@app/api/generated/model/eventAction';
import { EventCommandKind } from '@app/api/generated/model/eventCommandKind';
import { EventPriority } from '@app/api/generated/model/eventPriority';
import { EventTrigger } from '@app/api/generated/model/eventTrigger';
import type { EventDetail } from '@app/api/generated/model/eventDetail';
import type { TechnicianSummary } from '@app/api/generated/model/technicianSummary';
import type { AssignmentDialogData } from '@app/events/assignment-dialog/assignment-dialog';
import { AssignmentDialog } from '@app/events/assignment-dialog/assignment-dialog';
import { ConfirmationDialog } from '@app/events/confirmation-dialog/confirmation-dialog';
import { EventCommands } from '@app/events/event-commands';
import { labels } from '@app/events/event-labels';
import { enumValue } from '@app/events/event-values';
import { limits } from '@app/infrastructure/limits';
import { firstValueFrom } from 'rxjs';

// The comment control owns its validation; the form below applies it and coordinates submit.
const commentSchema = schema<string>((path) => {
  required(path, { message: 'Enter a comment.' });
  maxLength(path, limits.commentLength, {
    message: `Enter a comment of at most ${limits.commentLength.toString()} characters.`,
  });
});

@Component({
  selector: 'app-event-actions',
  imports: [MatFormFieldModule, MatInputModule, FormField, FormRoot, MatButtonModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './event-actions.html',
  styleUrl: './event-actions.scss',
})
export class EventActions {
  readonly detail = input.required<EventDetail>();
  protected readonly commands = inject(EventCommands);
  private readonly dialogs = inject(MatDialog);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly labels = labels;
  protected readonly actions = EventAction;
  protected readonly priorityOption = EventPriority;
  protected readonly preparing = signal(false);
  protected readonly error = signal('');
  protected readonly transitions = [
    { action: EventAction.Start, trigger: EventTrigger.Start },
    { action: EventAction.Wait, trigger: EventTrigger.Wait },
    { action: EventAction.Resume, trigger: EventTrigger.Resume },
    { action: EventAction.Close, trigger: EventTrigger.Close },
    { action: EventAction.Cancel, trigger: EventTrigger.Cancel },
  ];
  private readonly commentModel = signal({ comment: '' });
  protected readonly commentForm = form(
    this.commentModel,
    (root) => {
      apply(root.comment, commentSchema);
    },
    {
      submission: {
        action: () => {
          void this.addComment();
          return Promise.resolve(undefined);
        },
      },
    },
  );
  private readonly priorityModel = signal({ priority: String(EventPriority.High) });
  protected readonly priorityForm = form(this.priorityModel);
  readonly loading = input(false);
  protected allowed(action: EventAction): boolean {
    return this.detail().event.allowedActions?.includes(action) ?? false;
  }
  protected async assign(reassign: boolean): Promise<void> {
    const target = this.detail().event;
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
      const chosen = await firstValueFrom(
        dialog.afterClosed().pipe(takeUntilDestroyed(this.destroyRef)),
        { defaultValue: undefined },
      );
      if (chosen && !this.destroyRef.destroyed)
        await this.commands.execute(target.id, {
          expectedVersion: target.version,
          kind: reassign ? EventCommandKind.Reassign : EventCommandKind.Assign,
          technicianId: chosen.id,
        });
    } catch {
      this.error.set('Technicians could not be loaded. Retry.');
    } finally {
      this.preparing.set(false);
    }
  }
  protected async transition(trigger: EventTrigger): Promise<void> {
    const target = this.detail().event;
    if (trigger === EventTrigger.Close || trigger === EventTrigger.Cancel) {
      const configuration = new MatDialogConfig<string>();
      configuration.data = labels.trigger(trigger);
      const dialog = this.dialogs.open<ConfirmationDialog, string, boolean>(
        ConfirmationDialog,
        configuration,
      );
      const confirmed = await firstValueFrom(
        dialog.afterClosed().pipe(takeUntilDestroyed(this.destroyRef)),
        { defaultValue: false },
      );
      if (!confirmed) return;
    }
    if (this.destroyRef.destroyed) return;
    await this.commands.execute(target.id, {
      expectedVersion: target.version,
      kind: EventCommandKind.Transition,
      trigger,
    });
  }
  protected async changePriority(): Promise<void> {
    await this.commands.execute(this.detail().event.id, {
      expectedVersion: this.detail().event.version,
      kind: EventCommandKind.ChangePriority,
      priority:
        enumValue<EventPriority>(EventPriority, this.priorityModel().priority) ??
        EventPriority.High,
    });
  }
  private async addComment(): Promise<void> {
    const submitted = this.commentModel().comment;
    if (
      !(await this.commands.execute(this.detail().event.id, {
        expectedVersion: this.detail().event.version,
        kind: EventCommandKind.AddComment,
        text: submitted,
      })) ||
      // A draft typed while the command was in flight stays and keeps its own validation state.
      this.commentModel().comment !== submitted
    )
      return;
    this.commentModel.update((value) => ({ ...value, comment: '' }));
    // The accepted comment empties the field, which would otherwise keep satisfying
    // `invalid() && touched()` and show a red "Enter a comment." error after success.
    this.commentForm.comment().reset();
  }
}
