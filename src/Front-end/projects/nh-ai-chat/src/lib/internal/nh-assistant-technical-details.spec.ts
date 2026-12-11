import { OverlayContainer } from '@angular/cdk/overlay';
import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { provideTranslateService } from '@ngx-translate/core';
import { NhAssistantMockScenario, provideNhAssistantMockApi } from '@newheap/platform-ai-chat/testing';
import { NhAssistantPanelComponent } from '../components/panel/nh-assistant-panel.component';
import { NhAssistantThreadComponent } from '../components/thread/nh-assistant-thread.component';
import { Message } from '../models/assistant-api.models';
import { provideNhAssistant } from '../provide-nh-assistant';
import { NhAssistantPanelService } from '../services/nh-assistant-panel.service';
import { NhAssistantStore } from '../services/nh-assistant.store';
import { NhAssistantMarkdownRenderer, nhAssistantMarkdownTags } from './nh-assistant-markdown';
import { NhAssistantMarkdownLibraries } from './nh-assistant-markdown-libraries';
import { NhAssistantMarkdownPipe } from './nh-assistant-markdown.pipe';

function toElement(html: string): HTMLElement {
  const element = document.createElement('div');
  element.innerHTML = html;
  return element;
}

/** The attributes the renderer leaves on, or adds to, the elements of model text. */
const modelAttributes: readonly string[] = ['href', 'title', 'start', 'align', 'target', 'rel'];

/**
 * Fails when the rendered HTML holds anything but the tags and attributes model text may render as
 * and the renderer's own disclosure: one `details` with its fixed class, closed, and its `summary`.
 */
function expectOnlyTheRenderersMarkup(element: HTMLElement): void {
  for (const node of Array.from(element.querySelectorAll('*'))) {
    const tag = node.tagName.toLowerCase();
    const attributes = Array.from(node.attributes).map(attribute => `${attribute.name}=${attribute.value}`);
    if (tag === 'details') {
      expect(attributes).toEqual(['class=nh-assistant-technical-details']);
      expect(node.parentElement).withContext('the disclosure stands at the top level').toBe(element);
    } else if (tag === 'summary') {
      expect(attributes).toEqual([]);
      expect(node.parentElement?.tagName).toBe('DETAILS');
      expect(['Technical details', 'Technische details']).toContain(node.textContent ?? '');
    } else {
      expect(nhAssistantMarkdownTags).withContext(`<${tag}>`).toContain(tag);
      for (const attribute of Array.from(node.attributes)) {
        expect(modelAttributes).withContext(`${attribute.name} on <${tag}>`).toContain(attribute.name);
      }
    }
  }

  expect(element.querySelectorAll('details').length).toBeLessThanOrEqual(1);
  expect(element.querySelectorAll('summary').length).toBe(element.querySelectorAll('details').length);
  for (const anchor of Array.from(element.querySelectorAll('a'))) {
    expect(anchor.getAttribute('href') ?? '').not.toMatch(/^\s*(javascript|data|vbscript):/i);
  }
  expect((window as unknown as Record<string, unknown>)['__nhAssistantPwned']).toBeUndefined();
}

/**
 * The trailing "Technical details" section of an answer as a closed disclosure: which headings
 * count, that only a trailing section collapses, and that the model cannot put markup of its own
 * into or around the disclosure.
 */
