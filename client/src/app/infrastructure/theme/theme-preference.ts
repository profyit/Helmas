import { DOCUMENT } from '@angular/common';
import { DestroyRef, inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { fromEvent } from 'rxjs';

type ThemeMode = 'light' | 'dark';

@Injectable({ providedIn: 'root' })
export class ThemePreference {
  private readonly document = inject(DOCUMENT);
  private readonly storageKey = 'field-events-theme';
  private readonly browser = this.document.defaultView;
  private readonly media = this.browser?.matchMedia('(prefers-color-scheme: dark)');
  private preference = this.read();
  private readonly state = signal<ThemeMode>(
    this.preference ?? (this.media?.matches ? 'dark' : 'light'),
  );
  readonly mode = this.state.asReadonly();
  constructor() {
    this.apply(this.state());
    if (this.media)
      fromEvent<MediaQueryListEvent>(this.media, 'change')
        .pipe(takeUntilDestroyed(inject(DestroyRef)))
        .subscribe((event) => {
          if (!this.preference) this.apply(event.matches ? 'dark' : 'light');
        });
  }
  toggle(): void {
    this.preference = this.state() === 'light' ? 'dark' : 'light';
    this.apply(this.preference);
    try {
      this.browser?.localStorage.setItem(this.storageKey, this.preference);
    } catch {
      /* A blocked preference store must not prevent switching themes. */
    }
  }
  private read(): ThemeMode | null {
    try {
      const value = this.browser?.localStorage.getItem(this.storageKey);
      return value === 'light' || value === 'dark' ? value : null;
    } catch {
      return null;
    }
  }
  private apply(mode: ThemeMode): void {
    this.state.set(mode);
    this.document.documentElement.style.colorScheme = mode;
    this.document.documentElement.setAttribute('data-ag-theme-mode', mode);
  }
}
