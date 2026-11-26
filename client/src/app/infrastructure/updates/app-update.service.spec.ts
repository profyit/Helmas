import { TestBed } from '@angular/core/testing';
import { SwUpdate } from '@angular/service-worker';
import type { UnrecoverableStateEvent, VersionEvent } from '@angular/service-worker';
import { Subject } from 'rxjs';
import { describe, expect, it, vi } from 'vitest';
import { AppUpdateService, RELOAD_PAGE } from './app-update.service';

function createFixture(enabled: boolean): {
  service: AppUpdateService;
  versions: Subject<VersionEvent>;
  unrecoverable: Subject<UnrecoverableStateEvent>;
  reload: ReturnType<typeof vi.fn<() => void>>;
} {
  const versions = new Subject<VersionEvent>();
  const unrecoverable = new Subject<UnrecoverableStateEvent>();
  const reload = vi.fn<() => void>();
  TestBed.configureTestingModule({ providers: [
    { provide: SwUpdate, useValue: { isEnabled: enabled, versionUpdates: versions, unrecoverable } },
    { provide: RELOAD_PAGE, useValue: reload },
  ] });
  return { service: TestBed.inject(AppUpdateService), versions, unrecoverable, reload };
}

describe('application update lifecycle', () => {
  it('offers a reload only once the complete new version is ready', () => {
    const fixture = createFixture(true);
    fixture.versions.next({ type: 'VERSION_DETECTED', version: { hash: 'new' } });
    expect(fixture.service.available()).toBe(false);
    fixture.versions.next({ type: 'VERSION_READY', currentVersion: { hash: 'old' }, latestVersion: { hash: 'new' } });
    expect(fixture.service.available()).toBe(true);
    expect(fixture.reload).not.toHaveBeenCalled();
    fixture.service.reload();
    expect(fixture.reload).toHaveBeenCalledOnce();
  });

  it('does not interrupt the session when installing a version fails', () => {
    const fixture = createFixture(true);
    fixture.versions.next({ type: 'VERSION_INSTALLATION_FAILED', version: { hash: 'bad' }, error: 'Network failure' });
    fixture.service.reload();
    expect(fixture.service.available()).toBe(false);
    expect(fixture.reload).not.toHaveBeenCalled();
  });

  it('offers recovery for an unrecoverable application version without an automatic reload', () => {
    const fixture = createFixture(true);
    fixture.unrecoverable.next({ type: 'UNRECOVERABLE_STATE', reason: 'Missing cached chunk' });
    expect(fixture.service.available()).toBe(true);
    expect(fixture.service.message()).toContain('This version needs to reload.');
    expect(fixture.reload).not.toHaveBeenCalled();
  });

  it('does not subscribe when service workers are disabled', () => {
    const fixture = createFixture(false);
    expect(fixture.versions.observed).toBe(false);
    expect(fixture.unrecoverable.observed).toBe(false);
    fixture.service.reload();
    expect(fixture.reload).not.toHaveBeenCalled();
  });

  it('releases both subscriptions with the real Angular injector lifetime', () => {
    const fixture = createFixture(true);
    expect(fixture.versions.observed).toBe(true);
    TestBed.resetTestingModule();
    expect(fixture.versions.observed).toBe(false);
    expect(fixture.unrecoverable.observed).toBe(false);
  });
});
