import { DestroyRef, inject, Injectable, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { finalize } from 'rxjs';
import { EnvironmentConfiguration } from '../config/environment-configuration';

@Injectable({ providedIn: 'root' })
export class WorkspaceConnection {
  private readonly http = inject(HttpClient);
  private readonly config = inject(EnvironmentConfiguration);
  private readonly destroyRef = inject(DestroyRef);
  private readonly pending = signal(false);
  private readonly status = signal('Connection has not been checked.');
  readonly loading = this.pending.asReadonly();
  readonly message = this.status.asReadonly();

  check(): void {
    if (this.pending()) return;
    this.pending.set(true);
    this.status.set('Checking connection…');
    this.http.get(`${this.config.value.apiBaseUrl}/health/live`)
      .pipe(takeUntilDestroyed(this.destroyRef), finalize(() => { this.pending.set(false); }))
      .subscribe({
        next: () => { this.status.set('Connected to the workspace.'); },
        error: () => { this.status.set('The workspace is unavailable. Please try again.'); },
      });
  }
}