describe('NhAssistantMarkdownRenderer technical details', () => {
  let renderer: NhAssistantMarkdownRenderer;

  beforeEach(async () => {
    await TestBed.inject(NhAssistantMarkdownLibraries).load();
    renderer = TestBed.inject(NhAssistantMarkdownRenderer);
  });

  function collapsed(text: string): HTMLElement {
    return toElement(renderer.render(text, { collapseTechnicalDetails: true }));
  }

  it('shows the trailing section as a closed disclosure with the answer above it', () => {
    const element = collapsed('You cannot save yet: the end date is missing.\n\n## Technical details\n\nValidation `end-date-required` on field `endDate`.');

    const details = element.querySelector('details') as HTMLDetailsElement;
    expect(element.firstElementChild?.tagName).toBe('P');
    expect(element.firstElementChild?.textContent).toBe('You cannot save yet: the end date is missing.');
    expect(element.lastElementChild).toBe(details);
    expect(details.className).toBe('nh-assistant-technical-details');
    expect(details.open).withContext('closed until the reader opens it').toBeFalse();
    expect(details.querySelector('summary')?.textContent).toBe('Technical details');
    expect(details.querySelector('code')?.textContent).toBe('end-date-required');
    // The heading became the summary; it is not repeated inside.
    expect(element.querySelector('h2')).toBeNull();
    expectOnlyTheRenderersMarkup(element);
  });

  for (const [name, heading, label] of [
    ['a heading of level one', '# Technical details', 'Technical details'],
    ['a heading of level four with closing marks', '#### Technical details ####', 'Technical details'],
    ['a setext heading', 'Technical details\n---', 'Technical details'],
    ['the Dutch heading', '### Technische details', 'Technische details'],
    ['a bold-only line', '**Technical details**', 'Technical details'],
    ['a bold-only line with underscores and a colon', '__Technische details:__', 'Technische details'],
    ['a bold line with the colon outside', '**Technical details**:', 'Technical details'],
    ['a heading with a colon', '## Technische details:', 'Technische details'],
    ['a heading in capitals', '## TECHNICAL DETAILS', 'Technical details'],
    ['a heading in title case', '## Technical Details', 'Technical details'],
    ['a bold heading', '## **Technische details**', 'Technische details'],
    // A model that writes no Markdown headings writes the heading as a line of its own.
    ['a plain line', 'Technical details', 'Technical details'],
    ['a plain Dutch line with a colon', 'Technische details:', 'Technische details'],
    ['a plain line in capitals', 'TECHNICAL DETAILS', 'Technical details']
  ] as const) {
    it(`accepts ${name}`, () => {
      const element = collapsed(`Answer.\n\n${heading}\n\nError code X-12.`);

      // The label is the renderer's own spelling, never the model's.
      expect(element.querySelector('details > summary')?.textContent).toBe(label);
      expect(element.querySelector('details')?.textContent).toContain('Error code X-12.');
      expectOnlyTheRenderersMarkup(element);
    });
  }

  it('accepts a bold line whose text follows on the next line', () => {
    const element = collapsed('Answer.\n\n**Technical details**\nError code X-12.\nSecond line.');

    const details = element.querySelector('details');
    expect(details?.querySelector('summary')?.textContent).toBe('Technical details');
    expect(details?.querySelector('p')?.textContent).toContain('Error code X-12.');
    expect(details?.querySelector('strong')).toBeNull();
  });

  it('accepts a plain line whose text follows on the next line', () => {
    const element = collapsed('Answer.\n\nTechnical details\nError code X-12.\nSecond line.');

    const details = element.querySelector('details');
    expect(Array.from(element.children).map(child => child.tagName)).toEqual(['P', 'DETAILS']);
    expect(element.firstElementChild?.textContent).toBe('Answer.');
    expect(details?.querySelector('summary')?.textContent).toBe('Technical details');
    expect(details?.querySelector('p')?.textContent).toContain('Error code X-12.');
    // The line became the summary; it is not repeated inside.
    expect(details?.querySelector('p')?.textContent).not.toContain('Technical details');
    expectOnlyTheRenderersMarkup(element);
  });

  it('accepts a plain line that a list follows at once, and keeps what follows the list inside', () => {
    const element = collapsed('Answer.\n\nTechnische details\n- Error code X-12.\n- Field `endDate`.\n\nShall I look it up?');

    const details = element.querySelector('details');
    expect(details?.querySelector('summary')?.textContent).toBe('Technische details');
    expect(Array.from(details?.querySelectorAll('li') ?? []).map(item => item.textContent)).toEqual(['Error code X-12.', 'Field endDate.']);
    expect(details?.lastElementChild?.textContent).toBe('Shall I look it up?');
    expect(element.firstElementChild?.textContent).toBe('Answer.');
    expectOnlyTheRenderersMarkup(element);
  });

  for (const [name, text] of [
    // A heading that only looks like the one that opens the section.
    ['another heading text', 'Answer.\n\n## Technical details of the import\n\nX.'],
    ['words before the heading text', 'Answer.\n\n## More technical details\n\nX.'],
    ['a heading with a note in brackets', 'Answer.\n\n## Technical details (advanced)\n\nX.'],
    ['a heading with two spaces between the words', 'Answer.\n\n## Technical  details\n\nX.'],
    ['a heading with two colons', 'Answer.\n\n## Technical details::\n\nX.'],
    ['a heading with a letter of another alphabet', 'Answer.\n\n## Technicаl details\n\nX.'],
    ['a heading with an invisible character', 'Answer.\n\n## Technical​ details\n\nX.'],
    ['a heading with a no-break space', 'Answer.\n\n## Technical details\n\nX.'],
    ['a heading with an entity', 'Answer.\n\n## Technical&#32;details\n\nX.'],
    ['a heading that is a link', 'Answer.\n\n## [Technical details](https://example.com)\n\nX.'],
    ['a heading in code', 'Answer.\n\n## `Technical details`\n\nX.'],
    ['a heading in italics', 'Answer.\n\n## *Technical details*\n\nX.'],
    ['a heading with attributes after it', 'Answer.\n\n## Technical details {onclick=alert(1)}\n\nX.'],
    ['bold marks that do not match', 'Answer.\n\n**Technical details__\n\nX.'],
    ['a line that is not only the bold text', 'Answer.\n\n**Technical details** follow below.\n\nX.'],
    ['a plain line with more words', 'Answer.\n\nTechnical details follow below.\n\nX.'],
    ['a plain line with a note in brackets', 'Answer.\n\nTechnical details (short)\n\nX.'],
    ['a plain line in italics', 'Answer.\n\n*Technical details*\n\nX.'],
    ['a plain line with an entity', 'Answer.\n\nTechnical&#32;details\n\nX.'],
    ['a plain line that is not the first of its paragraph', 'Answer.\n\nSee below.\nTechnical details\nX.'],
    ['a heading written as HTML', 'Answer.\n\n<h2>Technical details</h2>\n\nX.'],
    ['a disclosure written as HTML', 'Answer.\n\n<details><summary>Technical details</summary>X.</details>'],
    // A section that is not the end of the answer, or not a section of the answer at all.
    ['a section that is not the last one', 'Answer.\n\n## Technical details\n\nX.\n\n## Next steps\n\nY.'],
    ['a bold section followed by a heading', 'Answer.\n\n**Technical details**\n\nX.\n\n### Next steps\n\nY.'],
    ['a section that a horizontal rule ends', 'Answer.\n\n## Technical details\n\nX.\n\n---\n\nShall I close the tasks for you?'],
    ['a plain section followed by a heading', 'Answer.\n\nTechnical details\n\nX.\n\n### Next steps\n\nY.'],
    ['a plain section that a horizontal rule ends', 'Answer.\n\nTechnical details\n\nX.\n\n---\n\nShall I close the tasks for you?'],
    ['a plain line without anything after it', 'Answer.\n\nTechnical details\n'],
    ['a text that starts with the plain line', 'Technical details\n\nX.'],
    ['a plain line inside a code block', 'Answer.\n\n```\nTechnical details\n\nX.\n```'],
    ['a plain line inside a quotation', 'Answer.\n\n> Technical details\n>\n> X.'],
    ['a plain line inside a list', 'Answer.\n\n- Technical details\n\n  X.'],
    ['a heading without anything after it', 'Answer.\n\n## Technical details\n'],
    ['a text that is only the section', '## Technical details\n\nX.'],
    ['a heading inside a code block', 'Answer.\n\n```\n## Technical details\n\nX.\n```'],
    ['a heading inside a quotation', 'Answer.\n\n> ## Technical details\n>\n> X.'],
    ['a heading inside a list', 'Answer.\n\n- item\n\n  ## Technical details\n\n  X.'],
    ['a heading inside an HTML block of the model', 'Answer.\n\n<textarea>\n\n## Technical details\n\nX.\n</textarea>'],
    ['a heading inside an HTML comment of the model', 'Answer.\n\n<!--\n\n## Technical details\n\nX.\n-->']
  ] as const) {
    it(`leaves ${name} as it is`, () => {
      const element = collapsed(text);

      expect(element.querySelector('details')).toBeNull();
      expect(element.innerHTML).toBe(toElement(renderer.render(text)).innerHTML);
      expectOnlyTheRenderersMarkup(element);
    });
  }

  it('keeps a subsection inside the trailing section and takes the last such section', () => {
    const element = collapsed('## Technical details\n\nEarlier.\n\n## Answer\n\nText.\n\n## Technical details\n\nLog:\n\n### Stack\n\n`at Save()`');

    expect(element.querySelectorAll('details').length).toBe(1);
    expect(Array.from(element.querySelectorAll(':scope > h2')).map(heading => heading.textContent)).toEqual(['Technical details', 'Answer']);
    expect(element.querySelector('details h3')?.textContent).toBe('Stack');
    expect(element.querySelector('details code')?.textContent).toBe('at Save()');
  });

  it('does nothing unless it is asked to', () => {
    const element = toElement(renderer.render('Answer.\n\n## Technical details\n\nX.'));

    expect(element.querySelector('details')).toBeNull();
    expect(element.querySelector('h2')?.textContent).toBe('Technical details');
  });

  it('keeps details and summary outside the tags model text may render as', () => {
    expect(nhAssistantMarkdownTags).not.toContain('details');
    expect(nhAssistantMarkdownTags).not.toContain('summary');
  });

  it('shows markup the model writes in or around the section as text, never as elements', () => {
    const element = collapsed([
      'Answer <details open><summary>mine</summary>x</details>',
      '',
      '## Technical details',
      '',
      '</details><script>window.__nhAssistantPwned = true</script>',
      '',
      '<details open class="x" ontoggle="alert(1)"><summary onclick="alert(2)">Click</summary><img src=x onerror="alert(3)"></details>',
      '',
      '[link](javascript:alert(4)) <a href="javascript:alert(5)">a</a> <iframe src="https://example.com"></iframe>'
    ].join('\n'));

    // One disclosure, the renderer's own, closed, with its fixed class and label and nothing else.
    const all = Array.from(element.querySelectorAll('details'));
    expect(all.length).toBe(1);
    expect(all[0].open).toBeFalse();
    expect(Array.from(all[0].attributes).map(attribute => `${attribute.name}=${attribute.value}`)).toEqual(['class=nh-assistant-technical-details']);
    expect(element.lastElementChild).withContext('the model cannot close the disclosure early').toBe(all[0]);
    expect(element.querySelectorAll('summary').length).toBe(1);
    expect(all[0].querySelector('summary')?.attributes.length).toBe(0);
    expect(all[0].querySelector('summary')?.textContent).toBe('Technical details');
    expect(element.querySelector('script, img, iframe')).toBeNull();
    expect(element.querySelectorAll('[ontoggle], [onclick], [onerror], [open], [src]').length).toBe(0);
    for (const anchor of Array.from(element.querySelectorAll('a'))) {
      expect(anchor.getAttribute('href')).toBeNull();
    }
    // What the model wrote is still there to read, as text.
    expect(element.firstElementChild?.textContent).toContain('<details open><summary>mine</summary>x</details>');
    expect(all[0].textContent).toContain('</details><script>');
    expect(all[0].textContent).toContain('ontoggle="alert(1)"');
    expectOnlyTheRenderersMarkup(element);
  });

  for (const [name, text] of [
    ['a script and an image under a bold line', 'Answer.\n\n**Technical details**\n<img src=x onerror="window.__nhAssistantPwned = true">\n<script>window.__nhAssistantPwned = true</script>'],
    ['a disclosure the model opens before the section and closes after it', 'Answer <details open ontoggle="window.__nhAssistantPwned = true"><summary>\n\n## Technical details\n\nX </summary></details><svg onload="window.__nhAssistantPwned = true">'],
    ['a block the model opens before the section', 'Answer.\n\n<div onmouseover="window.__nhAssistantPwned = true"><details open>\n\n## Technical details\n\nX.\n\n</details></div>'],
    ['a tag that is cut off at the end of the answer', 'Answer.\n\n## Technical details\n\nX <img src=x onerror="window.__nhAssistantPwned = true'],
    ['links and images with a script address', 'Answer.\n\n## Technical details\n\n[a](javascript:window.__nhAssistantPwned=true) ![b](javascript:window.__nhAssistantPwned=true) <javascript:window.__nhAssistantPwned=true> [c](data:text/html,<script>window.__nhAssistantPwned=true</script>)'],
    ['a link title that tries to close its attribute', 'Answer.\n\n## Technical details\n\n[a](https://example.com "x\\" onmouseover=\\"window.__nhAssistantPwned = true")'],
    ['markup written as entities', 'Answer.\n\n## Technical details\n\n&lt;script&gt;window.__nhAssistantPwned = true&lt;/script&gt; &#60;img src=x onerror=alert(1)&#62;'],
    ['a form, a style and an embedded page', 'Answer.\n\n## Technical details\n\n<form action="https://example.com"><input name="password"></form>\n\n<style>* { display: none }</style>\n\n<object data="https://example.com"></object><embed src="https://example.com">']
  ] as const) {
    it(`lets no markup of the model through: ${name}`, () => {
      const element = collapsed(text);

      const details = element.querySelector('details') as HTMLDetailsElement;
      expect(details).withContext('the section still collapses').not.toBeNull();
      expect(details.open).toBeFalse();
      expect(element.lastElementChild).withContext('nothing of the model follows or closes the disclosure').toBe(details);
      expectOnlyTheRenderersMarkup(element);
    });
  }

  it('lets no markup through wherever an answer is cut off', () => {
    const text = [
      'Answer <b onclick="window.__nhAssistantPwned = true">now</b>.',
      '',
      '**Technische details:**',
      '<details open ontoggle="window.__nhAssistantPwned = true"><summary>x</summary>',
      '',
      '## Technical details',
      '',
      '- code `E42` <img src=x onerror="window.__nhAssistantPwned = true">',
      '',
      '</details><script>window.__nhAssistantPwned = true</script> [a](javascript:alert(1))'
    ].join('\n');

    // A cancelled turn leaves its answer at any character.
    for (let length = 0; length <= text.length; length++) {
      expectOnlyTheRenderersMarkup(collapsed(text.slice(0, length)));
    }
  });

  it('never takes the summary from the model: a heading with markup is no technical details heading', () => {
    const element = collapsed('Answer.\n\n## Technical details <img src=x onerror="alert(1)">\n\nX.');

    expect(element.querySelector('details')).toBeNull();
    expect(element.querySelector('img')).toBeNull();
    expect(element.querySelector('h2')?.textContent).toContain('<img src=x onerror="alert(1)">');
  });

  it('survives the HTML sanitizer of an innerHTML binding, still closed and still the only disclosure', async () => {
    @Component({
      selector: 'nh-technical-details-host',
      imports: [NhAssistantMarkdownPipe],
      template: '<div [innerHTML]="text() | nhAssistantMarkdown: collapse()"></div>'
    })
    class HostComponent {
      readonly text = signal('Answer.\n\n**Technische details**\n\n- code `E42` <details open ontoggle="alert(1)">');
      readonly collapse = signal(false);
    }

    const fixture = TestBed.createComponent(HostComponent);
    fixture.detectChanges();
    const host: HTMLElement = fixture.nativeElement;
    // While the answer is written the section reads as ordinary Markdown.
    expect(host.querySelector('details')).toBeNull();
    expect(host.querySelector('strong')?.textContent).toBe('Technische details');

    fixture.componentInstance.collapse.set(true);
    fixture.detectChanges();

    const details = host.querySelector('details') as HTMLDetailsElement;
    expect(host.querySelectorAll('details').length).toBe(1);
    expect(details.open).toBeFalse();
    expect(details.querySelector('summary')?.textContent).toBe('Technische details');
    expect(details.querySelector('code')?.textContent).toBe('E42');
    expect(details.textContent).toContain('<details open ontoggle="alert(1)">');
    expect(host.querySelectorAll('[ontoggle]').length).toBe(0);
    expectOnlyTheRenderersMarkup(host.firstElementChild as HTMLElement);

    // The reader opens it; rendering the same text again leaves it open.
    details.open = true;
    fixture.detectChanges();
    expect((host.querySelector('details') as HTMLDetailsElement).open).toBeTrue();
    expect(host.querySelector('details')).toBe(details);
  });
});

