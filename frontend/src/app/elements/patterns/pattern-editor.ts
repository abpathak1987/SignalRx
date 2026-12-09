import { HttpErrorResponse } from '@angular/common/http';
import {
  Component,
  DestroyRef,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  effect,
  inject,
  input,
  signal,
  untracked,
  viewChild,
} from '@angular/core';
import { Router } from '@angular/router';
import { Subscription } from 'rxjs';
import { Indeo, IndeoDraft, IndeoPage, IndeoPattern } from '../../indeo/indeo';
import { Breadcrumbs } from '../../shared/breadcrumbs';
import { FormErrors, toFormErrors } from '../../shared/form-errors';
import { HasUnsavedChanges, UnsavedChanges } from '../../shared/unsaved-changes';
import { ElementFields } from './element-fields';
import {
  ElementType,
  MAX_ELEMENTS,
  PatternElement,
  delimiters,
  elementTypes,
  example,
  newElement,
} from './pattern-elements';
import { PatternContent, PatternDetails, PatternsApi } from './patterns-api';

const OVERVIEW = '/app/elements/patterns';

/** Creates a pattern, or changes an existing one. */
@Component({
  selector: 'app-pattern-editor',
  imports: [Breadcrumbs, ElementFields, UnsavedChanges],
  templateUrl: './pattern-editor.html',
  styleUrl: './pattern-editor.scss',
})
export class PatternEditor implements HasUnsavedChanges, IndeoPage {
  private readonly api = inject(PatternsApi);
  private readonly router = inject(Router);
  private readonly indeo = inject(Indeo);
  private readonly injector = inject(Injector);
  private readonly host: HTMLElement = inject(ElementRef).nativeElement;

  /** From the address. Undefined for a new pattern. */
  readonly id = input<string>();

  protected readonly overviewLink = OVERVIEW;
  protected readonly elementTypes = elementTypes;
  protected readonly delimiters = delimiters;
  protected readonly maxElements = MAX_ELEMENTS;

  /** The pattern as the API last returned it, or null if it was never saved. */
  private readonly pattern = signal<PatternDetails | null>(null);
  protected readonly loading = signal(false);
  protected readonly loadError = signal<'missing' | 'failed' | null>(null);

  protected readonly draft = signal<PatternContent>({
    name: '',
    description: '',
    elements: [],
    delimiter: '',
    isUnlocked: false,
    requiresUniqueness: false,
  });
  private readonly unchanged = signal(JSON.stringify(this.draft()));
  protected readonly changed = computed(() => JSON.stringify(this.draft()) !== this.unchanged());
  protected readonly preview = computed(() =>
    this.draft()
      .elements.map((element) => example(element))
      .filter((text) => text),
  );

  protected readonly busy = signal(false);
  protected readonly errors = signal<FormErrors>({ fields: {} });
  /** What is wrong with the pattern as a whole. Fields and elements have their own messages. */
  protected readonly messages = computed(() => {
    const { form, fields } = this.errors();
    const others = Object.entries(fields).filter(
      ([field]) => !/^(name|description|elements\[\d+\])$/.test(field),
    );
    return [...(form ? [form] : []), ...others.map(([, message]) => message)];
  });

  private readonly unsavedChanges = viewChild.required(UnsavedChanges);

  private loadRequest?: Subscription;
  /** What Indeo wants to show here once the pattern is loaded. */
  private nextDraft: IndeoDraft<IndeoPattern> | null = null;

  constructor() {
    // Going from one pattern straight to another keeps the page and only changes the id.
    effect(() => {
      const id = this.id() ?? null;
      untracked(() => {
        this.nextDraft = this.indeo.takeDraft<IndeoPattern>('pattern', id);
        this.load();
      });
    });
    this.indeo.register(this);
    inject(DestroyRef).onDestroy(() => this.loadRequest?.unsubscribe());
  }

