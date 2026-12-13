import { DOCUMENT } from '@angular/common';
import { Injectable, inject } from '@angular/core';
import type { DOMPurify } from 'dompurify';
import type { Marked, Token, Tokens } from 'marked';
import { NH_ASSISTANT_CONFIG } from '../nh-assistant.config';
import { NhAssistantMarkdownLibraries, NhAssistantMarkdownLibrarySet } from './nh-assistant-markdown-libraries';

/** The tags model text may render as; shared with `nh-assistant-document`. */
export const nhAssistantMarkdownTags: readonly string[] = [
  'p', 'br', 'strong', 'em', 'del', 'code', 'pre', 'blockquote', 'ul', 'ol', 'li', 'a',
  'h1', 'h2', 'h3', 'h4', 'h5', 'h6', 'hr', 'table', 'thead', 'tbody', 'tr', 'th', 'td'
];
export const nhAssistantMarkdownAttributes: readonly string[] = ['href', 'title', 'start', 'align'];
/**
 * The allowed attributes that hold plain values rather than URIs: an ordered list's `start` and
 * a table cell's `align`. DOMPurify checks every attribute outside its URI-safe list against
 * `ALLOWED_URI_REGEXP`, which would drop `start="3"` and `align="center"`.
 */
export const nhAssistantMarkdownUriSafeAttributes: readonly string[] = ['start', 'align'];
const allowedUris = /^(?:https?:|mailto:|\/(?!\/)|#)/i;

/** Only change the source parameter. Preserve path, fragment and the encoding of other parameters. */
function attributeLink(link: Element, source: string): void {
  const href = link.getAttribute('href')?.trim();
  if (!href || !/^(?:https?:\/\/|\/(?!\/))/i.test(href)) {
    return;
  }

  const hash = href.indexOf('#');
  const fragment = hash < 0 ? '' : href.slice(hash);
  const url = hash < 0 ? href : href.slice(0, hash);
  const query = url.indexOf('?');
  const path = query < 0 ? url : url.slice(0, query);
  const parameters = query < 0 ? [] : url.slice(query + 1).split('&').filter(part => {
    const key = part.split('=', 1)[0];
    return part && new URLSearchParams('key=' + key).get('key')?.toLowerCase() !== 'utm_source';
  });
  parameters.push(new URLSearchParams({ utm_source: source }).toString());
  const destination = path + '?' + parameters.join('&') + fragment;
  link.setAttribute('href', destination);

  // A bare URL can show a previous source in its label. Keep authored labels and markup intact.
  if (!link.childElementCount && link.textContent === href && /[?&]utm_source=/i.test(href)) {
    link.textContent = destination;
  }
}

/** The class of the disclosure that holds the trailing "Technical details" section of an answer. */
export const nhAssistantTechnicalDetailsClass = 'nh-assistant-technical-details';

/** How `NhAssistantMarkdownRenderer.render` renders a text. */
export interface NhAssistantMarkdownRenderOptions {
  /**
   * Shows a trailing section whose heading is exactly "Technical details" or "Technische details" as a
   * closed disclosure the reader can open. For a finished answer of the assistant only.
   */
  readonly collapseTechnicalDetails?: boolean;
}

/** The trailing "Technical details" section of a text, cut from its source. */
interface TechnicalDetailsSection {
  /** The Markdown before the section's heading. */
  readonly before: string;
  /** The fixed label of the disclosure: one of the two headings, never the model's own text. */
  readonly label: string;
  /** The Markdown after the section's heading. */
  readonly details: string;
}

/** The two headings that open the section, as the disclosure shows them. */
const technicalDetailsLabels: readonly string[] = ['Technical details', 'Technische details'];

/**
 * The fixed label for the source text of a heading, or of the first line of a paragraph, that reads
 * exactly "Technical details" or "Technische details": plain or in bold, in any case, with at most
 * one colon after it, inside or outside the bold marks. `null` for anything else: other words, more
 * words, other characters that look the same, italics, an entity, a link, code or inline HTML.
 */
function technicalDetailsLabel(text: string): string | null {
  let title = text.trim();
  const colonOutside = title.endsWith(':');
  if (colonOutside) {
    title = title.slice(0, -1);
  }

  const bold = /^(\*\*|__)(.+)\1$/.exec(title);
  if (bold) {
    title = !colonOutside && bold[2].endsWith(':') ? bold[2].slice(0, -1) : bold[2];
  }

  const wanted = title.toLowerCase();
  return technicalDetailsLabels.find(label => label.toLowerCase() === wanted) ?? null;
}

export function nhAssistantEscapeHtml(text: string): string {
  return text
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;')
    .replace(/'/g, '&#39;');
}

/**
 * Renders model text as Markdown into a strict HTML subset. Inline HTML in the model text
 * is shown as literal text, images render as their alt text, and the result is sanitized
 * with DOMPurify. Links open in a new tab with `rel="noopener noreferrer"`. Until `marked` and
 * DOMPurify have loaded, and on the server, the text shows escaped in one paragraph.
 *
 * With `collapseTechnicalDetails`, a trailing section headed "Technical details" or "Technische
 * details" (a Markdown heading of any level, or a line that is only that text, plain or in bold, at
 * the start of a paragraph) shows as a closed `<details>` element: a model often writes its headings
 * as plain lines. The renderer cuts the source at that heading, renders and sanitizes
 * the two parts on their own with the same strict rules, and writes the `<details>` and its
 * `<summary>` itself with a fixed label: no tag, attribute or text of the model reaches the markup
 * around the parts, and `details` and `summary` stay outside the tags model text may render as.
 * A link reference that one part defines and the other uses shows as its text.
 */
@Injectable({ providedIn: 'root' })
export class NhAssistantMarkdownRenderer {
  private readonly document = inject(DOCUMENT);
  private readonly utmSource = inject(NH_ASSISTANT_CONFIG, { optional: true })?.markdown?.utmSource?.trim();
  private readonly libraries = inject(NhAssistantMarkdownLibraries);
  private marked: Marked | null = null;
  private purifier: DOMPurify | null = null;

  /** Whether the next `render` gives Markdown rather than the escaped fallback; reads a signal. */
  isReady(): boolean {
    return this.libraries.get() !== null;
  }

  render(text: string, options: NhAssistantMarkdownRenderOptions = {}): string {
    const libraries = this.libraries.get();
    const purifier = libraries ? this.getPurifier(libraries) : null;
    if (!libraries || !purifier) {
      return `<p>${nhAssistantEscapeHtml(text)}</p>`;
    }

    this.marked ??= this.createMarked(libraries);
    const section = options.collapseTechnicalDetails ? this.technicalDetailsOf(this.marked, text) : null;
    if (!section) {
      return this.renderSafe(this.marked, purifier, text);
    }

    // Each part is sanitized on its own; the markup between them is fixed and holds no model text.
    return this.renderSafe(this.marked, purifier, section.before)
      + `<details class="${nhAssistantTechnicalDetailsClass}"><summary>${nhAssistantEscapeHtml(section.label)}</summary>`
      + this.renderSafe(this.marked, purifier, section.details)
      + '</details>';
  }

  private renderSafe(marked: Marked, purifier: DOMPurify, text: string): string {
    const html = marked.parse(text, { async: false });
    return purifier.sanitize(html, {
      ALLOWED_TAGS: [...nhAssistantMarkdownTags],
      ALLOWED_ATTR: [...nhAssistantMarkdownAttributes],
      ADD_URI_SAFE_ATTR: [...nhAssistantMarkdownUriSafeAttributes],
      ALLOWED_URI_REGEXP: allowedUris,
      ALLOW_DATA_ATTR: false,
      ALLOW_ARIA_ATTR: false
    });
  }

  /**
   * Finds the trailing "Technical details" section: the last top-level heading, or first line of a
   * paragraph, plain or bold, with that text, when text stands before it and after it, and neither a
   * heading of the same or a higher level nor a horizontal rule follows it. After a line that is no
   * Markdown heading, any heading ends the section. A heading inside a code block, a list or a
   * quotation is no top-level block and never counts, nor does a line further down in a paragraph,
   * and a text that is only the section stays open: closed, it would show no answer at all. Returns
   * `null` when there is no such section, so the text renders as it is.
   */
  private technicalDetailsOf(marked: Marked, text: string): TechnicalDetailsSection | null {
    const source = text.replace(/\r\n?/g, '\n');
    let tokens: Token[];
    try {
      tokens = marked.lexer(source);
    } catch {
      return null;
    }

    let offset = 0;
    let found: { start: number; end: number; label: string; depth: number | null } | null = null;
    for (const token of tokens) {
      const start = offset;
      if (!source.startsWith(token.raw, start)) {
        // The blocks do not add up to the source: leave the text as it is rather than cut it wrongly.
        return null;
      }
      offset += token.raw.length;

      if (token.type === 'heading') {
        const heading = token as Tokens.Heading;
        const label = technicalDetailsLabel(heading.text);
        if (label) {
          found = { start, end: offset, label, depth: heading.depth };
        } else if (found && (found.depth === null || heading.depth <= found.depth)) {
          // Another section follows: the technical details are not the end of the answer.
          found = null;
        }
      } else if (token.type === 'paragraph') {
        // The heading as a line of its own: a model that writes no Markdown headings writes this.
        const line = token.raw.split('\n', 1)[0];
        const label = technicalDetailsLabel(line);
        if (label) {
          found = { start, end: Math.min(offset, start + line.length + 1), label, depth: null };
        }
      } else if (token.type === 'hr') {
        // A rule ends the section: what follows it is the answer again.
        found = null;
      }
    }

    if (!found) {
      return null;
    }

    const before = source.slice(0, found.start);
    const details = source.slice(found.end);
    if (before.trim().length === 0 || details.trim().length === 0) {
      return null;
    }

    return { before, label: found.label, details };
  }

  private createMarked(libraries: NhAssistantMarkdownLibrarySet): Marked {
    return new libraries.Marked({
      gfm: true,
      breaks: true,
      async: false,
      renderer: {
        html(token: Tokens.HTML | Tokens.Tag): string {
          return nhAssistantEscapeHtml(token.text);
        },
        image(token: Tokens.Image): string {
          return nhAssistantEscapeHtml(token.text);
        }
      }
    });
  }

  private getPurifier(libraries: NhAssistantMarkdownLibrarySet): DOMPurify | null {
    if (this.purifier) {
      return this.purifier;
    }

    const view = this.document.defaultView;
    if (!view) {
      return null;
    }

    const purifier = libraries.createDOMPurify(view);
    if (!purifier.isSupported) {
      return null;
    }

    purifier.addHook('afterSanitizeAttributes', node => {
      if (node.tagName === 'A') {
        node.setAttribute('target', '_blank');
        node.setAttribute('rel', 'noopener noreferrer');
        if (this.utmSource) {
          attributeLink(node, this.utmSource);
        }
      }
    });

    this.purifier = purifier;
    return purifier;
  }
}
