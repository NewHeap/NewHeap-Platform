import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateService, provideTranslateService } from '@ngx-translate/core';
import { NhAssistantMockBackend, NhAssistantMockScenario, provideNhAssistantMockApi } from '@newheap/platform-ai-chat/testing';
import { firstValueFrom } from 'rxjs';
import { NhAssistantAdminSubjectSetsComponent } from '../../../admin/src/public-api';
import { isDataSubjectSet, subjectSetOptions } from '../../../admin/src/agents/run-config/run-config-shared';
import { RunCatalog } from '../models/assistant-admin.models';
import { provideNhAssistant } from '../provide-nh-assistant';
import { settleAdmin as settle } from './nh-assistant-admin-navigation';

/**
 * AO-9 in the administration: subject sets composed over the gateway resources code declares as sources. The
 * section lists the sets with their source, filters, order and maximum, composes a new one from the fields the
 * source offers, previews what it selects now with the administrator's own rights and the count, shows the
 * server's refusals at their field or with their code, keeps the versions, keeps a set a trigger names, and
 * explains when the application declares no source. The trigger form and the work setup offer a set only to an
 * agent that works on its objects. The mock API keeps sets as the server does.
 */

/** A form flow of several requests; generous, so it only matters when the spec fails. */
const formFlowTimeout = 20_000;

function scenario(withSources = true): NhAssistantMockScenario {
  return {
    agents: [{ id: 'chat-helper', version: 1, displayNameKey: 'Chat helper', descriptionKey: 'Helps in the chat.', canMutate: false }],
    turns: [],
    admin: {
      runCatalog: { subjectSets: [{ name: 'code-projects', description: 'Projects in code.' }] },
      subjectSets: withSources
        ? {
            sources: [{
              name: 'project',
              subjectType: 'project',
              maxSubjectsPerTick: 50,
              title: 'Project',
              filterFields: [
                { key: 'status', type: 'enum', operators: ['eq', 'neq'], enumValues: ['Active', 'OnHold', 'Done'] },
                { key: 'deadline', type: 'date-time', operators: ['lte', 'gte'] }
              ],
              orderFields: ['deadline', 'name']
            }],
            sets: [{ name: 'done-projects', description: 'Projects that are done.', source: 'project', filters: [{ key: 'status', operator: 'eq', value: 'Done' }], maxSubjectsPerTick: 5 }],
            objects: {
              project: [
                { id: 'p-1', status: 'Active', deadline: '2026-12-20', name: 'Roadmap' },
                { id: 'p-2', status: 'Active', deadline: '2026-12-18', name: 'Launch' },
                { id: 'p-3', status: 'Done', deadline: '2026-12-01', name: 'Archive' }
              ]
            }
          }
        : undefined
    }
  };
}

async function configure(withSources = true, language = 'en'): Promise<void> {
  TestBed.configureTestingModule({
    providers: [
      provideTranslateService({ fallbackLang: 'en' }),
      provideNhAssistant({ apiBaseUrl: '/api/assistant', getAccessToken: () => 'token' }),
      provideNhAssistantMockApi(scenario(withSources))
    ]
  });
  await firstValueFrom(TestBed.inject(TranslateService).use(language));
}

async function render(): Promise<{ fixture: ComponentFixture<NhAssistantAdminSubjectSetsComponent>; element: HTMLElement }> {
  const fixture = TestBed.createComponent(NhAssistantAdminSubjectSetsComponent);
  await settle(fixture);
  return { fixture, element: fixture.nativeElement as HTMLElement };
}

function text(element: Element | null | undefined): string {
  return element?.textContent?.replace(/\s+/g, ' ').trim() ?? '';
}

function input(element: HTMLElement, selector: string, value: string): void {
  const field = element.querySelector<HTMLInputElement | HTMLSelectElement>(selector)!;
  field.value = value;
  field.dispatchEvent(new Event(field instanceof HTMLSelectElement ? 'change' : 'input'));
}

function click(element: HTMLElement, selector: string): void {
  element.querySelector<HTMLButtonElement>(selector)!.click();
}

async function call(method: string, path: string, body?: unknown): Promise<{ status: number; body: any }> {
  const response = await TestBed.inject(NhAssistantMockBackend).fetch(`/api/assistant/${path}`, {
    method,
    body: body === undefined ? undefined : JSON.stringify(body)
  });
  const content = await response.text();
  return { status: response.status, body: content ? JSON.parse(content) : null };
}