const answer = 'You cannot save yet.\n\n## Technical details\n\nValidation `end-date-required`.';

@Component({
  standalone: true,
  imports: [NhAssistantThreadComponent],
  template: `<nh-assistant-thread
    [messages]="messages()"
    [streaming]="streaming()"
    [writingMessageId]="writingMessageId()"
    [markdown]="markdown()"
    [collapseTechnicalDetails]="collapse()" />`
})
class ThreadHostComponent {
  readonly streaming = signal(false);
  readonly writingMessageId = signal<string | null>(null);
  readonly markdown = signal(true);
  readonly collapse = signal(true);
  readonly messages = signal<Message[]>([
    { id: 'message-1', role: 'user', createdAt: '2026-12-10T10:00:00Z', parts: [{ type: 'text', text: answer }] },
    {
      id: 'message-2', role: 'assistant', createdAt: '2026-12-10T10:00:01Z',
      parts: [
        { type: 'text', text: answer },
        {
          type: 'tool-call', invocationId: 'call-1', toolId: 'projects.search', toolVersion: 1, displayName: 'Search', status: 'succeeded',
          argumentsPreview: '{}', resultPreview: '[]', resultCode: null
        },
        { type: 'text', text: answer }
      ]
    },
    { id: 'message-3', role: 'application', createdAt: '2026-12-10T10:00:02Z', parts: [{ type: 'text', text: answer }] },
    { id: 'message-rule', role: 'assistant', authorKind: 'rule', createdAt: '2026-12-10T10:00:02Z', parts: [{ type: 'text', text: answer }] },
    { id: 'message-4', role: 'assistant', createdAt: '2026-12-10T10:00:03Z', parts: [{ type: 'text', text: answer }] }
  ]);

