import { TestBed } from '@angular/core/testing';
import { TranslateService, provideTranslateService } from '@ngx-translate/core';
import { NhAssistantMockAdminAgent, NhAssistantMockBackend, NhAssistantMockScenario, provideNhAssistantMockApi } from '@newheap/platform-ai-chat/testing';
import { firstValueFrom } from 'rxjs';
import { mockUnzip, mockZip, NhAssistantMockPackageFile } from '../../../testing/src/nh-assistant-mock-package-files';
import { NH_ASSISTANT_AGENT_PACKAGE_MAX_ZIP_BYTES } from '../models/assistant-agent-package.models';
import { provideNhAssistant } from '../provide-nh-assistant';
import { NhAssistantAdminApiService } from '../services/nh-assistant-admin-api.service';
import { NhAssistantApiError } from '../services/nh-assistant-transport';

/**
 * Agent packages as a folder of files (AO-13) in the mock API, with the rules of the server: the export as
 * the ZIP of the folder with the export's references, and the read of such a ZIP into the package that the
 * preview and the import take, with the parts edited by hand; a path outside the folder, a ZIP above its
 * bounds and another content type are refused.
 */

/** The typed result of the intake skill (AO-11), which travels as a file of its own. */
const resultSchema = '{\n  "type": "object",\n  "properties": { "ready": { "type": "boolean" } }\n}';

const desks: NhAssistantMockAdminAgent[] = [
  {
    source: 'admin', id: 'intake-desk', displayName: 'Intake desk', description: 'Takes in new projects.', instructions: 'Review each intake.',
    toolSelectors: ['projects.*'], mcpServerIds: [], requiredPolicy: null, autonomy: 'propose', isEnabled: true,
    worksOnSubjectTypes: ['project'], worksOnAllSubjects: false, worksOnApplication: false,
    metadata: { 'cost-center': { code: 'CC-1' } },
    runConfiguration: {
      runSettings: { accountability: 'agent' },
      skills: [{ skillId: 'intake', description: 'Reviews an intake.', instructions: 'Check the intake.', resultSchema, shadow: false }],
      triggers: [{ triggerId: 'intake-created', source: 'event', event: 'project.created', skill: 'intake', shadow: false }]
    }
  },
  {
    source: 'admin', id: 'kickoff-desk', displayName: 'Kickoff desk', description: 'Starts projects.', instructions: 'Start the project.',
    toolSelectors: ['projects.*'], mcpServerIds: [], requiredPolicy: null, autonomy: 'propose', isEnabled: true,
    worksOnSubjectTypes: ['project'], worksOnAllSubjects: false, worksOnApplication: false,
    runConfiguration: { runSettings: { accountability: 'agent' } }
  }
];

function scenario(): NhAssistantMockScenario {
  return {
    agents: [],
    turns: [],
    subjectTypes: [{ id: 'project', names: { en: 'Project' }, subjects: [] }],
    admin: {
      agentMetadata: [{ name: 'cost-center', editable: true, fields: ['code'] }],
      runCatalog: {
        triggerEvents: [{ name: 'project.created', description: 'A project was created.', subjectType: 'project' }],
        subjectSets: [],
        ruleHandlers: [],
        approvalPolicies: [],
        profiles: []
      },
      agents: desks
    }
  };
}

async function configure(): Promise<NhAssistantAdminApiService> {
  TestBed.configureTestingModule({
    providers: [
      provideTranslateService({ fallbackLang: 'en' }),
      provideNhAssistant({ apiBaseUrl: '/api/assistant', getAccessToken: () => 'token' }),
      provideNhAssistantMockApi(scenario())
    ]
  });
  await firstValueFrom(TestBed.inject(TranslateService).use('en'));
  return TestBed.inject(NhAssistantAdminApiService);
}

async function filesOf(zip: Blob): Promise<NhAssistantMockPackageFile[]> {
  const files = await mockUnzip(new Uint8Array(await zip.arrayBuffer()));
  if (!Array.isArray(files)) {
    throw new Error(`The ZIP could not be read: ${files.code}.`);
  }
  return files;
}

function zipOf(files: readonly NhAssistantMockPackageFile[]): Blob {
  return new Blob([mockZip(files) as BlobPart], { type: 'application/zip' });
}

async function refusal(request: Promise<unknown>): Promise<{ status: number; code: string }> {
  try {
    await request;
  } catch (error) {
    const failure = error as NhAssistantApiError;
    return { status: failure.status, code: failure.code };
  }
  throw new Error('The request was not refused.');
}

