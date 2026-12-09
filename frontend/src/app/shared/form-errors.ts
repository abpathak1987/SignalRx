import { HttpErrorResponse } from '@angular/common/http';

export interface FormErrors {
  form?: string;
  fields: Record<string, string>;
}

/** Turns an API error into messages for the form and its fields. */
export function toFormErrors(error: HttpErrorResponse): FormErrors {
  if (error.status === 400 && error.error?.errors) {
    const entries = Object.entries(error.error.errors as Record<string, string[]>);
    return { fields: Object.fromEntries(entries.map(([field, [message]]) => [field, message])) };
  }
  if (error.status >= 400 && error.status < 500 && error.error?.title) {
    return { form: error.error.title, fields: {} };
  }
  return { form: 'We could not reach Signal Rx. Try again in a moment.', fields: {} };
}
