import { Type } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateService, provideTranslateService } from '@ngx-translate/core';
import { NhAssistantMockAdminAgent, NhAssistantMockBackend, NhAssistantMockScenario, provideNhAssistantMockApi } from '@newheap/platform-ai-chat/testing';
import { firstValueFrom } from 'rxjs';
import { NhAssistantAdminAgentsComponent } from '../../../admin/src/public-api';
import { mockPackageAgentHashes } from '../../../testing/src/nh-assistant-mock-agent-packages';
import { mockFolderOf, mockUnzip, mockZip } from '../../../testing/src/nh-assistant-mock-package-files';
import { AgentPackage, PackageAgent } from '../models/assistant-agent-package.models';
import { chooseAdminMore, openAdminAgent } from './nh-assistant-admin-navigation';
import { provideNhAssistant } from '../provide-nh-assistant';

/**
 * Agent packages as a folder of files in the administration (AO-13): the export dialog downloads the ZIP of
 * the package's folder on request, and the import dialog takes such a ZIP, which the server reads into the
 * package, names the parts edited by hand and checks the package as one written as JSON.
 */

/** A form flow renders several times; one generous timeout covers it. */
const formFlowTimeout = 20_000;

const desks: NhAssistantMockAdminAgent[] = [
  {
    source: 'admin', id: 'intake-desk', displayName: 'Intake desk', description: 'Takes in new projects.', instructions: 'Review each intake.',
    toolSelectors: ['projects.*'], mcpServerIds: [], requiredPolicy: null, autonomy: 'propose', isEnabled: true,
    worksOnSubjectTypes: ['project'], worksOnAllSubjects: false, worksOnApplication: false,
    runConfiguration: { runSettings: { accountability: 'agent' } }
  },
  {
    source: 'admin', id: 'kickoff-desk', displayName: 'Kickoff desk', description: 'Starts projects.', instructions: 'Start the project.',
    toolSelectors: ['projects.*'], mcpServerIds: [], requiredPolicy: null, autonomy: 'propose', isEnabled: true,
    worksOnSubjectTypes: ['project'], worksOnAllSubjects: false, worksOnApplication: false,
    runConfiguration: { runSettings: { accountability: 'agent' } }
  }
];

/** The kickoff desk as a package another host wrote, with a skill. */
function kickoffPackage(): AgentPackage {
  return {
    format: 'newheap.assistant.agent-package',
    formatVersion: 1,
    package: { id: 'kickoff', version: 1 },
    agents: [{
      id: 'kickoff-desk',
      source: 'admin',
      definition: {
        displayName: 'Kickoff desk', description: 'Starts projects.', instructions: 'Start the project.', toolSelectors: ['projects.*'], autonomy: 'propose',
        worksOnSubjectTypes: ['project'], worksOnAllSubjects: false, worksOnApplication: false
      },
      runSettings: { accountability: 'agent' },
      skills: [{ id: 'kickoff', description: 'Starts a project.', instructions: 'Start it when the plan is approved.' }]
    }]
  };
}

function scenario(agents: NhAssistantMockAdminAgent[]): NhAssistantMockScenario {
  return {
    agents: [],
    turns: [],
    subjectTypes: [{ id: 'project', names: { en: 'Project' }, subjects: [] }],
    admin: {
      runCatalog: { triggerEvents: [], subjectSets: [], ruleHandlers: [], approvalPolicies: [], profiles: [] },
      agents
    }
  };
}

function flush(): Promise<void> {
  return new Promise(resolve => setTimeout(resolve));
}

async function configure(script: NhAssistantMockScenario): Promise<void> {
  TestBed.configureTestingModule({
    providers: [
      provideTranslateService({ fallbackLang: 'en' }),
      provideNhAssistant({ apiBaseUrl: '/api/assistant', getAccessToken: () => 'token' }),
      provideNhAssistantMockApi(script)
    ]
  });
  await firstValueFrom(TestBed.inject(TranslateService).use('en'));
}

async function settle(fixture: ComponentFixture<unknown>): Promise<HTMLElement> {
  for (let round = 0; round < 10; round++) {
    fixture.detectChanges();
    await flush();
  }
  fixture.detectChanges();
  return fixture.nativeElement as HTMLElement;
}

async function render<T>(component: Type<T>): Promise<{ fixture: ComponentFixture<T>; element: HTMLElement }> {
  const fixture = TestBed.createComponent(component);
  return { fixture, element: await settle(fixture) };
}

async function click(fixture: ComponentFixture<unknown>, element: Element | null): Promise<HTMLElement> {
  expect(element).withContext('the element to click').not.toBeNull();
  (element as HTMLElement).click();
  return settle(fixture);
}

function text(element: Element | null | undefined): string {
  return element?.textContent?.replace(/\s+/g, ' ').trim() ?? '';
}