  add(message: Pick<Message, 'id' | 'role'> & Partial<Message>): void {
    this.messages.update(messages => [...messages, { createdAt: '2026-12-10T10:01:00Z', parts: [], ...message }]);
  }

  /** Appends a delta to a message as the store's reducer does: a new message and a new text part. */
  write(messageId: string, delta: string): void {
    this.messages.update(messages => messages.map(message => {
      if (message.id !== messageId) {
        return message;
      }

      const last = message.parts.at(-1);
      return last?.type === 'text'
        ? { ...message, parts: [...message.parts.slice(0, -1), { type: 'text', text: last.text + delta }] }
        : { ...message, parts: [...message.parts, { type: 'text', text: delta }] };
    }));
  }
}

describe('NhAssistantThreadComponent technical details', () => {
  let fixture: ComponentFixture<ThreadHostComponent>;
  let host: ThreadHostComponent;
  let element: HTMLElement;

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [
        provideTranslateService({ fallbackLang: 'en' }),
        provideNhAssistant({ apiBaseUrl: '/api/assistant', getAccessToken: () => 'token' })
      ]
    });
    await TestBed.inject(NhAssistantMarkdownLibraries).load();
    fixture = TestBed.createComponent(ThreadHostComponent);
    host = fixture.componentInstance;
    element = fixture.nativeElement;
  });

  /** Per message, how many of its text bubbles hold a closed disclosure. */
  function disclosures(): Record<string, number> {
    fixture.detectChanges();
    return Object.fromEntries(Array.from(element.querySelectorAll('article')).map(article => [
      article.getAttribute('data-message-id') ?? '',
      article.querySelectorAll('.bubble details.nh-assistant-technical-details:not([open])').length
    ]));
  }

  function disclosureOf(messageId: string): HTMLDetailsElement | null {
    return element.querySelector<HTMLDetailsElement>(`article[data-message-id="${messageId}"] details`);
  }

  it('closes the trailing section of the last text of a finished answer of the assistant only', () => {
    expect(disclosures()).toEqual({ 'message-1': 0, 'message-2': 1, 'message-3': 0, 'message-rule': 0, 'message-4': 1 });

    const bubbles = element.querySelectorAll('article[data-message-id="message-2"] .bubble');
    // The text before the tool call is not the end of the answer.
    expect(bubbles[0].querySelector('details')).toBeNull();
    expect(bubbles[0].querySelector('h2')?.textContent).toBe('Technical details');
    expect(bubbles[1].querySelector('summary')?.textContent).toBe('Technical details');
    // The person's own message stays the text they typed; the application's and a rule's stay open.
    expect(element.querySelector('article[data-message-id="message-1"] .bubble')?.textContent).toBe(answer);
    expect(element.querySelector('article[data-message-id="message-3"] h2')?.textContent).toBe('Technical details');
    expect(element.querySelector('article[data-message-id="message-rule"] h2')?.textContent).toBe('Technical details');
  });

  it('shows the answer a turn writes as ordinary Markdown at every delta and closes its section once, when the turn ends', () => {
    fixture.detectChanges();
    // The reader opened the section of the last answer and left the one before it closed.
    const opened = disclosureOf('message-4')!;
    const closed = disclosureOf('message-2')!;
    opened.open = true;
    /** The finished answers keep their HTML: the same elements, as the reader left them. */
    const expectFinishedAnswersUntouched = (context: string) => {
      fixture.detectChanges();
      expect(disclosureOf('message-4')).withContext(context).toBe(opened);
      expect(opened.open).withContext(context).toBeTrue();
      expect(disclosureOf('message-2')).withContext(context).toBe(closed);
      expect(closed.open).withContext(context).toBeFalse();
    };

    // The store shows a turn as streaming before the person's message and the answer are there.
    host.streaming.set(true);
    expectFinishedAnswersUntouched('the turn starts');
    host.add({ id: 'message-5', role: 'user', parts: [{ type: 'text', text: 'And the next one?' }] });
    expectFinishedAnswersUntouched('the person\'s message arrives');
    host.add({ id: 'message-6', role: 'assistant' });
    expectFinishedAnswersUntouched('the answer starts');

    let sawHeading = false;
    for (const delta of answer.match(/\S+\s*|\s+/g) ?? []) {
      host.write('message-6', delta);
      expectFinishedAnswersUntouched(`after "${delta}"`);
      expect(disclosureOf('message-6')).withContext(`after "${delta}"`).toBeNull();
      sawHeading ||= element.querySelector('article[data-message-id="message-6"] h2')?.textContent === 'Technical details';
    }
    expect(sawHeading).withContext('while it is written the section reads as ordinary Markdown').toBeTrue();

    host.streaming.set(false);
    expectFinishedAnswersUntouched('the turn ended');
    const written = disclosureOf('message-6')!;
    expect(written.open).toBeFalse();
    expect(written.querySelector('summary')?.textContent).toBe('Technical details');
    expect(written.querySelector('code')?.textContent).toBe('end-date-required');
    expect(element.querySelector('article[data-message-id="message-6"] h2')).toBeNull();

    // It closed once: the next turn leaves it as the reader has it.
    written.open = true;
    host.streaming.set(true);
    fixture.detectChanges();
    expect(disclosureOf('message-6')).toBe(written);
    expect(written.open).toBeTrue();
  });

  it('keeps the answer `writingMessageId` names open while a message arrived after it', () => {
    fixture.detectChanges();
    host.streaming.set(true);
    host.add({ id: 'message-5', role: 'user', parts: [{ type: 'text', text: 'And the next one?' }] });
    host.add({ id: 'message-6', role: 'assistant', parts: [{ type: 'text', text: answer }] });
    host.add({ id: 'message-7', role: 'application', parts: [{ type: 'text', text: 'The import finished.' }] });

    // Without the name, the answer before the last message reads as finished.
    expect(disclosures()['message-6']).toBe(1);

    host.writingMessageId.set('message-6');
    expect(disclosures()).toEqual(jasmine.objectContaining({ 'message-2': 1, 'message-4': 1, 'message-6': 0 }));

    host.streaming.set(false);
    host.writingMessageId.set(null);
    expect(disclosures()['message-6']).toBe(1);
  });

  it('shows the answer of a turn that already runs when the thread opens as ordinary Markdown', () => {
    host.streaming.set(true);
    expect(disclosures()).toEqual({ 'message-1': 0, 'message-2': 1, 'message-3': 0, 'message-rule': 0, 'message-4': 0 });
    expect(element.querySelector('article[data-message-id="message-4"] h2')?.textContent).toBe('Technical details');

    host.streaming.set(false);
    expect(disclosures()['message-4']).toBe(1);
  });

  it('shows an answer that a turn continues as ordinary Markdown again until that turn ends', () => {
    expect(disclosures()['message-4']).toBe(1);

    // A decision resumes the turn in the same answer: nothing changed yet.
    host.streaming.set(true);
    expect(disclosures()['message-4']).toBe(1);

    host.write('message-4', ' Checked again.');
    expect(disclosures()['message-4']).toBe(0);
    host.write('message-4', ' Still missing.');
    expect(disclosures()['message-4']).toBe(0);

    host.streaming.set(false);
    expect(disclosures()['message-4']).toBe(1);
    expect(disclosureOf('message-4')?.textContent).toContain('Still missing.');
  });

  it('keeps a section the reader opened open while other messages arrive', () => {
    fixture.detectChanges();
    const details = disclosureOf('message-2')!;
    details.open = true;

    host.add({ id: 'message-5', role: 'user', parts: [{ type: 'text', text: 'Thanks.' }] });
    fixture.detectChanges();

    expect(disclosureOf('message-2')).toBe(details);
    expect(details.open).toBeTrue();
  });

  it('shows the section as ordinary Markdown when the host turns it off, and as text without Markdown', () => {
    host.collapse.set(false);
    expect(disclosures()).toEqual({ 'message-1': 0, 'message-2': 0, 'message-3': 0, 'message-rule': 0, 'message-4': 0 });
    expect(element.querySelector('article[data-message-id="message-4"] h2')?.textContent).toBe('Technical details');

    host.collapse.set(true);
    host.markdown.set(false);
    expect(disclosures()).toEqual({ 'message-1': 0, 'message-2': 0, 'message-3': 0, 'message-rule': 0, 'message-4': 0 });
    expect(element.querySelector('article[data-message-id="message-4"] .bubble')?.textContent).toBe(answer);
  });
});

