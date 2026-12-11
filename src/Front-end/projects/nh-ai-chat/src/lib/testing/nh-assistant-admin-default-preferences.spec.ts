import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateService, provideTranslateService } from '@ngx-translate/core';
import { NhAssistantMockBackend, NhAssistantMockScenario, provideNhAssistantMockApi } from '@newheap/platform-ai-chat/testing';
import { firstValueFrom } from 'rxjs';
import { provideNhAssistant } from '../provide-nh-assistant';
import { NhAssistantAdminApiService } from '../services/nh-assistant-admin-api.service';
import { NhAssistantApiService } from '../services/nh-assistant-api.service';
import { NhAssistantAdminComponent, NhAssistantAdminDefaultPreferencesComponent } from '../../../admin/src/public-api';

function flush(): Promise<void> {
  return new Promise(resolve => setTimeout(resolve));
}

function scenario(admin: NhAssistantMockScenario['admin'] = {}): NhAssistantMockScenario {
  return {
    agents: [{ id: 'projects', version: 1, displayNameKey: 'agents.projects', descriptionKey: 'agents.projects', canMutate: true }],
    turns: [],
    admin
  };
}

async function configure(script = scenario(), language = 'en'): Promise<void> {
  TestBed.configureTestingModule({
    providers: [
      provideTranslateService({ fallbackLang: 'en' }),
      provideNhAssistant({ apiBaseUrl: '/api/assistant', getAccessToken: () => 'token' }),
      provideNhAssistantMockApi(script)
    ]
  });
  await firstValueFrom(TestBed.inject(TranslateService).use(language));
}

async function settle(fixture: ComponentFixture<unknown>): Promise<HTMLElement> {
  for (let round = 0; round < 6; round++) {
    fixture.detectChanges();
    await flush();
  }
  fixture.detectChanges();
  return fixture.nativeElement as HTMLElement;
}

function radio(element: HTMLElement, name: string, value: string): HTMLInputElement {
  return element.querySelector(`input[type="radio"][name$="-${name}"][value="${value}"]`) as HTMLInputElement;
}

function save(element: HTMLElement): HTMLButtonElement {
  return element.querySelector('button.primary') as HTMLButtonElement;
}

function bodies(): unknown[] {
  return TestBed.inject(NhAssistantMockBackend).requests
    .filter(request => request.method === 'PUT' && request.path === 'admin/default-preferences')
    .map(request => request.body);
}

