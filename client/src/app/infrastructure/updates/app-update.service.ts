import { DOCUMENT } from '@angular/common';
import { computed, inject, Injectable, InjectionToken, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { SwUpdate } from '@angular/service-worker';

export const RELOAD_PAGE = new InjectionToken<() => void>('Reload the current application', {
  providedIn: 'root',
  factory: () => {
    const document = inject(DOCUMENT);
    return () => { document.location.reload(); };
  },
});

@Injectable({ providedIn: 'root' })
export class AppUpdateService {
  private readonly updates = inject(SwUpdate);
  private readonly reloadPage = inject(RELOAD_PAGE);
  private readonly ready = signal(false);
  private readonly recoveryRequired = signal(false);
  readonly available = this.ready.asReadonly();
  readonly message = computed(() => this.recoveryRequired()
    ? 'This version needs to reload. Save your work before continuing.'
    : 'A new version is ready. Save your work, then reload.');

  constructor() {
    if (!this.updates.isEnabled) return;
    this.updates.versionUpdates.pipe(takeUntilDestroyed()).subscribe(event => {
      if (event.type === 'VERSION_READY') this.ready.set(true);
    });
    this.updates.unrecoverable.pipe(takeUntilDestroyed()).subscribe(() => {
      this.recoveryRequired.set(true);
      this.ready.set(true);
    });
  }

  reload(): void {
    if (this.ready()) this.reloadPage();
  }
}