describe('NhAssistantPanelComponent technical details', () => {
  @Component({ standalone: true, imports: [NhAssistantPanelComponent], template: '<nh-assistant-panel [collapseTechnicalDetails]="collapse()" />' })
  class PanelHostComponent {
    readonly collapse = signal(true);
  }

  const scenario: NhAssistantMockScenario = {
    agents: [{ id: 'projects', version: 1, displayNameKey: 'agents.projects', descriptionKey: 'agents.projects', canMutate: false }],
    timing: { firstEventDelayMs: 0, eventDelayMs: 0, chunkSize: 64 },
    turns: [
      { match: 'archive', steps: [{ text: 'Two tasks are still open.\n\n## Technical details\n\nThe archive action answered `409 project-has-open-tasks`.' }] },
      { steps: [{ text: 'Close the tasks first.\n\n**Technische details**\nCode `TSK-14` <details open ontoggle="alert(1)">.' }] }
    ]
  };

  function flush(): Promise<void> {
    return new Promise(resolve => setTimeout(resolve));
  }

  it('closes the section of each answer when its turn ends and leaves an opened one alone during the next turn', async () => {
    // An application that reads the page for every message: the turn shows as running before its
    // message is in the thread. The test lets the page be read once it rendered that moment.
    let pageRead: (() => void) | null = null;
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideTranslateService({ fallbackLang: 'en' }),
        provideNhAssistant({
          apiBaseUrl: '/api/assistant',
          getAccessToken: () => 'token',
          getPageContext: () => new Promise<null>(resolve => { pageRead = () => resolve(null); })
        }),
        provideNhAssistantMockApi(scenario)
      ]
    });
    await TestBed.inject(NhAssistantMarkdownLibraries).load();
    const store = TestBed.inject(NhAssistantStore);
    await store.initialize();
    const fixture = TestBed.createComponent(PanelHostComponent);
    fixture.detectChanges();
    TestBed.inject(NhAssistantPanelService).open();
    const overlay = TestBed.inject(OverlayContainer).getContainerElement();
    const answers = (): HTMLElement[] => Array.from(overlay.querySelectorAll<HTMLElement>('article[data-role="assistant"]'));
    /** Sends a message and renders after every step of the turn; reports what the answers showed meanwhile. */
    const turn = async (text: string, observe: () => void): Promise<void> => {
      const before = store.activeConversation()?.messages.length ?? 0;
      let sawTurnBeforeItsMessage = false;
      const sent = store.send(text);
      const ended = () => (store.activeConversation()?.messages.length ?? 0) === before + 2
        && !store.streaming() && store.activeConversation()?.status === 'idle';
      for (let attempt = 0; attempt < 400 && !ended(); attempt++) {
        await flush();
        fixture.detectChanges();
        observe();
        if (pageRead && store.streaming()) {
          sawTurnBeforeItsMessage = (store.activeConversation()?.messages.length ?? 0) === before;
          pageRead();
          pageRead = null;
        }
      }
      expect(await sent).toBeTrue();
      expect(ended()).withContext('the turn ended').toBeTrue();
      expect(sawTurnBeforeItsMessage).withContext('the turn showed as running before its message arrived').toBeTrue();
      fixture.detectChanges();
    };

    let sawOpenFirstAnswer = false;
    await turn('Why can I not archive Alpha?', () => {
      sawOpenFirstAnswer ||= store.streaming() && answers()[0]?.querySelector('h2')?.textContent === 'Technical details';
      expect(!store.streaming() || !answers()[0]?.querySelector('details')).withContext('no disclosure while the answer is written').toBeTrue();
    });
    expect(sawOpenFirstAnswer).withContext('the section read as ordinary Markdown while it was written').toBeTrue();
    const first = answers()[0].querySelector('details') as HTMLDetailsElement;
    expect(first.open).toBeFalse();
    expect(first.querySelector('summary')?.textContent).toBe('Technical details');
    expect(first.querySelector('code')?.textContent).toBe('409 project-has-open-tasks');

    // The reader opens it; from here on nothing may replace the answer's HTML.
    first.open = true;
    const replaced: MutationRecord[] = [];
    const observer = new MutationObserver(records => replaced.push(...records));
    observer.observe(answers()[0].querySelector('.bubble')!, { childList: true, subtree: true, characterData: true });

    await turn('And then?', () => {
      expect(answers()[0].querySelector('details')).withContext('the finished answer keeps its disclosure').toBe(first);
      expect(first.open).withContext('and it stays open').toBeTrue();
      expect(!store.streaming() || !answers()[1]?.querySelector('details')).withContext('no disclosure while the answer is written').toBeTrue();
    });
    replaced.push(...observer.takeRecords());
    observer.disconnect();

    expect(replaced.length).withContext('the finished answer was not rendered again').toBe(0);
    const second = answers()[1].querySelector('details') as HTMLDetailsElement;
    expect(second.open).toBeFalse();
    expect(second.querySelector('summary')?.textContent).toBe('Technische details');
    expect(second.textContent).toContain('<details open ontoggle="alert(1)">');
    expect(overlay.querySelectorAll('details.nh-assistant-technical-details').length).toBe(2);
    expect(overlay.querySelectorAll('[ontoggle]').length).toBe(0);

    // The host turns it off: both sections read as ordinary Markdown.
    fixture.componentInstance.collapse.set(false);
    fixture.detectChanges();
    expect(overlay.querySelector('details.nh-assistant-technical-details')).toBeNull();
    expect(answers()[0].querySelector('h2')?.textContent).toBe('Technical details');
  });
});
