import { TestBed } from '@angular/core/testing';
import type { ComponentFixture } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import type { TechnicianSummary } from '@app/api/generated/model/technicianSummary';
import { beforeEach, describe, expect, it } from 'vitest';
import { of } from 'rxjs';
import { EventFilters } from './event-filters';

const technician: TechnicianSummary = {
  id: 'technician-1',
  name: 'technician@field-events.localhost',
  activeWorkload: 0,
  online: true,
};

describe('event filter form', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [EventFilters],
      providers: [{ provide: MatDialog, useValue: { open: () => ({ afterClosed: () => of(technician) }) } }],
    });
  });

  it('offers only the technician filter because the grid owns every other control', async () => {
    const { host } = await render();
    expect(buttons(host)).toEqual(['Choose technician', 'All technicians', 'Apply filters']);
    expect(host.querySelectorAll('select, input')).toHaveLength(0);
  });

  it('emits the chosen technician as the only request filter', async () => {
    const { fixture, host, applied } = await render();
    click(host, 'Choose technician');
    await fixture.whenStable();
    submit(host);
    await fixture.whenStable();
    expect(applied).toEqual([{ technicianId: technician.id }]);
    expect(host.querySelector('fieldset p')?.textContent.trim()).toBe(technician.name);
  });

  it('clears the technician so the request carries no filter', async () => {
    const { fixture, host, applied } = await render();
    click(host, 'Choose technician');
    await fixture.whenStable();
    click(host, 'All technicians');
    await fixture.whenStable();
    submit(host);
    await fixture.whenStable();
    expect(applied).toEqual([{}]);
    expect(host.querySelector('fieldset p')?.textContent.trim()).toBe('All technicians');
  });
});

async function render(): Promise<{
  fixture: ComponentFixture<EventFilters>;
  host: HTMLElement;
  applied: unknown[];
}> {
  const fixture = TestBed.createComponent(EventFilters);
  const applied: unknown[] = [];
  fixture.componentRef.instance.applied.subscribe((value) => applied.push(value));
  await fixture.whenStable();
  const host: unknown = fixture.nativeElement;
  if (!(host instanceof HTMLElement)) throw new Error('Expected component host.');
  return { fixture, host, applied };
}

function buttons(host: HTMLElement): string[] {
  return [...host.querySelectorAll('button')].map((button) => button.textContent.trim());
}

function click(host: HTMLElement, name: string): void {
  const button = [...host.querySelectorAll('button')].find(
    (candidate) => candidate.textContent.trim() === name,
  );
  if (!button) throw new Error(`Missing button ${name}.`);
  button.click();
}

function submit(host: HTMLElement): void {
  host
    .querySelector('form')
    ?.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));
}
