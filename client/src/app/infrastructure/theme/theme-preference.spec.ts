import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { ThemePreference } from './theme-preference';

describe('theme preference', () => {
  beforeEach(() => {
    vi.stubGlobal('matchMedia', () => Object.assign(new EventTarget(), { matches: false }));
    localStorage.clear();
  });
  afterEach(() => {
    vi.restoreAllMocks();
    vi.unstubAllGlobals();
    localStorage.clear();
    document.documentElement.removeAttribute('data-ag-theme-mode');
    document.documentElement.style.colorScheme = '';
  });
  it('restores a saved dark preference and applies both Material and grid modes', () => {
    localStorage.setItem('field-events-theme', 'dark');
    const theme = TestBed.inject(ThemePreference);
    expect(theme.mode()).toBe('dark');
    expect(document.documentElement.style.colorScheme).toBe('dark');
    expect(document.documentElement.getAttribute('data-ag-theme-mode')).toBe('dark');
    theme.toggle();
    expect(theme.mode()).toBe('light');
    expect(localStorage.getItem('field-events-theme')).toBe('light');
  });
  it('follows system changes until explicitly chosen and removes the listener on teardown', () => {
    const media = Object.assign(new EventTarget(), { matches: false });
    vi.stubGlobal('matchMedia', () => media);
    const remove = vi.spyOn(media, 'removeEventListener');
    const theme = TestBed.inject(ThemePreference);
    const change = (): void => {
      const event = new Event('change');
      Object.defineProperty(event, 'matches', { value: true });
      media.dispatchEvent(event);
    };
    change();
    expect(theme.mode()).toBe('dark');
    theme.toggle();
    expect(theme.mode()).toBe('light');
    change();
    expect(theme.mode()).toBe('light');
    TestBed.resetTestingModule();
    expect(remove).toHaveBeenCalled();
  });
  it('ignores invalid stored values and remains usable when storage is blocked', () => {
    vi.spyOn(Storage.prototype, 'getItem').mockImplementation(() => {
      throw new DOMException('Blocked', 'SecurityError');
    });
    vi.spyOn(Storage.prototype, 'setItem').mockImplementation(() => {
      throw new DOMException('Blocked', 'SecurityError');
    });
    const theme = TestBed.inject(ThemePreference);
    const initial = theme.mode();
    expect(() => {
      theme.toggle();
    }).not.toThrow();
    expect(theme.mode()).not.toBe(initial);
    expect(document.documentElement.getAttribute('data-ag-theme-mode')).toBe(theme.mode());
  });
});
