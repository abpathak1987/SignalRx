import { Component, OnInit, inject, input, output, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Dialog } from '../../shared/dialog';
import { FormErrors, toFormErrors } from '../../shared/form-errors';
import { List, ListType, ListsApi, listTypes } from './lists-api';

/** Creates a list, or changes the name and description of an existing one. */
@Component({
  selector: 'app-list-form',
  imports: [Dialog, ReactiveFormsModule],
  templateUrl: './list-form.html',
  styleUrl: './list-form.scss',
})
export class ListForm implements OnInit {
  private readonly api = inject(ListsApi);

  /** The list to change, or null to create one. */
  readonly list = input.required<List | null>();
  readonly saved = output<List>();
  readonly closed = output();

  protected readonly types = listTypes;
  protected readonly form = inject(NonNullableFormBuilder).group({
    name: '',
    description: '',
    type: 'dropdown' as ListType,
  });
  protected readonly errors = signal<FormErrors>({ fields: {} });
  protected readonly busy = signal(false);

  ngOnInit() {
    const list = this.list();
    if (list) this.form.patchValue({ name: list.name, description: list.description ?? '' });
  }

  protected submit() {
    if (this.busy()) return;
    this.busy.set(true);
    this.errors.set({ fields: {} });
    const list = this.list();
    const { type, ...details } = this.form.getRawValue();
    const request = list
      ? this.api.update(list.id, details)
      : this.api.create({ ...details, type });
    request.subscribe({
      next: (saved) => this.saved.emit(saved),
      error: (error) => {
        this.errors.set(
          error.status === 404
            ? { form: 'Someone else has deleted this list.', fields: {} }
            : toFormErrors(error),
        );
        this.busy.set(false);
      },
    });
  }
}