describe('NhAssistantAdminDefaultPreferencesComponent', () => {
  it('shows that nothing is stored yet and saves the first defaults with expected version 0', async () => {
    await configure();
    const fixture = TestBed.createComponent(NhAssistantAdminDefaultPreferencesComponent);
    const element = await settle(fixture);

    expect(element.querySelector('h3')?.textContent).toBe('Default preferences');
    expect(element.querySelector('[data-not-configured]')?.textContent).toContain('No default preferences have been saved yet.');
    expect(element.querySelector('.meta')).toBeNull();
    expect(Array.from(element.querySelectorAll('legend')).map(legend => legend.textContent?.trim()))
      .toEqual(['Language level', 'Style', 'Form of address', 'Answer length']);
    expect(radio(element, 'level', '').checked).withContext('no default level').toBeTrue();
    expect(radio(element, 'level', '').closest('label')?.textContent).toContain('No default level');
    expect(radio(element, 'style', 'default').checked).toBeTrue();
    expect(save(element).disabled).withContext('unchanged').toBeTrue();

    radio(element, 'level', 'plain').click();
    radio(element, 'length', 'short').click();
    fixture.detectChanges();
    save(element).click();
    await settle(fixture);

    expect(bodies()).toEqual([{ style: 'default', addressForm: 'informal', responseLength: 'short', languageLevel: 'plain', expectedVersion: 0 }]);
    expect(element.querySelector('.meta')?.textContent).toContain('Version 1');
    expect(element.querySelector('[role="status"]')?.textContent).toContain('Saved.');
    expect(radio(element, 'level', 'plain').checked).toBeTrue();
    expect(save(element).disabled).toBeTrue();
    // People who chose nothing get them at once.
    const person = await firstValueFrom(TestBed.inject(NhAssistantApiService).getPreferences());
    expect(person.chosen).toBeFalse();
    expect(person.languageLevel).toBe('plain');
    expect(person.responseLength).toBe('short');
  });

  it('shows the defaults the application set in code and removes the default level again', async () => {
    await configure(scenario({ defaultPreferences: { style: 'direct', addressForm: 'formal', responseLength: 'normal', languageLevel: 'professional' } }));
    const fixture = TestBed.createComponent(NhAssistantAdminDefaultPreferencesComponent);
    const element = await settle(fixture);

    expect(element.querySelector('.meta')?.textContent).toContain('Version 1');
    expect(element.querySelector('.meta')?.textContent).toContain('Set by the application on');
    expect(radio(element, 'level', 'professional').checked).toBeTrue();
    expect(radio(element, 'style', 'direct').checked).toBeTrue();
    expect(radio(element, 'address', 'formal').checked).toBeTrue();

    radio(element, 'level', '').click();
    fixture.detectChanges();
    save(element).click();
    await settle(fixture);

    expect(bodies()).toEqual([{ style: 'direct', addressForm: 'formal', responseLength: 'normal', expectedVersion: 1 }]);
    expect(element.querySelector('.meta')?.textContent).toContain('Version 2');
    expect('languageLevel' in await firstValueFrom(TestBed.inject(NhAssistantAdminApiService).getDefaultPreferences())).toBeFalse();
  });

  it('reports a version conflict and keeps the choices when loading the latest version', async () => {
    await configure();
    const fixture = TestBed.createComponent(NhAssistantAdminDefaultPreferencesComponent);
    const element = await settle(fixture);
    await firstValueFrom(TestBed.inject(NhAssistantAdminApiService).updateDefaultPreferences({
      style: 'personal', addressForm: 'informal', responseLength: 'normal', expectedVersion: 0
    }));

    radio(element, 'level', 'technical').click();
    fixture.detectChanges();
    save(element).click();
    await settle(fixture);

    expect(element.querySelector('[role="alert"]')?.textContent).toContain('Someone saved a newer version. Your choices are kept');
    Array.from(element.querySelectorAll('button')).find(item => item.textContent?.trim() === 'Load latest version')!.click();
    await settle(fixture);

    expect(element.querySelector('[role="alert"]')).toBeNull();
    expect(radio(element, 'level', 'technical').checked).withContext('own choice kept').toBeTrue();
    expect(element.querySelector('.meta')?.textContent).toContain('Version 1');
    save(element).click();
    await settle(fixture);
    expect(element.querySelector('.meta')?.textContent).toContain('Version 2');
    expect(bodies().at(-1)).toEqual({ style: 'default', addressForm: 'informal', responseLength: 'normal', languageLevel: 'technical', expectedVersion: 1 });
  });

  it('offers a retry when loading fails, in Dutch', async () => {
    await configure(scenario({ canAdminister: false }), 'nl');
    const fixture = TestBed.createComponent(NhAssistantAdminDefaultPreferencesComponent);
    const element = await settle(fixture);

    expect(element.querySelector('h3')?.textContent).toBe('Standaardvoorkeuren');
    expect(element.querySelector('[role="alert"] button')).not.toBeNull();
    expect(element.querySelector('form')).toBeNull();
  });

  it('shows below the application context in the administration', async () => {
    await configure(scenario({ context: 'Initial context.' }));
    const fixture = TestBed.createComponent(NhAssistantAdminComponent);
    fixture.componentRef.setInput('initialTab', 'context');
    const element = await settle(fixture);
    await settle(fixture);

    const sections = Array.from(element.querySelectorAll('[role="tabpanel"] > *')).map(item => item.tagName.toLowerCase());
    expect(sections).toEqual(['nh-assistant-admin-context', 'nh-assistant-admin-default-preferences']);
    expect(element.querySelector('nh-assistant-admin-default-preferences h3')?.textContent).toBe('Default preferences');
  });
});
