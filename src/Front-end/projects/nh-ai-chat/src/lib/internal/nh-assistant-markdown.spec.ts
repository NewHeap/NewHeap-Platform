import { Component, EnvironmentInjector, createEnvironmentInjector, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideNhAssistant } from '../provide-nh-assistant';
import { NhAssistantMarkdownRenderer } from './nh-assistant-markdown';
import { NhAssistantMarkdownLibraries } from './nh-assistant-markdown-libraries';
import { NhAssistantMarkdownPipe } from './nh-assistant-markdown.pipe';

function toElement(html: string): HTMLElement {
  const element = document.createElement('div');
  element.innerHTML = html;
  return element;
}

describe('NhAssistantMarkdownRenderer before marked and DOMPurify have loaded', () => {
  @Component({
    selector: 'nh-markdown-host',
    imports: [NhAssistantMarkdownPipe],
    template: '<div [innerHTML]="text() | nhAssistantMarkdown"></div>'
  })
  class MarkdownHostComponent {
    readonly text = signal('**Bold** <script>window.__nhAssistantPwned = true</script>');
  }

  it('shows the text escaped, then renders Markdown once the libraries have loaded', async () => {
    const renderer = TestBed.inject(NhAssistantMarkdownRenderer);

    const fallback = toElement(renderer.render('**Bold** <b>tag</b>'));
    expect(fallback.querySelector('strong')).toBeNull();
    expect(fallback.querySelector('b')).toBeNull();
    expect(fallback.textContent).toBe('**Bold** <b>tag</b>');
    expect(renderer.isReady()).toBeFalse();

    await TestBed.inject(NhAssistantMarkdownLibraries).load();

    expect(renderer.isReady()).toBeTrue();
    expect(toElement(renderer.render('**Bold**')).querySelector('strong')?.textContent).toBe('Bold');
  });

  it('renders text in a template again once the libraries have loaded', async () => {
    const fixture = TestBed.createComponent(MarkdownHostComponent);
    fixture.detectChanges();

    const host: HTMLElement = fixture.nativeElement;
    expect(host.querySelector('strong')).toBeNull();
    expect(host.querySelector('script')).toBeNull();

    await TestBed.inject(NhAssistantMarkdownLibraries).load();
    fixture.detectChanges();

    expect(host.querySelector('strong')?.textContent).toBe('Bold');
    expect(host.querySelector('script')).toBeNull();
  });
});

