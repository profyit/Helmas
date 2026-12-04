import { HttpErrorResponse } from '@angular/common/http';
import { computed, DestroyRef, inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { WorkflowService } from '@app/api/generated/api/workflow.service';
import type { EventCommand } from '@app/api/generated/model/eventCommand';
import { firstValueFrom } from 'rxjs';
import { EventConnection } from './event-connection';

@Injectable()
export class EventCommands {
  private readonly api = inject(WorkflowService);
  private readonly live = inject(EventConnection);
  private readonly destroyRef = inject(DestroyRef);
  private readonly active = signal(false);
  private readonly message = signal('');
  private readonly previous = signal<{ eventId: string; command: EventCommand } | null>(null);
  readonly busy = this.active.asReadonly();
  readonly error = this.message.asReadonly();
  readonly hasPending = computed(() => this.previous() !== null);
  constructor() {
    this.live.ended.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => {
      this.previous.set(null);
      this.message.set('');
    });
  }
  /** Assigns one operation ID and blocks new actions while an earlier outcome remains unconfirmed. */
  async execute(eventId: string, input: Omit<EventCommand, 'operationId'>): Promise<boolean> {
    if (this.busy()) return false;
    if (this.previous()) {
      this.message.set(
        'An earlier action is unconfirmed. Retry it before starting another action.',
      );
      return false;
    }
    this.previous.set({ eventId, command: { ...input, operationId: crypto.randomUUID() } });
    return this.send();
  }
  /** Resends the original command, including its operation ID and expected version, for server replay. */
  async retry(): Promise<boolean> {
    if (this.busy()) return false;
    return this.send();
  }
  /** Retains uncertain network/server outcomes for retry; definitive client errors release the command. */
  private async send(): Promise<boolean> {
    const pending = this.previous();
    if (!pending) return false;
    this.active.set(true);
    this.message.set('');
    try {
      await firstValueFrom(
        this.api.submitEventCommand({ id: pending.eventId, eventCommand: pending.command }),
      );
      if (this.previous() !== pending || this.destroyRef.destroyed) return false;
      this.previous.set(null);
      this.live.invalidate();
      return true;
    } catch (error: unknown) {
      if (this.previous() !== pending || this.destroyRef.destroyed) return false;
      const status = error instanceof HttpErrorResponse ? error.status : 0;
      if (status >= 400 && status < 500) {
        this.previous.set(null);
        this.message.set(
          status === 409
            ? 'The event changed or the action conflicts with its current state. The latest data is being refreshed. Review it before trying again.'
            : 'This action is unavailable or you no longer have permission.',
        );
        this.live.invalidate();
      } else
        this.message.set(
          'The action outcome is unconfirmed. Retry the previous action to check its original result.',
        );
      return false;
    } finally {
      this.active.set(false);
    }
  }
}
