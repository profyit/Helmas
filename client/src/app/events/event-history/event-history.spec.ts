import { TestBed } from '@angular/core/testing';
import type { ComponentFixture } from '@angular/core/testing';
import { AuditActorType } from '@app/api/generated/model/auditActorType';
import { EventAction } from '@app/api/generated/model/eventAction';
import { EventStatus } from '@app/api/generated/model/eventStatus';
import type { HistoryEntry } from '@app/api/generated/model/historyEntry';
import { describe, expect, it } from 'vitest';
import { EventHistory } from './event-history';

const entry = (id: string): HistoryEntry => ({
  id,
  action: EventAction.Assign,
  oldStatus: EventStatus.New,
  newStatus: EventStatus.Assigned,
  actorType: AuditActorType.Human,
  actorId: 'user-1',
  actorName: 'dispatcher@field-events.localhost',
  createdAtUtc: '2026-12-03T10:15:00Z',
});

async function render(
  entries: HistoryEntry[],
  page: { total: number; skip: number } = { total: entries.length, skip: 0 },
): Promise<{ fixture: ComponentFixture<EventHistory>; host: HTMLElement }> {
  TestBed.configureTestingModule({});
  const fixture = TestBed.createComponent(EventHistory);
  fixture.componentRef.setInput('entries', entries);
  fixture.componentRef.setInput('total', page.total);
  fixture.componentRef.setInput('skip', page.skip);
  await fixture.whenStable();
  const host: unknown = fixture.nativeElement;
  if (!(host instanceof HTMLElement)) throw new Error('Expected component host.');
  return { fixture, host };
}

function pagingButtons(host: HTMLElement): [HTMLButtonElement, HTMLButtonElement] {
  const [previous, next] = host.querySelectorAll<HTMLButtonElement>('nav button');
  if (!previous || !next) throw new Error('Expected two history paging buttons.');
  return [previous, next];
}

describe('event history flow', () => {
  it('draws one box per entry and joins consecutive boxes with a connector', async () => {
    const { host } = await render([entry('a'), entry('b'), entry('c')]);
    expect(host.querySelectorAll('.history-step')).toHaveLength(3);
    expect(host.querySelectorAll('.history-card')).toHaveLength(3);
    expect(host.querySelectorAll('.history-connector')).toHaveLength(2);
  });

  it('keeps the action-to-status wording the browser acceptance matches on', async () => {
    const { host } = await render([entry('a')]);
    const list = host.querySelector('[aria-label="Event history"]');
    expect(list?.textContent).toContain('Assign → Assigned');
    expect(list?.querySelectorAll('li')).toHaveLength(1);
  });

  it('emits the requested page and disables paging at both ends', async () => {
    const { fixture, host } = await render([entry('a')], { total: 60, skip: 25 });
    const emitted: number[] = [];
    fixture.componentInstance.page.subscribe((value) => emitted.push(value));
    const [previous, next] = pagingButtons(host);
    previous.click();
    next.click();
    expect(emitted).toEqual([0, 50]);

    fixture.componentRef.setInput('skip', 60);
    await fixture.whenStable();
    expect(pagingButtons(host)[1].disabled).toBe(true);

    fixture.componentRef.setInput('skip', 0);
    await fixture.whenStable();
    expect(pagingButtons(host)[0].disabled).toBe(true);
  });
});
