import { OverlayContainer } from '@angular/cdk/overlay';
import { Component } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslateService, provideTranslateService } from '@ngx-translate/core';
import { NhAssistantMockBackend, provideNhAssistantMockApi } from '@newheap/platform-ai-chat/testing';
import { firstValueFrom, of, throwError } from 'rxjs';
import { AssistantPreferenceDefaults } from '../../models/assistant-admin.models';
import { NhAssistantConfig } from '../../nh-assistant.config';
import { provideNhAssistant } from '../../provide-nh-assistant';
import { NhAssistantApiError, NhAssistantApiService } from '../../services/nh-assistant-api.service';
import { NhAssistantPanelService } from '../../services/nh-assistant-panel.service';
import { NhAssistantStore } from '../../services/nh-assistant.store';
import { NhAssistantPanelComponent } from '../panel/nh-assistant-panel.component';
import { NhAssistantPreferencesComponent } from './nh-assistant-preferences.component';

function flush(): Promise<void> {
  return new Promise(resolve => setTimeout(resolve));
}

async function configure(
  config: Partial<NhAssistantConfig> = {},
  canAdminister = true,
  personalServer = false,
  defaultPreferences?: AssistantPreferenceDefaults
): Promise<void> {
  TestBed.configureTestingModule({
    providers: [
      provideRouter([]),
      provideTranslateService({ fallbackLang: 'en' }),
      provideNhAssistant({ apiBaseUrl: '/api/assistant', getAccessToken: () => 'token', ...config }),
      provideNhAssistantMockApi({
        agents: [{ id: 'projects', version: 1, displayNameKey: 'agents.projects', descriptionKey: 'agents.projects', canMutate: true }],
        turns: [],
        // With application defaults the caller chose nothing yet, so the form shows them.
        ...(defaultPreferences
          ? {}
          : { preferences: { style: 'personal', addressForm: 'formal', responseLength: 'long', customInstructions: 'Use bullet points.' } }),
        admin: defaultPreferences
          ? { canAdminister, defaultPreferences }
          : personalServer
          ? {
            canAdminister,
            forwardUserTokenHosts: ['planning.example.com'],
            agents: [{
              source: 'code', id: 'projects', displayName: 'Projects', description: '', instructions: '', toolSelectors: [],
              mcpServerIds: ['planning'], requiredPolicy: null, autonomy: 'execute'
            }],
            mcpServers: [{
              id: 'planning', displayName: 'Planning', url: 'https://planning.example.com/mcp', authMode: 'forward-user-token',
              headerName: null, requiredPolicy: null, isEnabled: true, headlessUse: 'personal'
            }]
          }
          : { canAdminister }
      })
    ]
  });
  await firstValueFrom(TestBed.inject(TranslateService).use('en'));
}

