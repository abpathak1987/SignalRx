import {
  Component,
  ElementRef,
  afterNextRender,
  afterRenderEffect,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { Indeo, IndeoDraft } from './indeo';

/** The conversation with the assistant, beside the page or, on a small screen, over it. */
@Component({
  selector: 'app-indeo-panel',
  templateUrl: './indeo-panel.html',
  styleUrl: './indeo-panel.scss',
  host: { '(keydown.escape)': 'indeo.isOpen.set(false)' },
})
export class IndeoPanel {
  protected readonly indeo = inject(Indeo);
  protected readonly examples = [
    'Add a list named Country with India, USA, UK, France and Japan',
    'Make a pattern for email codes: EML, the brand, the date and a 4-digit number',
  ];
  protected readonly question = signal('');

  private readonly input = viewChild<ElementRef<HTMLTextAreaElement>>('input');
  private readonly log = viewChild<ElementRef<HTMLElement>>('log');

  constructor() {
    afterNextRender(() => this.input()?.nativeElement.focus());
    afterRenderEffect(() => {
      this.indeo.turns();
      const log = this.log()?.nativeElement;
      if (log) log.scrollTop = log.scrollHeight;
    });
  }

  protected describeSize(draft: IndeoDraft) {
    const [count, noun] =
      draft.kind === 'pattern' ? [draft.elements.length, 'element'] : [draft.rows.length, 'row'];
    return `${count} ${noun}${count === 1 ? '' : 's'}`;
  }

  protected send(event?: Event) {
    event?.preventDefault();
    const question = this.question().trim();
    if (!question || this.indeo.busy()) return;
    this.question.set('');
    this.indeo.ask(question);
  }

  /** Enter sends, Shift+Enter starts a new line. */
  protected onEnter(event: Event) {
    const { shiftKey, isComposing } = event as KeyboardEvent;
    // Some keyboards use Enter to choose a character.
    if (!shiftKey && !isComposing) this.send(event);
  }

  protected useExample(example: string) {
    this.question.set(example);
    this.input()?.nativeElement.focus();
  }

  protected startAgain() {
    this.indeo.clear();
    this.input()?.nativeElement.focus();
  }
}
