import {
  ChangeDetectorRef,
  Component,
  ElementRef,
  computed,
  inject,
  input,
  model,
  signal,
} from '@angular/core';
import { Popover } from '../../shared/popover';
import { ListType } from './lists-api';
import {
  ListValues,
  MAX_ROWS,
  addColumn,
  columnLimits,
  parseCells,
  paste,
  removeColumn,
  setValue,
} from './list-values';

const FIRST_ROWS = 15;
const SPARE_ROWS = 5;

/** The table in which the user types or pastes a list's values. It always has empty rows at the end. */
@Component({
  selector: 'app-list-grid',
  imports: [Popover],
  templateUrl: './list-grid.html',
  styleUrl: './list-grid.scss',
})
export class ListGrid {
  private readonly changeDetector = inject(ChangeDetectorRef);
  private readonly host: HTMLElement = inject(ElementRef).nativeElement;

  readonly type = input.required<ListType>();
  readonly values = model.required<ListValues>();
  /** The indexes of rows that the API refused. */
  readonly invalidRows = input<ReadonlySet<number>>(new Set());

  protected readonly limits = computed(() => columnLimits(this.type()));
  protected readonly rowNumbers = computed(() => {
    const shown = Math.max(FIRST_ROWS, this.values().rows.length + SPARE_ROWS);
    return Array.from({ length: Math.min(shown, MAX_ROWS) }, (_, index) => index + 1);
  });
  protected readonly pasteError = signal('');

  protected rename(column: number, name: string) {
    this.values.update(({ columns, rows }) => ({ columns: columns.with(column, name), rows }));
  }

  protected add(at: number) {
    this.values.update((values) => addColumn(values, at));
  }

  protected remove(column: number) {
    this.values.update((values) => removeColumn(values, column));
  }

  protected set(row: number, column: number, value: string) {
    this.pasteError.set('');
    this.values.update((values) => setValue(values, row, column, value));
  }

  /** Spreads cells from a spreadsheet over the table. The browser handles a single value. */
  protected paste(event: ClipboardEvent, row: number, column: number) {
    const cells = parseCells(event.clipboardData?.getData('text/plain') ?? '');
    if (cells.length === 1 && cells[0].length === 1) return;
    event.preventDefault();

    // All or nothing, so that no value goes missing unnoticed.
    const { max } = this.limits();
    if (column + Math.max(...cells.map((line) => line.length)) > max) {
      this.pasteError.set(
        max === 1
          ? 'Nothing was pasted: you copied several columns, and a dropdown list has one.'
          : `Nothing was pasted: a list can have at most ${max} columns.`,
      );
    } else if (row + cells.length > MAX_ROWS) {
      this.pasteError.set(
        `Nothing was pasted: a list can have at most ${MAX_ROWS.toLocaleString('en')} rows.`,
      );
    } else {
      this.pasteError.set('');
      this.values.update((values) => paste(values, row, column, cells));
    }
  }

  /** Offers a column for the next level when the user leaves a value in the last one. */
  protected leave(row: number, column: number) {
    const { columns, rows } = this.values();
    const isLast = column === columns.length - 1;
    if (isLast && columns.length < this.limits().max && rows[row]?.[column]?.trim()) {
      this.add(columns.length);
    }
  }

  /** Adds the column before the browser moves the focus, so that Tab leads into it. */
  protected tab(row: number, column: number) {
    this.leave(row, column);
    this.changeDetector.detectChanges();
  }

  protected move(event: Event, row: number, column: number) {
    if ((event as KeyboardEvent).isComposing) return;
    event.preventDefault();
    this.focus(`cell-${row}-${column}`);
  }

  protected focusName(column: number) {
    this.focus(`column-${column}`);
  }

  private focus(cell: string) {
    const input = this.host.querySelector<HTMLInputElement>(`[data-cell="${cell}"]`);
    input?.focus();
    input?.select();
  }
}
