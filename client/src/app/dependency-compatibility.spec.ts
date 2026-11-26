import { ChangeDetectionStrategy, Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { FormField, form, required } from '@angular/forms/signals';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { AllCommunityModule, createGrid } from 'ag-grid-community';
import { describe, expect, it } from 'vitest';

@Component({
  selector: 'app-form-compatibility-probe',
  imports: [FormField, MatFormFieldModule, MatInputModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: '<mat-form-field><mat-label>Event title</mat-label><input matInput [formField]="fields.title" /></mat-form-field>',
})
class FormCompatibilityProbe {
  readonly model = signal({ title: '' });
  readonly fields = form(this.model, path => { required(path.title); });
}

describe('selected UI dependencies', () => {
  it('Material input and stable Signal Forms share validation and model updates', async () => {
    TestBed.configureTestingModule({ imports: [FormCompatibilityProbe] });
    const fixture = TestBed.createComponent(FormCompatibilityProbe);
    await fixture.whenStable();
    expect(fixture.componentInstance.fields.title().invalid()).toBe(true);
    const host: unknown = fixture.nativeElement;
    if (!(host instanceof HTMLElement)) throw new Error('Expected an HTML host.');
    const input = host.querySelector('input');
    if (!input) throw new Error('Expected a Material input.');
    input.value = 'Sensor alert';
    input.dispatchEvent(new Event('input', { bubbles: true }));
    await fixture.whenStable();
    expect(fixture.componentInstance.model().title).toBe('Sensor alert');
    expect(fixture.componentInstance.fields.title().invalid()).toBe(false);
  });

  it('Community grid supports stable row identity without Enterprise modules', () => {
    const element = document.createElement('div');
    document.body.appendChild(element);
    const grid = createGrid<{ id: string }>(element, {
      columnDefs: [{ field: 'id' }],
      rowData: [{ id: 'fixture' }], getRowId: parameters => parameters.data.id,
    }, { modules: [AllCommunityModule] });
    try {
      expect(grid.getDisplayedRowCount()).toBe(1);
      expect(grid.getRowNode('fixture')?.data?.id).toBe('fixture');
    } finally {
      grid.destroy();
      element.remove();
    }
  });
});