describe('NhAssistantPreferencesComponent', () => {
  let fixture: ComponentFixture<NhAssistantPreferencesComponent>;

  async function render(): Promise<HTMLElement> {
    fixture = TestBed.createComponent(NhAssistantPreferencesComponent);
    fixture.detectChanges();
    for (let attempt = 0; attempt < 20 && fixture.componentInstance.loading(); attempt++) {
      await flush();
    }
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  function radio(element: HTMLElement, name: string, value: string): HTMLInputElement {
    return element.querySelector(`input[type="radio"][name$="-${name}"][value="${value}"]`) as HTMLInputElement;
  }

  it('shows the stored preferences in labelled groups', async () => {
    await configure();
    const element = await render();

    expect(radio(element, 'style', 'personal').checked).toBeTrue();
    expect(radio(element, 'address', 'formal').checked).toBeTrue();
    expect(radio(element, 'length', 'long').checked).toBeTrue();
    expect((element.querySelector('textarea') as HTMLTextAreaElement).value).toBe('Use bullet points.');
    expect(Array.from(element.querySelectorAll('legend')).map(legend => legend.textContent?.trim()))
      .toEqual(['Style', 'Language level', 'Form of address', 'Answer length']);
    expect((element.querySelector('button.primary') as HTMLButtonElement).disabled).withContext('unchanged').toBeTrue();
  });

  it('offers the language levels by description and example, with none selected until one is chosen', async () => {
    await configure();
    const element = await render();

    const levels = Array.from(element.querySelectorAll<HTMLInputElement>('input[type="radio"][name$="-level"]'));
    expect(levels.map(level => level.value)).toEqual(['plain', 'professional', 'technical']);
    expect(levels.some(level => level.checked)).withContext('nothing preselected').toBeFalse();
    const plain = radio(element, 'level', 'plain').closest('label') as HTMLElement;
    expect(plain.querySelector('strong')?.textContent).toBe('Plain');
    expect(plain.textContent).toContain('Everyday words, without jargon or codes.');
    expect(plain.querySelector('.example')?.textContent).toContain('the delivery date is missing');
    expect(radio(element, 'level', 'technical').closest('label')?.querySelector('.example')?.textContent).toContain('delivery-date-required');
    const group = levels[0].closest('fieldset') as HTMLElement;
    expect(element.querySelector(`#${group.getAttribute('aria-describedby')}`)?.textContent).toContain('Choose by example');
    expect((element.querySelector('button.primary') as HTMLButtonElement).disabled).withContext('unchanged').toBeTrue();

    radio(element, 'level', 'plain').click();
    fixture.detectChanges();
    (element.querySelector('button.primary') as HTMLButtonElement).click();
    for (let attempt = 0; attempt < 20 && fixture.componentInstance.saving(); attempt++) {
      await flush();
    }
    fixture.detectChanges();

    const request = TestBed.inject(NhAssistantMockBackend).requests.find(item => item.method === 'PUT');
    expect(request?.body).toEqual({
      style: 'personal', addressForm: 'formal', responseLength: 'long', customInstructions: 'Use bullet points.', languageLevel: 'plain'
    });
    expect(radio(element, 'level', 'plain').checked).toBeTrue();
    expect(fixture.componentInstance.languageLevel()).toBe('plain');
  });

  it('shows the application defaults until the person chooses, marks them, and does not pin the default level', async () => {
    await configure({}, true, false, { style: 'direct', addressForm: 'formal', responseLength: 'short', languageLevel: 'plain' });
    const element = await render();

    expect(radio(element, 'style', 'direct').checked).toBeTrue();
    expect(radio(element, 'address', 'formal').checked).toBeTrue();
    expect(radio(element, 'length', 'short').checked).toBeTrue();
    expect(radio(element, 'level', 'plain').checked).toBeTrue();
    expect(Array.from(element.querySelectorAll('.default-tag')).map(tag => tag.closest('label')?.querySelector('input')?.value))
      .toEqual(['direct', 'plain', 'formal', 'short']);
    expect(element.querySelector('.default-tag')?.textContent).toBe('Application default');
    expect(element.querySelector('[data-application-defaults]')?.textContent).toContain('Until you save preferences of your own');

    // Saving another preference keeps following the application's level.
    radio(element, 'length', 'long').click();
    fixture.detectChanges();
    (element.querySelector('button.primary') as HTMLButtonElement).click();
    for (let attempt = 0; attempt < 20 && fixture.componentInstance.saving(); attempt++) {
      await flush();
    }
    fixture.detectChanges();
    const backend = TestBed.inject(NhAssistantMockBackend);
    expect(backend.requests.filter(item => item.method === 'PUT').at(-1)?.body)
      .toEqual({ style: 'direct', addressForm: 'formal', responseLength: 'long', customInstructions: null });
    expect(radio(element, 'level', 'plain').checked).withContext('still the default level').toBeTrue();
    expect((element.querySelector('button.primary') as HTMLButtonElement).disabled).toBeTrue();

    // Picking the level, also the one the default shows, makes it the person's own.
    radio(element, 'level', 'plain').dispatchEvent(new Event('change'));
    fixture.detectChanges();
    expect((element.querySelector('button.primary') as HTMLButtonElement).disabled).toBeFalse();
    (element.querySelector('button.primary') as HTMLButtonElement).click();
    for (let attempt = 0; attempt < 20 && fixture.componentInstance.saving(); attempt++) {
      await flush();
    }
    fixture.detectChanges();
    expect(backend.requests.filter(item => item.method === 'PUT').at(-1)?.body)
      .toEqual({ style: 'direct', addressForm: 'formal', responseLength: 'long', customInstructions: null, languageLevel: 'plain' });
  });

  it('shows no application default without one', async () => {
    await configure();
    const element = await render();

    expect(element.querySelector('.default-tag')).toBeNull();
    expect(element.querySelector('[data-application-defaults]')).toBeNull();
  });

  it('shows the stored language level in Dutch', async () => {
    await configure();
    spyOn(TestBed.inject(NhAssistantApiService), 'getPreferences').and.returnValue(
      of({ style: 'default', addressForm: 'informal', responseLength: 'normal', customInstructions: null, languageLevel: 'professional' }));
    await firstValueFrom(TestBed.inject(TranslateService).use('nl'));
    const element = await render();

    expect(radio(element, 'level', 'professional').checked).toBeTrue();
    expect(Array.from(element.querySelectorAll('input[name$="-level"]')).map(input => input.closest('label')?.querySelector('strong')?.textContent))
      .toEqual(['Eenvoudig', 'Vaktaal', 'Technisch']);
    expect(element.textContent).toContain('Taalniveau');
  });

  it('saves the chosen values, trims the instructions and confirms', async () => {
    await configure();
    const element = await render();
    const saved: unknown[] = [];
    fixture.componentInstance.saved.subscribe(value => saved.push(value));

    radio(element, 'style', 'direct').click();
    radio(element, 'address', 'informal').click();
    const textarea = element.querySelector('textarea') as HTMLTextAreaElement;
    textarea.value = '  Answer in English.  ';
    textarea.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    (element.querySelector('button.primary') as HTMLButtonElement).click();
    for (let attempt = 0; attempt < 20 && fixture.componentInstance.saving(); attempt++) {
      await flush();
    }
    fixture.detectChanges();

    const request = TestBed.inject(NhAssistantMockBackend).requests.find(item => item.method === 'PUT');
    expect(request?.path).toBe('preferences');
    expect(request?.body).toEqual({ style: 'direct', addressForm: 'informal', responseLength: 'long', customInstructions: 'Answer in English.' });
    expect(saved.length).toBe(1);
    expect(element.querySelector('[role="status"]')?.textContent).toContain('Your preferences are saved.');
  });

  it('blocks instructions above 1,000 characters with a counter and message', async () => {
    await configure();
    const element = await render();

    const textarea = element.querySelector('textarea') as HTMLTextAreaElement;
    textarea.value = 'x'.repeat(1001);
    textarea.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    expect(element.textContent).toContain('Your instructions are too long.');
    expect(element.textContent).toContain('1001 of 1000 characters');
    expect(textarea.getAttribute('aria-invalid')).toBe('true');
    expect((element.querySelector('button.primary') as HTMLButtonElement).disabled).toBeTrue();
  });

  it('shows a translated error when saving fails', async () => {
    await configure();
    const api = TestBed.inject(NhAssistantApiService);
    spyOn(api, 'updatePreferences').and.returnValue(throwError(() =>
      new NhAssistantApiError(400, 'assistant-validation', 'nh-assistant.errors.assistant-validation')));
    const element = await render();

    radio(element, 'style', 'direct').click();
    fixture.detectChanges();
    (element.querySelector('button.primary') as HTMLButtonElement).click();
    fixture.detectChanges();

    expect(element.querySelector('[role="alert"]')?.textContent).toContain('Some values are not valid.');
    expect((element.querySelector('button.primary') as HTMLButtonElement).disabled).toBeFalse();
  });

  it('offers a retry when loading fails', async () => {
    await configure();
    const api = TestBed.inject(NhAssistantApiService);
    const load = spyOn(api, 'getPreferences').and.returnValues(
      throwError(() => new NhAssistantApiError(0, 'assistant-network', 'nh-assistant.errors.assistant-network')),
      of({ style: 'default', addressForm: 'informal', responseLength: 'normal', customInstructions: null })
    );
    const element = await render();

    expect(element.textContent).toContain('Your preferences could not be loaded.');
    (element.querySelector('.state button') as HTMLButtonElement).click();
    fixture.detectChanges();

    expect(load).toHaveBeenCalledTimes(2);
    expect(radio(element, 'style', 'default').checked).toBeTrue();
  });

  it('shows no background use section without a server that asks for consent', async () => {
    await configure();
    const element = await render();
    const backend = TestBed.inject(NhAssistantMockBackend);
    for (let attempt = 0; attempt < 10 && !backend.requests.some(request => request.path === 'mcp-connections'); attempt++) {
      await flush();
      fixture.detectChanges();
    }

    expect(element.querySelector('nh-assistant-mcp-connections fieldset')).toBeNull();
    expect(backend.requests.some(request => request.path === 'mcp-connections')).toBeTrue();
  });

  it('allows and withdraws background use of a server with the user\'s own account', async () => {
    await configure({}, true, true);
    const element = await render();
    for (let attempt = 0; attempt < 10 && !element.querySelector('nh-assistant-mcp-connections fieldset'); attempt++) {
      await flush();
      fixture.detectChanges();
    }

    const section = element.querySelector('nh-assistant-mcp-connections fieldset') as HTMLElement;
    expect(section.querySelector('legend')?.textContent?.trim()).toBe('Background use with your account');
    expect(section.textContent).toContain('planning.example.com');
    expect(section.textContent).toContain('Not allowed');
    const toggle = section.querySelector('input[type="checkbox"]') as HTMLInputElement;
    expect(toggle.checked).toBeFalse();
    expect(toggle.closest('label')?.textContent).toContain('Allow Planning in background runs');

    toggle.click();
    for (let attempt = 0; attempt < 10 && !section.textContent?.includes('Allowed since'); attempt++) {
      await flush();
      fixture.detectChanges();
    }
    expect(section.textContent).toContain('Allowed since');

    (section.querySelector('input[type="checkbox"]') as HTMLInputElement).click();
    for (let attempt = 0; attempt < 10 && !section.textContent?.includes('Not allowed'); attempt++) {
      await flush();
      fixture.detectChanges();
    }

    const bodies = TestBed.inject(NhAssistantMockBackend).requests
      .filter(request => request.method === 'PUT' && request.path === 'mcp-connections/planning')
      .map(request => request.body);
    expect(bodies).toEqual([{ allowBackgroundUse: true }, { allowBackgroundUse: false }]);
    expect(section.textContent).toContain('Not allowed');
  });
});

describe('NhAssistantPanelComponent preferences and admin link', () => {
  @Component({ standalone: true, imports: [NhAssistantPanelComponent], template: '<nh-assistant-panel />' })
  class HostComponent {}

  let fixture: ComponentFixture<HostComponent>;

  async function open(): Promise<HTMLElement> {
    fixture = TestBed.createComponent(HostComponent);
    fixture.detectChanges();
    TestBed.inject(NhAssistantPanelService).open();
    await TestBed.inject(NhAssistantStore).initialize();
    await flush();
    fixture.detectChanges();
    return TestBed.inject(OverlayContainer).getContainerElement();
  }

  it('opens the preferences from the header', async () => {
    await configure();
    const overlay = await open();

    const button = overlay.querySelector('button[aria-label="Your assistant preferences"]') as HTMLButtonElement;
    button.click();
    fixture.detectChanges();
    await flush();
    fixture.detectChanges();

    expect(button.getAttribute('aria-expanded')).toBe('true');
    expect(overlay.querySelector('nh-assistant-preferences')?.textContent).toContain('Your preferences');
  });

  it('links to the admin route only with canAdminister and a configured route', async () => {
    await configure({ adminRoute: '/admin/assistant' });
    const overlay = await open();

    const link = overlay.querySelector('a[aria-label="Assistant administration"]');
    expect(link?.getAttribute('href')).toBe('/admin/assistant');
  });

  it('hides the admin link for users who cannot administer', async () => {
    await configure({ adminRoute: '/admin/assistant' }, false);
    const overlay = await open();

    expect(overlay.querySelector('a[aria-label="Assistant administration"]')).toBeNull();
  });

  it('hides the admin link without a configured route', async () => {
    await configure();
    const overlay = await open();

    expect(overlay.querySelector('a[aria-label="Assistant administration"]')).toBeNull();
  });
});