  protected load() {
    this.loadRequest?.unsubscribe();
    const id = this.id();
    if (!id) {
      this.showNextDraft();
      return;
    }
    this.errors.set({ fields: {} });
    this.loading.set(true);
    this.loadError.set(null);
    this.loadRequest = this.api.get(id).subscribe({
      next: (pattern) => {
        this.show(pattern);
        this.showNextDraft();
        this.loading.set(false);
      },
      error: (error: HttpErrorResponse) => {
        this.loadError.set(error.status === 404 ? 'missing' : 'failed');
        this.loading.set(false);
      },
    });
  }

  protected change(changes: Partial<PatternContent>) {
    this.draft.update((draft) => ({ ...draft, ...changes }));
  }

  protected typeOf(element: PatternElement) {
    return elementTypes.find(({ id }) => id === element.type)!;
  }

  protected add(type: ElementType) {
    const { elements } = this.draft();
    this.changeElements([...elements, newElement(type)]);
    this.focus(`#element-${elements.length}`);
  }

  protected changeElement(index: number, element: PatternElement) {
    this.change({ elements: this.draft().elements.with(index, element) });
  }

  protected move(index: number, by: -1 | 1) {
    const { elements } = this.draft();
    const moved = elements.toSpliced(index, 1).toSpliced(index + by, 0, elements[index]);
    this.changeElements(moved);
    // The button may be disabled in the new place.
    const place = `[data-element="${index + by}"] .move`;
    this.focus(`${place}[data-by="${by}"]:enabled, ${place}:enabled`);
  }

  protected remove(index: number) {
    this.changeElements(this.draft().elements.toSpliced(index, 1));
    this.focus('#configuration');
  }

  protected save() {
    if (this.busy() || !this.changed()) return;
    this.busy.set(true);
    this.errors.set({ fields: {} });
    const pattern = this.pattern();
    const request = pattern
      ? this.api.update(pattern.id, { ...this.draft(), updatedAt: pattern.updatedAt })
      : this.api.create(this.draft());
    request.subscribe({
      next: (saved) => {
        this.show(saved);
        this.busy.set(false);
        // The new pattern has its own address, so that reloading the page shows it again.
        if (!pattern) void this.router.navigate([OVERVIEW, saved.id], { replaceUrl: true });
      },
      error: (error: HttpErrorResponse) => {
        this.errors.set(
          error.status === 404
            ? { form: 'Someone else has deleted this pattern.', fields: {} }
            : toFormErrors(error),
        );
        this.busy.set(false);
      },
    });
  }

  canLeave() {
    return !this.changed() || this.unsavedChanges().ask();
  }

  openContent(): IndeoPattern | null {
    if (this.loading() || this.loadError() || this.busy()) return null;
    return { kind: 'pattern', id: this.pattern()?.id ?? null, ...this.draft() };
  }

  showDraft(draft: IndeoDraft<IndeoPattern>) {
    const { updatedAt } = draft;
    // Saving then fails if someone has changed the pattern since Indeo read it.
    if (updatedAt) this.pattern.update((pattern) => pattern && { ...pattern, updatedAt });
    this.draft.set(toContent(draft));
    this.errors.set({ fields: {} });
  }

  private showNextDraft() {
    if (this.nextDraft) this.showDraft(this.nextDraft);
    this.nextDraft = null;
  }

  /** For changes after which the errors would be at the wrong elements. */
  private changeElements(elements: PatternElement[]) {
    this.change({ elements });
    this.errors.set({ fields: {} });
  }

  private focus(selector: string) {
    afterNextRender(() => this.host.querySelector<HTMLElement>(selector)?.focus(), {
      injector: this.injector,
    });
  }

  private show(pattern: PatternDetails) {
    this.pattern.set(pattern);
    this.draft.set(toContent(pattern));
    this.unchanged.set(JSON.stringify(this.draft()));
  }
}

function toContent(pattern: PatternDetails | IndeoPattern): PatternContent {
  return {
    name: pattern.name,
    description: pattern.description ?? '',
    elements: pattern.elements,
    delimiter: pattern.delimiter,
    isUnlocked: pattern.isUnlocked,
    requiresUniqueness: pattern.requiresUniqueness,
  };
}
