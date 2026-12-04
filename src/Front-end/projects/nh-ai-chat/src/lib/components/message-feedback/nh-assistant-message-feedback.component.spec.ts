import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideTranslateService } from '@ngx-translate/core';
import { of, throwError } from 'rxjs';
import { Message, MessageFeedback } from '../../models/assistant-api.models';
import { provideNhAssistant } from '../../provide-nh-assistant';
import { NhAssistantApiService } from '../../services/nh-assistant-api.service';
import { NhAssistantApiError } from '../../services/nh-assistant-transport';
import { NhAssistantThreadComponent } from '../thread/nh-assistant-thread.component';
import { NhAssistantMessageFeedbackComponent } from './nh-assistant-message-feedback.component';

function stored(rating: MessageFeedback['rating'], category: MessageFeedback['category'] = null, text: string | null = null): MessageFeedback {
  return {
    messageId: 'message-2',
    rating,
    category,
    text,
    createdAt: '2026-12-03T10:00:00Z',
    updatedAt: '2026-12-03T10:00:00Z'
  };
}

describe('NhAssistantMessageFeedbackComponent', () => {
  let api: jasmine.SpyObj<NhAssistantApiService>;
  let fixture: ComponentFixture<NhAssistantMessageFeedbackComponent>;
  let changed: (MessageFeedback | null)[];

  beforeEach(() => {
    api = jasmine.createSpyObj<NhAssistantApiService>('NhAssistantApiService', ['giveMessageFeedback', 'withdrawMessageFeedback']);
    TestBed.configureTestingModule({
      providers: [
        provideTranslateService(),
        provideNhAssistant({ apiBaseUrl: '/api/assistant', getAccessToken: () => 'token', translations: 'host' }),
        { provide: NhAssistantApiService, useValue: api }
      ]
    });
    fixture = TestBed.createComponent(NhAssistantMessageFeedbackComponent);
    changed = [];
    fixture.componentInstance.changed.subscribe(value => changed.push(value));
  });

  function render(initial: MessageFeedback | null = null): HTMLElement {
    fixture.componentRef.setInput('conversationId', 'conversation-1');
    fixture.componentRef.setInput('messageId', 'message-2');
    fixture.componentRef.setInput('initial', initial);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  function thumb(rating: 'up' | 'down'): HTMLButtonElement {
    return (fixture.nativeElement as HTMLElement).querySelector(`button[data-rating="${rating}"]`) as HTMLButtonElement;
  }

  function click(button: HTMLElement): void {
    button.click();
    fixture.detectChanges();
  }

  it('offers two named toggle buttons in one labelled group and asks nothing before a rating', () => {
    const element = render();

    const group = element.querySelector('[role="group"]') as HTMLElement;
    expect(group.getAttribute('aria-label')).toBe('nh-assistant.message-feedback.label');
    expect(thumb('up').getAttribute('aria-label')).toBe('nh-assistant.message-feedback.up');
    expect(thumb('down').getAttribute('aria-label')).toBe('nh-assistant.message-feedback.down');
    expect(thumb('up').getAttribute('aria-pressed')).toBe('false');
    expect(thumb('down').getAttribute('aria-pressed')).toBe('false');
    expect(element.querySelector('form')).toBeNull();
  });

  it('stores a thumb up at once and thanks the person without a question', () => {
    api.giveMessageFeedback.and.returnValue(of(stored('up')));
    const element = render();

    click(thumb('up'));

    expect(api.giveMessageFeedback).toHaveBeenCalledOnceWith('conversation-1', 'message-2', 'up', null, null);
    expect(thumb('up').getAttribute('aria-pressed')).toBe('true');
    expect(element.querySelector('[role="status"]')?.textContent).toContain('nh-assistant.message-feedback.thanks');
    expect(element.querySelector('form')).toBeNull();
    expect(changed).toEqual([stored('up')]);
  });

  it('keeps the question open when the host passes the stored thumb down back', () => {
    api.giveMessageFeedback.and.returnValue(of(stored('down')));
    const element = render();

    click(thumb('down'));
    // The thread writes the stored rating into its message, which comes back as `initial`.
    fixture.componentRef.setInput('initial', stored('down'));
    fixture.detectChanges();

    expect(element.querySelector('form')).not.toBeNull();
    expect(thumb('down').getAttribute('aria-pressed')).toBe('true');
  });

  it('stores a thumb down at once and then asks for an optional reason and text', () => {
    api.giveMessageFeedback.and.returnValues(of(stored('down')), of(stored('down', 'incomplete', 'No dates.')));
    const element = render();

    click(thumb('down'));

    expect(api.giveMessageFeedback).toHaveBeenCalledOnceWith('conversation-1', 'message-2', 'down', null, null);
    const options = Array.from(element.querySelectorAll<HTMLInputElement>('fieldset input[type="checkbox"]'));
    expect(options.map(option => option.value)).toEqual(['incorrect', 'incomplete', 'not-what-i-asked', 'wrong-action', 'other']);
    // The reason is optional: Send works without one.
    expect((element.querySelector('button[type="submit"]') as HTMLButtonElement).disabled).toBeFalse();

    click(options[1]);
    const textarea = element.querySelector('textarea') as HTMLTextAreaElement;
    textarea.value = '  No dates.  ';
    textarea.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    click(element.querySelector('button[type="submit"]') as HTMLButtonElement);

    expect(api.giveMessageFeedback.calls.mostRecent().args).toEqual(['conversation-1', 'message-2', 'down', 'incomplete', 'No dates.']);
    expect(element.querySelector('form')).toBeNull();
    expect(element.querySelector('[role="status"]')?.textContent).toContain('nh-assistant.message-feedback.thanks');
    expect(changed.length).toBe(2);
  });

  it('keeps the thumb down when the person skips the question', () => {
    api.giveMessageFeedback.and.returnValue(of(stored('down')));
    const element = render();
    click(thumb('down'));

    click(element.querySelector('.text-button') as HTMLButtonElement);

    expect(element.querySelector('form')).toBeNull();
    expect(thumb('down').getAttribute('aria-pressed')).toBe('true');
    expect(api.giveMessageFeedback).toHaveBeenCalledTimes(1);
    expect(api.withdrawMessageFeedback).not.toHaveBeenCalled();
  });

  it('shows the stored rating and takes it back when the chosen thumb is selected again', () => {
    api.withdrawMessageFeedback.and.returnValue(of(undefined));
    render(stored('up'));
    expect(thumb('up').getAttribute('aria-pressed')).toBe('true');
    expect(thumb('up').getAttribute('aria-label')).toBe('nh-assistant.message-feedback.withdraw-up');

    click(thumb('up'));

    expect(api.withdrawMessageFeedback).toHaveBeenCalledOnceWith('conversation-1', 'message-2');
    expect(thumb('up').getAttribute('aria-pressed')).toBe('false');
    expect(changed).toEqual([null]);
  });

  it('keeps the earlier rating and reports the error when the server refuses', () => {
    api.giveMessageFeedback.and.returnValue(throwError(() => new NhAssistantApiError(409, 'assistant-message-feedback-not-accepted', 'nh-assistant.errors.assistant-message-feedback-not-accepted')));
    const element = render(stored('up'));

    click(thumb('down'));

    expect(thumb('up').getAttribute('aria-pressed')).toBe('true');
    expect(thumb('down').getAttribute('aria-pressed')).toBe('false');
    expect(element.querySelector('[role="alert"]')).not.toBeNull();
    expect(element.querySelector('form')).toBeNull();
    expect(changed).toEqual([]);
  });
});

@Component({
  standalone: true,
  imports: [NhAssistantThreadComponent],
  template: `<nh-assistant-thread [messages]="messages()" conversationId="conversation-1" [messageFeedback]="on()" [streaming]="streaming()" />`
})
class ThreadHostComponent {
  readonly on = signal(true);
  readonly streaming = signal(false);
  readonly messages = signal<Message[]>([
    { id: 'message-1', role: 'user', createdAt: '2026-12-03T10:00:00Z', parts: [{ type: 'text', text: 'Plan the roadmap.' }] },
    { id: 'message-2', role: 'assistant', createdAt: '2026-12-03T10:00:01Z', parts: [{ type: 'text', text: 'Three milestones.' }], feedback: stored('down', 'incomplete') },
    { id: 'message-3', role: 'user', createdAt: '2026-12-03T10:00:02Z', parts: [{ type: 'text', text: 'And the dates?' }] },
    { id: 'message-4', role: 'assistant', createdAt: '2026-12-03T10:00:03Z', parts: [{ type: 'text', text: 'March, June and' }] }
  ]);
}

describe('NhAssistantThreadComponent message feedback', () => {
  let fixture: ComponentFixture<ThreadHostComponent>;

  beforeEach(() => {
    const api = jasmine.createSpyObj<NhAssistantApiService>('NhAssistantApiService', ['giveMessageFeedback', 'withdrawMessageFeedback', 'getArtifacts']);
    api.getArtifacts.and.returnValue(of([]));
    TestBed.configureTestingModule({
      providers: [
        provideTranslateService(),
        provideNhAssistant({ apiBaseUrl: '/api/assistant', getAccessToken: () => 'token', translations: 'host' }),
        { provide: NhAssistantApiService, useValue: api }
      ]
    });
    fixture = TestBed.createComponent(ThreadHostComponent);
  });

  function rated(): string[] {
    fixture.detectChanges();
    return Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('article'))
      .filter(article => article.querySelector('nh-assistant-message-feedback'))
      .map(article => article.getAttribute('data-message-id') ?? '');
  }

  it('shows the rating under every finished answer of the assistant, with the stored rating', () => {
    expect(rated()).toEqual(['message-2', 'message-4']);
    const first = (fixture.nativeElement as HTMLElement).querySelector('article[data-message-id="message-2"] button[data-rating="down"]');
    expect(first?.getAttribute('aria-pressed')).toBe('true');
  });

  it('leaves the answer that still streams, answers the server excludes, and everything while ratings are off', () => {
    fixture.componentInstance.streaming.set(true);
    expect(rated()).toEqual(['message-2']);

    fixture.componentInstance.streaming.set(false);
    fixture.componentInstance.messages.update(messages => messages.map(message => message.id === 'message-4' ? { ...message, canGiveFeedback: false } : message));
    expect(rated()).toEqual(['message-2']);

    fixture.componentInstance.on.set(false);
    expect(rated()).toEqual([]);
  });
});