describe('NhAssistantMarkdownRenderer', () => {
  let renderer: NhAssistantMarkdownRenderer;

  beforeEach(async () => {
    await TestBed.inject(NhAssistantMarkdownLibraries).load();
    renderer = TestBed.inject(NhAssistantMarkdownRenderer);
  });

  it('renders basic Markdown', () => {
    const element = toElement(renderer.render('**Bold** and `code`\n\n- one\n- two'));

    expect(element.querySelector('strong')?.textContent).toBe('Bold');
    expect(element.querySelector('code')?.textContent).toBe('code');
    expect(element.querySelectorAll('li').length).toBe(2);
  });

  it('never renders a script tag from model text', () => {
    const html = renderer.render('Hello <script>window.__nhAssistantPwned = true</script>');
    const element = toElement(html);

    expect(element.querySelector('script')).toBeNull();
    expect(element.textContent).toContain('<script>');
    expect((window as unknown as Record<string, unknown>)['__nhAssistantPwned']).toBeUndefined();
  });

  it('shows inline HTML as text instead of markup', () => {
    const element = toElement(renderer.render('<img src=x onerror="alert(1)"> <b onclick="x()">b</b> <iframe src="https://example.com"></iframe>'));

    expect(element.querySelector('img, b, iframe')).toBeNull();
    expect(element.querySelectorAll('[onerror], [onclick], [src]').length).toBe(0);
    expect(element.textContent).toContain('<img src=x onerror="alert(1)">');
  });

  it('drops javascript and data URLs from links and never renders images', () => {
    const element = toElement(renderer.render('[click](javascript:alert(1)) [data](data:text/html;base64,PHNjcmlwdD4=) ![pixel](https://tracker.example/p.png)'));

    for (const anchor of Array.from(element.querySelectorAll('a'))) {
      expect(anchor.getAttribute('href')).toBeNull();
    }
    expect(element.querySelector('img')).toBeNull();
    expect(element.textContent).toContain('pixel');
  });

  it('shows data the server escaped with NhAssistantMarkdown.Escape literally, with its line breaks', () => {
    // The project name and its escaped text of AssistantMarkdownTests on the server.
    const projectName = '# **Launch** <b>now</b> [site](https://evil.example) _v2_ ~~old~~ | www.example.com & co';
    const escaped = String.raw`\# \*\*Launch\*\* \<b\>now\<\/b\> \[site\]\(https\:\/\/evil\.example\) \_v2\_ \~\~old\~\~ \| www\.example\.com \& co`;

    const element = toElement(renderer.render(`${escaped}\nfinished.`));
    const paragraph = element.querySelector('p');

    expect(element.children.length).toBe(1);
    // Only the line break is markup: no heading, emphasis, link, HTML or table.
    expect(Array.from(paragraph?.querySelectorAll('*') ?? []).map(node => node.tagName)).toEqual(['BR']);
    expect(paragraph?.firstChild?.textContent).toBe(projectName);
    expect(paragraph?.lastChild?.textContent).toBe('finished.');
  });

  it('opens safe links in a new tab with rel="noopener noreferrer"', () => {
    const anchor = toElement(renderer.render('[docs](https://example.com/docs)')).querySelector('a');

    expect(anchor?.getAttribute('href')).toBe('https://example.com/docs');
    expect(anchor?.getAttribute('target')).toBe('_blank');
    expect(anchor?.getAttribute('rel')).toBe('noopener noreferrer');
  });

  it('sets one encoded source only on sanitized web links in the configured assistant scope', () => {
    const scope = createEnvironmentInjector([
      provideNhAssistant({
        apiBaseUrl: '/api/assistant',
        getAccessToken: () => null,
        translations: 'host',
        markdown: { enabled: true, utmSource: ' portal & team ' }
      })
    ], TestBed.inject(EnvironmentInjector));
    try {
      const text = '[**Docs**](https://example.org/a?q=a%20b&utm_source=old&UTM_SOURCE=two&utm%5Fsource=three#start)';
      const scoped = scope.get(NhAssistantMarkdownRenderer);
      const element = toElement(scoped.render([
        text, 'http://example.org/?utm_source=old', '[Mail](mailto:user@example.org) [Here](#heading)',
        '[Unsafe](javascript:alert(1)) [Other](//example.org/)', '## Technical details', '[Project](/projects/42)'
      ].join('\n\n'), { collapseTechnicalDetails: true }));

      const links = Array.from(element.querySelectorAll('a'));
      expect(links.map(a => a.getAttribute('href'))).toEqual([
        'https://example.org/a?q=a%20b&utm_source=portal+%26+team#start',
        'http://example.org/?utm_source=portal+%26+team',
        'mailto:user@example.org', '#heading', null, null, '/projects/42?utm_source=portal+%26+team'
      ]);
      expect(links[0].querySelector('strong')?.textContent).toBe('Docs');
      expect(links[1].textContent).toBe(links[1].href);
      expect(links[0].target).toBe('_blank');
      expect(links[0].rel).toBe('noopener noreferrer');
      expect(element.querySelector('details a')).toBe(links[6]);
      expect(toElement(renderer.render(text)).querySelector('a')?.getAttribute('href'))
        .toBe('https://example.org/a?q=a%20b&utm_source=old&UTM_SOURCE=two&utm%5Fsource=three#start');
    } finally {
      scope.destroy();
    }
  });

  it('keeps the start of an ordered list and the alignment of table columns', () => {
    const element = toElement(renderer.render([
      '3. three',
      '4. four',
      '',
      '| Left | Center | Right | Plain |',
      '| :--- | :---: | ---: | --- |',
      '| a | b | c | d |'
    ].join('\n')));

    expect(element.querySelector('ol')?.getAttribute('start')).toBe('3');
    expect(Array.from(element.querySelectorAll('th')).map(cell => cell.getAttribute('align'))).toEqual(['left', 'center', 'right', null]);
    expect(Array.from(element.querySelectorAll('td')).map(cell => cell.getAttribute('align'))).toEqual(['left', 'center', 'right', null]);
  });

  it('keeps no attribute outside its allow-list', () => {
    const element = toElement(renderer.render([
      '3. [docs](https://example.com/docs "Docs")',
      '',
      '- [x] done',
      '',
      '```js',
      'const answer = 42;',
      '```',
      '',
      '| Left | Center |',
      '| :--- | :---: |',
      '| a | b |'
    ].join('\n')));

    const names = new Set(Array.from(element.querySelectorAll('*')).flatMap(node => node.getAttributeNames()));

    expect([...names].sort()).toEqual(['align', 'href', 'rel', 'start', 'target', 'title']);
    // Marked writes a language class and a task-list checkbox; neither survives.
    expect(element.querySelector('code')?.hasAttribute('class')).toBeFalse();
    expect(element.querySelector('input')).toBeNull();
  });
});
