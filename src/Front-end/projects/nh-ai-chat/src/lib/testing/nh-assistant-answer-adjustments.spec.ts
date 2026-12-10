import { OverlayContainer } from '@angular/cdk/overlay';
import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslateService, provideTranslateService } from '@ngx-translate/core';
import { NhAssistantMockBackend, NhAssistantMockScenario, provideNhAssistantMockApi } from '@newheap/platform-ai-chat/testing';
import { firstValueFrom } from 'rxjs';
import { NhAssistantPanelComponent } from '../components/panel/nh-assistant-panel.component';
import { NhAssistantThreadComponent } from '../components/thread/nh-assistant-thread.component';
import { Message } from '../models/assistant-api.models';
import { provideNhAssistant } from '../provide-nh-assistant';
import { NhAssistantApiService } from '../services/nh-assistant-api.service';
import { NhAssistantPanelService } from '../services/nh-assistant-panel.service';
import { NhAssistantStore } from '../services/nh-assistant.store';

/**
 * Answer adjustments against the mock API: the buttons under the latest finished answer send a fixed
 * message through the store's normal send path, and the second use of the same adjustment offers once
 * to make it permanent through the preferences API.
 */
function scenario(overrides: Partial<NhAssistantMockScenario> = {}): NhAssistantMockScenario {
  return {
    agents: [{ id: 'projects', version: 1, displayNameKey: 'agents.projects', descriptionKey: 'agents.projects', canMutate: true }],
    timing: { firstEventDelayMs: 0, eventDelayMs: 0, chunkSize: 64 },
    turns: [
      {
        match: 'put project',
        steps: [{
          approval: {
            toolId: 'projects.hold', displayName: 'Put on hold', summary: 'Put project Alpha on hold', argumentsPreview: '{}', targets: ['Alpha'],
            approved: [{ text: 'Done.' }], rejected: [{ text: 'Left as it is.' }]
          }
        }]
      },
      { steps: [{ text: 'The launch moves to May.' }] }
    ],
    ...overrides
  };
}

function flush(): Promise<void> {
  return new Promise(resolve => setTimeout(resolve));
}

async function until(condition: () => boolean): Promise<void> {
  for (let attempt = 0; attempt < 200 && !condition(); attempt++) {
    await flush();
  }
  expect(condition()).withContext('the condition was never met').toBeTrue();
}

async function configure(script = scenario(), language = 'en'): Promise<NhAssistantStore> {
  TestBed.configureTestingModule({
    providers: [
      provideRouter([]),
      provideTranslateService({ fallbackLang: 'en' }),
      provideNhAssistant({ apiBaseUrl: '/api/assistant', getAccessToken: () => 'token' }),
      provideNhAssistantMockApi(script)
    ]
  });
  await firstValueFrom(TestBed.inject(TranslateService).use(language));
  const store = TestBed.inject(NhAssistantStore);
  await store.initialize();
  return store;
}

function userTexts(store: NhAssistantStore): string[] {
  return (store.activeConversation()?.messages ?? [])
    .filter(message => message.role === 'user')
    .map(message => message.parts.map(part => part.type === 'text' ? part.text : '').join(''));
}

