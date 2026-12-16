import { TestBed } from '@angular/core/testing';
import { TranslateService, provideTranslateService } from '@ngx-translate/core';
import { NhAssistantMockAdminAgent, NhAssistantMockBackend, NhAssistantMockScenario, NhAssistantMockSubjectSetSetup, provideNhAssistantMockApi } from '@newheap/platform-ai-chat/testing';
import { firstValueFrom } from 'rxjs';
import { mockPackageAgentHashes } from '../../../testing/src/nh-assistant-mock-agent-packages';
import { mockFolderOf } from '../../../testing/src/nh-assistant-mock-package-files';
import { AgentPackage, AgentPackagePreview, NH_ASSISTANT_PACKAGE_LOCK_FIELDS, PackageAgent } from '../models/assistant-agent-package.models';
import { SubjectSets } from '../models/assistant-subject-set.models';
import { provideNhAssistant } from '../provide-nh-assistant';

/**
 * AO-9 in agent packages of the mock API: an agent carries the subject sets as data its triggers name, as a
 * part with the set's name, source, filters, order and maximum and never the objects they list. The import
 * creates a set the host does not have before the trigger that names it, keeps one it has as the package has
 * it, refuses a set whose source the host does not declare and one the host has with another definition the
 * package did not bring, and the set's locks hold for every save and removal of it.
 */

const checks: NhAssistantMockAdminAgent = {
  source: 'admin', id: 'daily-checks', displayName: 'Daily checks', description: 'Checks active projects.', instructions: 'Check the project.',
  toolSelectors: ['projects.*'], mcpServerIds: [], requiredPolicy: null, autonomy: 'propose', isEnabled: true,
  worksOnSubjectTypes: ['project'], worksOnAllSubjects: false, worksOnApplication: false,
  runConfiguration: {
    runSettings: { accountability: 'agent' },
    triggers: [{ triggerId: 'daily', source: 'schedule', cron: '0 7 * * *', subjectSet: 'active-projects', message: 'Check the project.', shadow: false }]
  }
};

const projectSource = {
  name: 'project',
  subjectType: 'project',
  maxSubjectsPerTick: 50,
  title: 'Project',
  filterFields: [{ key: 'status', type: 'enum', operators: ['eq', 'neq'], enumValues: ['Active', 'Done'] }],
  orderFields: ['deadline', 'name']
};

const activeProjects = {
  name: 'active-projects',
  description: 'Active projects, the earliest deadline first.',
  source: 'project',
  filters: [{ key: 'status', operator: 'eq', value: 'Active' }],
  orderBy: [{ key: 'deadline', direction: 'asc' as const }],
  maxSubjectsPerTick: 10
};

function scenario(agents: NhAssistantMockAdminAgent[], subjectSets: NhAssistantMockSubjectSetSetup | undefined): NhAssistantMockScenario {
  return {
    agents: [{ id: 'chat-helper', version: 1, displayNameKey: 'Chat helper', descriptionKey: 'Helps.', canMutate: false }],
    turns: [],
    subjectTypes: [{ id: 'project', names: { en: 'Project' }, subjects: [] }],
    admin: {
      runCatalog: { triggerEvents: [], subjectSets: [], ruleHandlers: [], approvalPolicies: [], profiles: [] },
      subjectSets,
      agents
    }
  };
}

async function configure(script: NhAssistantMockScenario): Promise<void> {
  TestBed.resetTestingModule();
  TestBed.configureTestingModule({
    providers: [
      provideTranslateService({ fallbackLang: 'en' }),
      provideNhAssistant({ apiBaseUrl: '/api/assistant', getAccessToken: () => 'token' }),
      provideNhAssistantMockApi(script)
    ]
  });
  await firstValueFrom(TestBed.inject(TranslateService).use('en'));
}

async function call(method: string, path: string, body?: unknown): Promise<{ status: number; body: any }> {
  const response = await TestBed.inject(NhAssistantMockBackend).fetch(`/api/assistant/${path}`, {
    method,
    body: body === undefined ? undefined : JSON.stringify(body)
  });
  const content = await response.text();
  return { status: response.status, body: content ? JSON.parse(content) : null };
}

/** The daily checks exported from the first host, with the set's maximum locked. */
async function exportChecks(): Promise<AgentPackage> {
  await configure(scenario([checks], { sources: [projectSource], sets: [activeProjects, { name: 'done-projects', description: 'Done.', source: 'project', maxSubjectsPerTick: 5 }] }));
  const exported = await call('POST', 'admin/agent-packages/export', {
    agentIds: ['daily-checks'],
    options: { locks: { 'daily-checks': { 'subjectSet:active-projects': ['maxSubjectsPerTick'] } } }
  });
  expect(exported.status).withContext(JSON.stringify(exported.body)).toBe(200);
  return exported.body as AgentPackage;
}

function outcomes(preview: AgentPackagePreview): Record<string, string> {
  return Object.fromEntries(preview.parts.map(part => [part.part, part.code ? `${part.outcome} ${part.code}` : part.outcome]));
}