describe('Agent packages as a folder of files in the mock API', () => {
  afterEach(() => TestBed.resetTestingModule());

  it('exports the ZIP of the folder and reads it back into the package the JSON export gives', async () => {
    const admin = await configure();

    const exported = await firstValueFrom(admin.exportAgentPackageFiles(['intake-desk', 'kickoff-desk']));

    expect(exported.fileName).toBe('agent-package-intake-desk.zip');
    expect(exported.warnings).toEqual([]);
    expect(exported.zip.type).toBe('application/zip');
    const files = await filesOf(exported.zip);
    const byPath = new Map(files.map(file => [file.path, file.content]));
    expect([...byPath.keys()]).toEqual([
      'agents/intake-desk/agent.json',
      'agents/intake-desk/instructions.md',
      'agents/intake-desk/metadata/cost-center.json',
      'agents/intake-desk/run-settings.json',
      'agents/intake-desk/skills/intake/instructions.md',
      'agents/intake-desk/skills/intake/result-schema.json',
      'agents/intake-desk/skills/intake/skill.json',
      'agents/intake-desk/triggers/intake-created.json',
      'agents/kickoff-desk/agent.json',
      'agents/kickoff-desk/instructions.md',
      'agents/kickoff-desk/run-settings.json',
      'package.json'
    ]);
    expect(byPath.get('agents/intake-desk/instructions.md')).toBe('Review each intake.\n');
    expect(byPath.get('agents/intake-desk/skills/intake/result-schema.json')).toBe(`${resultSchema}\n`);
    const manifest = JSON.parse(byPath.get('package.json')!) as { layout: string; agents: { definition: unknown; hashes: Record<string, string> }[] };
    expect(manifest.layout).toBe('newheap.assistant.agent-package-files');
    expect(manifest.agents[0].definition).toEqual({ $file: 'agents/intake-desk/agent.json' });
    expect(Object.keys(manifest.agents[0].hashes).sort()).toEqual(['agent', 'metadata:cost-center', 'runSettings', 'skill:intake', 'trigger:intake-created']);

    const read = await firstValueFrom(admin.readAgentPackageFiles(exported.zip));
    const json = await firstValueFrom(admin.exportAgentPackage(['intake-desk', 'kickoff-desk']));
    expect(read.editedParts).toEqual([]);
    expect(read.package).toEqual(json.package);
    // The read package goes into the existing preview, which changes nothing.
    const preview = await firstValueFrom(admin.previewAgentPackageImport(read.package, { relink: [{ agentId: 'intake-desk', part: null }, { agentId: 'kickoff-desk', part: null }] }));
    expect(preview.importable).toBeTrue();
  });

  it('names a part edited by hand and refuses a path outside the folder, a ZIP above its bounds and another content type', async () => {
    const admin = await configure();
    const files = await filesOf((await firstValueFrom(admin.exportAgentPackageFiles(['intake-desk']))).zip);

    const edited = files.map(file => file.path === 'agents/intake-desk/skills/intake/instructions.md'
      ? { ...file, content: 'Check the intake and its budget.\n' }
      : file);
    const read = await firstValueFrom(admin.readAgentPackageFiles(zipOf(edited)));
    expect(read.editedParts).toEqual([{ agentId: 'intake-desk', part: 'skill:intake', change: 'changed' }]);
    expect(read.package.agents[0].skills?.[0].instructions).toBe('Check the intake and its budget.');

    expect(await refusal(firstValueFrom(admin.readAgentPackageFiles(zipOf([...files, { path: '../outside.json', content: '{}' }])))))
      .toEqual({ status: 400, code: 'assistant-package-files-invalid' });
    expect(await refusal(firstValueFrom(admin.readAgentPackageFiles(zipOf(files.filter(file => !file.path.endsWith('instructions.md')))))))
      .toEqual({ status: 400, code: 'assistant-package-files-invalid' });
    expect(await refusal(firstValueFrom(admin.readAgentPackageFiles(new Blob([new Uint8Array(NH_ASSISTANT_AGENT_PACKAGE_MAX_ZIP_BYTES + 1)], { type: 'application/zip' })))))
      .toEqual({ status: 413, code: 'assistant-package-too-large' });
    const plain = await TestBed.inject(NhAssistantMockBackend).fetch('/api/assistant/admin/agent-packages/read-files', {
      method: 'POST',
      headers: { 'Content-Type': 'text/plain' },
      body: zipOf(files)
    });
    expect(plain.status).toBe(400);
    expect((await plain.json() as { code: string }).code).toBe('assistant-package-files-invalid');
  });
});