describe('NhAssistantStore answer adjustments', () => {
  it('sends the adjustment as an ordinary message and offers once after the second use of the same one', async () => {
    const store = await configure();
    const backend = TestBed.inject(NhAssistantMockBackend);
    expect(store.canAdjustAnswer()).withContext('no conversation yet').toBeFalse();
    expect(await store.adjustAnswer('simpler', 'Explain the last answer more simply.')).toBeFalse();

    await store.send('When is the launch?');
    await until(() => store.canAdjustAnswer());
    expect(await store.adjustAnswer('simpler', 'Explain the last answer more simply.')).toBeTrue();
    await until(() => store.canAdjustAnswer());
    expect(store.answerAdjustmentOffer()).withContext('one use offers nothing').toBeNull();
    expect(await store.adjustAnswer('shorter', 'Give the last answer again, but shorter.')).toBeTrue();
    await until(() => store.canAdjustAnswer());
    expect(store.answerAdjustmentOffer()).withContext('another adjustment does not count').toBeNull();

    expect(await store.adjustAnswer('simpler', 'Explain the last answer more simply.')).toBeTrue();
    await until(() => store.answerAdjustmentOffer() !== null);

    expect(store.answerAdjustmentOffer()).toEqual({ adjustment: 'simpler', state: 'offered' });
    // Ordinary visible turns of the person, through the normal message endpoint.
    expect(userTexts(store)).toEqual([
      'When is the launch?',
      'Explain the last answer more simply.',
      'Give the last answer again, but shorter.',
      'Explain the last answer more simply.'
    ]);
    expect(backend.requests.filter(request => request.method === 'POST' && request.path.endsWith('/messages')).length).toBe(4);

    // Yes saves the matching preference through the preferences API and confirms.
    await store.acceptAnswerAdjustmentOffer();
    expect(store.answerAdjustmentOffer()).toEqual({ adjustment: 'simpler', state: 'saved' });
    expect(backend.requests.filter(request => request.method === 'PUT' && request.path === 'preferences').map(request => request.body))
      .toEqual([{ style: 'default', addressForm: 'informal', responseLength: 'normal', customInstructions: null, languageLevel: 'plain' }]);

    // The confirmation leaves with the next adjustment, and the same adjustment is not offered again.
    await until(() => store.canAdjustAnswer());
    await store.adjustAnswer('simpler', 'Explain the last answer more simply.');
    await until(() => store.canAdjustAnswer());
    await flush();
    expect(store.answerAdjustmentOffer()).toBeNull();
  });

  it('does not offer when no step is left, and dismisses on No', async () => {
    const store = await configure(scenario({
      preferences: { style: 'default', addressForm: 'informal', responseLength: 'short', customInstructions: null, languageLevel: 'professional' }
    }));
    const backend = TestBed.inject(NhAssistantMockBackend);
    await store.send('When is the launch?');
    for (const _ of [1, 2]) {
      await until(() => store.canAdjustAnswer());
      await store.adjustAnswer('shorter', 'Give the last answer again, but shorter.');
    }
    await until(() => store.canAdjustAnswer());
    await until(() => backend.requests.some(request => request.method === 'GET' && request.path === 'preferences'));
    await flush();
    expect(store.answerAdjustmentOffer()).withContext('already short').toBeNull();

    for (const _ of [1, 2]) {
      await until(() => store.canAdjustAnswer());
      await store.adjustAnswer('more-technical', 'Explain the last answer more technically.');
    }
    await until(() => store.answerAdjustmentOffer() !== null);
    store.dismissAnswerAdjustmentOffer();

    expect(store.answerAdjustmentOffer()).toBeNull();
    expect(backend.requests.some(request => request.method === 'PUT' && request.path === 'preferences')).toBeFalse();
  });

  it('keeps the offer and says so when the preference cannot be stored', async () => {
    const store = await configure();
    await store.send('When is the launch?');
    for (const _ of [1, 2]) {
      await until(() => store.canAdjustAnswer());
      await store.adjustAnswer('more-detail', 'Explain the last answer in more detail.');
    }
    await until(() => store.answerAdjustmentOffer() !== null);
    const api = TestBed.inject(NhAssistantApiService);
    const update = spyOn(api, 'updatePreferences').and.callFake(() => { throw new Error('offline'); });

    await store.acceptAnswerAdjustmentOffer();
    expect(store.answerAdjustmentOffer()).toEqual({ adjustment: 'more-detail', state: 'failed' });

    update.and.callThrough();
    await store.acceptAnswerAdjustmentOffer();
    expect(store.answerAdjustmentOffer()).toEqual({ adjustment: 'more-detail', state: 'saved' });
    expect((await firstValueFrom(api.getPreferences())).responseLength).toBe('long');
  });

  it('takes no adjustment while an approval waits', async () => {
    const store = await configure();
    await store.send('Put project Alpha on hold.');
    await until(() => store.activeConversation()?.status === 'waiting-for-approval');

    expect(store.canAdjustAnswer()).toBeFalse();
    expect(await store.adjustAnswer('shorter', 'Give the last answer again, but shorter.')).toBeFalse();
    expect(userTexts(store)).toEqual(['Put project Alpha on hold.']);
  });
});

@Component({
  standalone: true,
  imports: [NhAssistantThreadComponent],
  template: `<nh-assistant-thread
    [messages]="messages()"
    [streaming]="streaming()"
    [answerAdjustments]="on()"
    [canAdjustAnswer]="canAdjust()"
    (answerAdjustment)="sent.push($event.text)" />`
})
class ThreadHostComponent {
  readonly on = signal(true);
  readonly streaming = signal(false);
  readonly canAdjust = signal(true);
  readonly sent: string[] = [];
  readonly messages = signal<Message[]>([
    { id: 'message-1', role: 'user', createdAt: '2026-12-10T10:00:00Z', parts: [{ type: 'text', text: 'Plan the roadmap.' }] },
    { id: 'message-2', role: 'assistant', createdAt: '2026-12-10T10:00:01Z', parts: [{ type: 'text', text: 'Three milestones.' }] },
    { id: 'message-3', role: 'user', createdAt: '2026-12-10T10:00:02Z', parts: [{ type: 'text', text: 'And the dates?' }] },
    { id: 'message-4', role: 'assistant', createdAt: '2026-12-10T10:00:03Z', parts: [{ type: 'text', text: 'March, June and September.' }] }
  ]);
}