describe('Subject sets in agent packages of the mock API', () => {
  afterEach(() => TestBed.resetTestingModule());

  it('carries the sets its triggers name as parts with their hashes and locks, never the objects, and as files of their own', async () => {
    const agentPackage = await exportChecks();

    const agent = agentPackage.agents[0];
    expect(agent.subjectSets).toEqual([{
      name: 'active-projects',
      description: 'Active projects, the earliest deadline first.',
      source: 'project',
      maxSubjectsPerTick: 10,
      filters: [{ key: 'status', operator: 'eq', value: 'Active' }],
      orderBy: [{ key: 'deadline', direction: 'asc' }]
    }]);
    expect(Object.keys(agent.hashes ?? {})).toContain('subjectSet:active-projects');
    expect(agent.locks?.['subjectSet:active-projects']).toEqual(['maxSubjectsPerTick']);
    expect(NH_ASSISTANT_PACKAGE_LOCK_FIELDS.subjectSet).toEqual(['description', 'source', 'filters', 'orderBy', 'maxSubjectsPerTick']);
    // A set no trigger of the agent names stays home.
    expect(JSON.stringify(agentPackage)).not.toContain('done-projects');

    const files = mockFolderOf(agentPackage as never, item => mockPackageAgentHashes(item as unknown as PackageAgent)).map(file => file.path);
    expect(files).toContain('agents/daily-checks/subject-sets/active-projects.json');
  });

  it('creates the set before the trigger that names it and links it with its lock, which every save of the set keeps', async () => {
    const agentPackage = await exportChecks();
    await configure(scenario([], { sources: [projectSource] }));

    const preview = (await call('POST', 'admin/agent-packages/preview', { package: agentPackage })).body as AgentPackagePreview;
    expect(preview.importable).toBeTrue();
    expect(preview.parts.map(part => part.part)).toEqual(['agent', 'runSettings', 'subjectSet:active-projects', 'trigger:daily']);
    expect(outcomes(preview)).toEqual({ agent: 'created', runSettings: 'created', 'subjectSet:active-projects': 'created', 'trigger:daily': 'created' });
    expect(preview.parts.find(part => part.part === 'subjectSet:active-projects')?.lockedFields).toEqual(['maxSubjectsPerTick']);

    const imported = await call('POST', 'admin/agent-packages/import', { package: agentPackage });
    expect(imported.status).withContext(JSON.stringify(imported.body)).toBe(200);
    const set = ((await call('GET', 'admin/subject-sets')).body as SubjectSets).sets.find(item => item.name === 'active-projects')!;
    expect([set.source, set.maxSubjectsPerTick, set.usedBy]).toEqual(['project', 10, [{ agentId: 'daily-checks', triggerId: 'daily' }]]);

    // The same package again keeps the set as it is, without a new version.
    const again = (await call('POST', 'admin/agent-packages/preview', { package: agentPackage })).body as AgentPackagePreview;
    expect(outcomes(again)['subjectSet:active-projects']).toBe('unchanged');

    // The lock holds: the maximum keeps the package's value; the description may change; the set stays.
    const locked = await call('PUT', 'admin/subject-sets/active-projects', { ...activeProjects, maxSubjectsPerTick: 3, expectedVersion: set.version });
    expect([locked.status, locked.body.errors]).toEqual([400, { maxSubjectsPerTick: ['locked'] }]);
    const described = await call('PUT', 'admin/subject-sets/active-projects', { ...activeProjects, description: 'Active projects first.', expectedVersion: set.version });
    expect(described.status).withContext(JSON.stringify(described.body)).toBe(200);
    expect((await call('DELETE', 'admin/subject-sets/active-projects')).body.code).toBe('assistant-package-locked');
  });

  it('refuses a set whose source the host does not declare, and one the host has with another definition, and imports nothing', async () => {
    const agentPackage = await exportChecks();

    await configure(scenario([], undefined));
    const withoutSource = (await call('POST', 'admin/agent-packages/preview', { package: agentPackage })).body as AgentPackagePreview;
    expect(withoutSource.importable).toBeFalse();
    const refusedSet = withoutSource.parts.find(part => part.part === 'subjectSet:active-projects')!;
    expect([refusedSet.outcome, refusedSet.code, refusedSet.errors]).toEqual(['refused', 'assistant-subject-source-not-found', { source: ['not-found'] }]);
    // The trigger that names the set cannot go live without it.
    expect(withoutSource.parts.find(part => part.part === 'trigger:daily')?.outcome).toBe('refused');

    await configure(scenario([], { sources: [projectSource], sets: [{ ...activeProjects, maxSubjectsPerTick: 25 }] }));
    const conflict = (await call('POST', 'admin/agent-packages/preview', { package: agentPackage })).body as AgentPackagePreview;
    expect(conflict.importable).toBeFalse();
    expect(outcomes(conflict)['subjectSet:active-projects']).toBe('refused assistant-subject-set-conflict');
    const refused = await call('POST', 'admin/agent-packages/import', { package: agentPackage });
    expect([refused.status, refused.body.code]).toEqual([409, 'assistant-package-refused']);
    const kept = ((await call('GET', 'admin/subject-sets')).body as SubjectSets).sets.find(item => item.name === 'active-projects')!;
    expect([kept.version, kept.maxSubjectsPerTick]).toEqual([1, 25]);
  });
});