describe('Subject sets in the administration', () => {
  it('composes a set from the fields its source offers, previews it with the count and saves it as a version', async () => {
    await configure();
    const { fixture, element } = await render();

    expect(text(element.querySelector('[data-subject-set]'))).toContain('done-projects');
    expect(text(element.querySelector('[data-subject-set-sources]'))).toContain('project');

    click(element, '[data-subject-set-new]');
    await settle(fixture);
    input(element, '[data-subject-set-name]', 'active-projects');
    input(element, '[data-subject-set-description]', 'Active projects, the earliest deadline first.');
    click(element, '[data-subject-set-add-filter]');
    await settle(fixture);
    // The first filter field is the status, whose values the source names.
    const value = element.querySelector<HTMLSelectElement>('[data-subject-set-filter] select[id*="filter-value"]')!;
    expect(Array.from(value.options).map(option => option.value)).toEqual(['Active', 'OnHold', 'Done']);
    click(element, '[data-subject-set-add-order]');
    await settle(fixture);
    input(element, '[data-subject-set-max]', '1');
    await settle(fixture);

    click(element, '[data-subject-set-preview-run]');
    await settle(fixture);
    expect(text(element.querySelector('[data-subject-set-preview-count]'))).toBe('2 objects match; a run starts at most 1 of them.');
    expect(Array.from(element.querySelectorAll('[data-subject-set-preview-list] li')).map(text)).toEqual(['p-2 p-2']);

    click(element, '[data-subject-set-save]');
    await settle(fixture);
    expect(element.querySelector('[data-subject-set-form]')).toBeNull();
    const cards = Array.from(element.querySelectorAll('[data-subject-set]')).map(text);
    expect(cards.length).toBe(2);
    expect(cards[0]).toContain('active-projects');
    expect(cards[0]).toContain('status eq Active');
    expect(cards[0]).toContain('ordered by deadline asc');
    expect(cards[0]).toContain('at most 1 per run');

    // The run catalog offers the set to a schedule, marked as composed here.
    const catalog = (await call('GET', 'admin/run-catalog')).body as RunCatalog;
    expect(catalog.subjectSets.map(block => block.name)).toEqual(['active-projects', 'code-projects', 'done-projects']);
    expect(isDataSubjectSet(catalog, 'active-projects')).toBeTrue();
    expect(isDataSubjectSet(catalog, 'code-projects')).toBeFalse();
  }, formFlowTimeout);

  it('shows refusals at their field and with their code, and keeps the versions of a set', async () => {
    await configure();
    const { fixture, element } = await render();

    // A field the source does not offer is refused by the server with its own code.
    const refused = await call('PUT', 'admin/subject-sets/wrong', { description: 'Wrong.', source: 'project', filters: [{ key: 'budget', operator: 'gte', value: '1' }], maxSubjectsPerTick: 1 });
    expect(refused.status).toBe(400);
    expect(refused.body.code).toBe('assistant-subject-set-field-invalid');
    expect(refused.body.errors['filters[0].key']).toEqual(['not-found']);
    expect((await call('PUT', 'admin/subject-sets/code-projects', { description: 'Taken.', source: 'project', maxSubjectsPerTick: 1 })).body.code).toBe('assistant-subject-set-in-code');
    expect((await call('PUT', 'admin/subject-sets/other', { description: 'Other.', source: 'invoice', maxSubjectsPerTick: 1 })).body.code).toBe('assistant-subject-source-not-found');

    // Above the source's maximum the form says so at the field before it asks the server.
    click(element, '[data-subject-set-edit]');
    await settle(fixture);
    input(element, '[data-subject-set-max]', '51');
    click(element, '[data-subject-set-save]');
    await settle(fixture);
    expect(text(element.querySelector('[data-subject-set-max] ~ .field-error'))).toContain('Enter a whole number from 1 to 50.');

    input(element, '[data-subject-set-max]', '7');
    click(element, '[data-subject-set-save]');
    await settle(fixture);
    expect(text(element.querySelector('[data-subject-set]'))).toContain('Version 2');

    click(element, '[data-subject-set-versions-toggle]');
    await settle(fixture);
    const versions = Array.from(element.querySelectorAll('[data-subject-set-versions] li')).map(text);
    expect(versions.length).toBe(2);
    expect(versions[0]).toContain('Version 2');
    expect(versions[0]).toContain('live');
    expect(versions[1]).toContain('earlier');
    // A stale version is refused.
    expect((await call('PUT', 'admin/subject-sets/done-projects', { description: 'Stale.', source: 'project', maxSubjectsPerTick: 1, expectedVersion: 1 })).body.code).toBe('assistant-version-conflict');
  }, formFlowTimeout);

  it('removes a set after a confirmation, and keeps one a trigger names', async () => {
    await configure();
    const { fixture, element } = await render();

    click(element, '[data-subject-set-remove]');
    await settle(fixture);
    click(element, '[data-subject-set-confirm-remove]');
    await settle(fixture);
    expect(element.querySelector('[data-subject-set]')).toBeNull();
    expect(text(element.querySelector('[data-subject-sets-empty]'))).toContain('No subject sets yet.');
    expect((await call('GET', 'admin/subject-sets/done-projects/versions')).body.map((version: { status: string }) => version.status)).toEqual(['superseded']);
    expect((await call('DELETE', 'admin/subject-sets/done-projects')).body.code).toBe('assistant-subject-set-not-found');
  }, formFlowTimeout);

  it('explains in Dutch that the application declares no source', async () => {
    await configure(false, 'nl');
    const { element } = await render();

    expect(text(element.querySelector('[data-subject-sets-no-sources]'))).toContain('De applicatie declareert geen bronnen voor sets onderwerpen.');
    expect(element.querySelector<HTMLButtonElement>('[data-subject-set-new]')!.disabled).toBeTrue();
  });

  it('offers a set composed here only to an agent that works on its objects', () => {
    const catalog = {
      subjectSets: [
        { name: 'code-projects', description: 'In code.' },
        { name: 'active-projects', description: 'Composed.', subjectType: 'project', definedAsData: true },
        { name: 'open-invoices', description: 'Composed.', subjectType: 'invoice', definedAsData: true }
      ]
    } as RunCatalog;

    expect(subjectSetOptions(catalog, { worksOnSubjectTypes: ['project'], worksOnAllSubjects: false }).map(option => option.value))
      .toEqual(['code-projects', 'active-projects']);
    expect(subjectSetOptions(catalog, null).map(option => option.value)).toEqual(['code-projects', 'active-projects', 'open-invoices']);
  });
});