describe('NhAssistantThreadComponent answer adjustments', () => {
  let fixture: ComponentFixture<ThreadHostComponent>;

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [
        provideTranslateService({ fallbackLang: 'en' }),
        provideNhAssistant({ apiBaseUrl: '/api/assistant', getAccessToken: () => 'token' })
      ]
    });
    await firstValueFrom(TestBed.inject(TranslateService).use('en'));
    fixture = TestBed.createComponent(ThreadHostComponent);
  });

  function adjusted(): string[] {
    fixture.detectChanges();
    return Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('article'))
      .filter(article => article.querySelector('nh-assistant-answer-adjustments'))
      .map(article => article.getAttribute('data-message-id') ?? '');
  }

  it('shows the adjustments under the latest finished answer only, and nothing by default', () => {
    expect(adjusted()).toEqual(['message-4']);

    fixture.componentInstance.on.set(false);
    expect(adjusted()).withContext('off').toEqual([]);

    fixture.componentInstance.on.set(true);
    fixture.componentInstance.streaming.set(true);
    expect(adjusted()).withContext('while the answer is written').toEqual([]);

    fixture.componentInstance.streaming.set(false);
    fixture.componentInstance.messages.update(messages => [
      ...messages,
      { id: 'message-5', role: 'user', createdAt: '2026-12-10T10:00:04Z', parts: [{ type: 'text', text: 'Thanks.' }] }
    ]);
    expect(adjusted()).withContext('the last message is the person\'s').toEqual([]);
  });

  it('shows none under an answer that waits for an approval', () => {
    fixture.componentInstance.messages.update(messages => messages.map(message => message.id !== 'message-4' ? message : {
      ...message,
      parts: [...message.parts, {
        type: 'approval', approvalId: 'approval-1', proposalId: 'proposal-1', proposalHash: 'hash', toolId: 'projects.hold',
        summary: 'Put Alpha on hold', argumentsPreview: '{}', targets: [], expiresAt: '2099-01-01T00:00:00Z', status: 'pending'
      }]
    }));

    expect(adjusted()).toEqual([]);
  });

  it('disables the buttons while no message can be sent and passes the chosen adjustment on', () => {
    fixture.componentInstance.canAdjust.set(false);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    const buttons = (): HTMLButtonElement[] => Array.from(element.querySelectorAll<HTMLButtonElement>('nh-assistant-answer-adjustments .adjustments button'));
    expect(buttons().length).toBe(4);
    expect(buttons().every(button => button.disabled)).toBeTrue();

    fixture.componentInstance.canAdjust.set(true);
    fixture.detectChanges();
    buttons()[1].click();

    expect(fixture.componentInstance.sent).toEqual(['Give the last answer again, but shorter.']);
    // The buttons leave with the turn they start; the thread keeps the keyboard focus.
    expect(document.activeElement?.classList.contains('scroller')).toBeTrue();
  });
});

describe('NhAssistantPanelComponent answer adjustments', () => {
  @Component({ standalone: true, imports: [NhAssistantPanelComponent], template: '<nh-assistant-panel [answerAdjustments]="on()" />' })
  class PanelHostComponent {
    readonly on = signal(false);
  }

  it('shows nothing unless the host turns them on, sends a click as the next message and makes the second use permanent on Yes', async () => {
    const store = await configure(scenario(), 'nl');
    const fixture = TestBed.createComponent(PanelHostComponent);
    fixture.detectChanges();
    TestBed.inject(NhAssistantPanelService).open();
    await store.send('Wanneer is de lancering?');
    await until(() => store.canAdjustAnswer());
    fixture.detectChanges();
    const overlay = TestBed.inject(OverlayContainer).getContainerElement();
    expect(overlay.querySelector('nh-assistant-answer-adjustments')).withContext('off by default').toBeNull();

    fixture.componentInstance.on.set(true);
    fixture.detectChanges();
    const button = (name: string): HTMLButtonElement =>
      Array.from(overlay.querySelectorAll<HTMLButtonElement>('nh-assistant-answer-adjustments button')).find(item => item.textContent?.trim() === name)!;
    expect(Array.from(overlay.querySelectorAll('nh-assistant-answer-adjustments .adjustments button')).map(item => item.textContent?.trim()))
      .toEqual(['Eenvoudiger', 'Korter', 'Meer detail', 'Technischer']);

    for (const _ of [1, 2]) {
      button('Korter').click();
      await until(() => store.streaming() || userTexts(store).filter(text => text.includes('korter')).length === _);
      await until(() => store.canAdjustAnswer());
      fixture.detectChanges();
    }
    await until(() => store.answerAdjustmentOffer() !== null);
    fixture.detectChanges();

    expect(userTexts(store).slice(1)).toEqual(['Geef het laatste antwoord opnieuw, maar korter.', 'Geef het laatste antwoord opnieuw, maar korter.']);
    expect(overlay.querySelector('nh-assistant-answer-adjustments .question')?.textContent).toContain('Altijd zo antwoorden?');
    button('Ja').click();
    await until(() => store.answerAdjustmentOffer()?.state === 'saved');
    fixture.detectChanges();

    expect(overlay.querySelector('nh-assistant-answer-adjustments [role="status"]')?.textContent).toContain('Opgeslagen. De assistent antwoordt voortaan zo.');
    expect((await firstValueFrom(TestBed.inject(NhAssistantApiService).getPreferences())).responseLength).toBe('short');
  });
});
