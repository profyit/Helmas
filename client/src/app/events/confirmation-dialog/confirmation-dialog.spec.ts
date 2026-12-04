import { ApplicationRef } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { MatDialog, MatDialogConfig } from '@angular/material/dialog';
import { afterEach, expect, it, vi } from 'vitest';
import { ConfirmationDialog } from './confirmation-dialog';

afterEach(() => {
  TestBed.inject(MatDialog).closeAll();
});
it.each([
  ['Keep event', false],
  ['Confirm Close event', true],
] as const)('returns the explicit %s decision from the real dialog', async (label, expected) => {
  const config = new MatDialogConfig<string>();
  config.data = 'Close event';
  const ref = TestBed.inject(MatDialog).open<ConfirmationDialog, string, boolean>(
    ConfirmationDialog,
    config,
  );
  const closed = vi.fn();
  ref.afterClosed().subscribe(closed);
  TestBed.tick();
  await TestBed.inject(ApplicationRef).whenStable();
  const host = document.querySelector('mat-dialog-container');
  expect(host?.textContent).toContain('read-only and cannot be undone');
  const button = [...document.querySelectorAll('mat-dialog-container button')].find(
    (item) => item.textContent.trim() === label,
  );
  if (!(button instanceof HTMLButtonElement)) throw new Error('Missing decision control');
  button.click();
  await vi.waitFor(() => {
    expect(closed).toHaveBeenCalledWith(expected);
  });
});