function requestBodies(method: string, path: string): unknown[] {
  return TestBed.inject(NhAssistantMockBackend).requests
    .filter(item => item.method === method && item.path === path)
    .map(item => item.body);
}

/** Chooses a file in the dialog's file input, as a person does. */
async function choose(fixture: ComponentFixture<unknown>, page: HTMLElement, file: File): Promise<HTMLElement> {
  const input = page.querySelector('[data-package-file]') as HTMLInputElement;
  const transfer = new DataTransfer();
  transfer.items.add(file);
  input.files = transfer.files;
  input.dispatchEvent(new Event('change'));
  // The server reads the ZIP before the dialog shows the package.
  for (let round = 0; round < 5; round++) {
    await settle(fixture);
  }
  return fixture.nativeElement as HTMLElement;
}

describe('Agent packages as a folder of files in the administration', () => {
  afterEach(() => TestBed.resetTestingModule());

  it('downloads the package as the ZIP of its folder when the export dialog is asked for files', async () => {
    await configure(scenario(desks));
    const createObjectURL = spyOn(URL, 'createObjectURL').and.returnValue('blob:package');
    spyOn(URL, 'revokeObjectURL');
    spyOn(HTMLAnchorElement.prototype, 'click');
    const { fixture, element } = await render(NhAssistantAdminAgentsComponent);
    const agent = await openAdminAgent(fixture, element, 'kickoff-desk');
    await chooseAdminMore(fixture, agent, '[data-export-package="kickoff-desk"]');
    let page = await settle(fixture);

    // One JSON file by default; the folder of files on request.
    const json = page.querySelector('[data-export-format] [data-format="json"] input') as HTMLInputElement;
    expect(json.checked).toBeTrue();
    page = await click(fixture, page.querySelector('[data-export-format] [data-format="files"] input'));
    expect(text(page.querySelector('[data-export-format] [data-format="files"]'))).toContain('A folder of files (ZIP)');
    page = await click(fixture, page.querySelector('[data-export-download]'));

    expect(requestBodies('POST', 'admin/agent-packages/export')).toEqual([]);
    expect(requestBodies('POST', 'admin/agent-packages/export-files')).toEqual([{
      agentIds: ['kickoff-desk'],
      options: { packageId: null, version: null, description: null, locks: null }
    }]);
    const zip = createObjectURL.calls.mostRecent().args[0] as Blob;
    const files = await mockUnzip(new Uint8Array(await zip.arrayBuffer()));
    expect(Array.isArray(files) ? files.map(file => file.path) : files).toContain('agents/kickoff-desk/instructions.md');
    expect(text(page.querySelector('[data-export-done]'))).toContain('agent-package-kickoff-desk.zip');
  }, formFlowTimeout);

  it('reads the ZIP of a package folder, names the parts edited by hand and checks the package', async () => {
    await configure(scenario([]));
    const { fixture, element } = await render(NhAssistantAdminAgentsComponent);
    let page = await click(fixture, element.querySelector('[data-import-package]'));

    // The folder as a repository keeps it, with the kickoff desk's instructions edited by hand.
    const files = mockFolderOf(kickoffPackage() as never, agent => mockPackageAgentHashes(agent as unknown as PackageAgent))
      .map(file => file.path === 'agents/kickoff-desk/instructions.md' ? { ...file, content: 'Start the project once the plan is approved.\n' } : file);
    page = await choose(fixture, page, new File([mockZip(files) as BlobPart], 'kickoff.zip', { type: 'application/zip' }));

    expect(text(page.querySelector('[data-file-name]'))).toBe('Read the package folder from kickoff.zip.');
    const edited = page.querySelector('[data-edited-parts]');
    expect(text(edited)).toContain('Parts edited by hand');
    expect(text(edited?.querySelector('[data-edited-part="kickoff-desk/agent"]'))).toBe('Agent of Kickoff desk: changed');
    const pasted = JSON.parse((page.querySelector('[data-package-text]') as HTMLTextAreaElement).value) as AgentPackage;
    expect(pasted.agents[0].definition?.instructions).toBe('Start the project once the plan is approved.');

    page = await click(fixture, page.querySelector('[data-import-preview-action]'));
    expect(Array.from(page.querySelectorAll<HTMLElement>('[data-import-part]')).map(row => row.dataset['outcome'])).toEqual(['created', 'created', 'created']);
    const previewed = requestBodies('POST', 'admin/agent-packages/preview')[0] as { package: AgentPackage };
    expect(previewed.package.agents[0].definition?.instructions).toBe('Start the project once the plan is approved.');

    // A ZIP that holds no package folder is refused with the server's code.
    page = await choose(fixture, page, new File([mockZip([{ path: '../package.json', content: '{}' }]) as BlobPart], 'other.zip', { type: 'application/zip' }));
    expect(text(page.querySelector('[data-import-error]'))).toContain('holds no package folder');
    expect(page.querySelector('[data-edited-parts]')).toBeNull();
  }, formFlowTimeout);
});
