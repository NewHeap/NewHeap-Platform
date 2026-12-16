import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { NH_ASSISTANT_FETCH, NhAssistantFetch } from '../nh-assistant.config';
import { provideNhAssistant } from '../provide-nh-assistant';
import { NhAssistantAdminApiService } from './nh-assistant-admin-api.service';
import { NhAssistantApiError, NhAssistantApiService } from './nh-assistant-api.service';

function jsonResponse(value: unknown, status = 200): Response {
  return new Response(JSON.stringify(value), { status, headers: { 'content-type': 'application/json' } });
}

describe('NhAssistantAdminApiService', () => {
  let fetchSpy: jasmine.Spy<NhAssistantFetch>;
  let admin: NhAssistantAdminApiService;
  let api: NhAssistantApiService;

  beforeEach(() => {
    fetchSpy = jasmine.createSpy<NhAssistantFetch>('fetch');
    TestBed.configureTestingModule({
      providers: [
        provideNhAssistant({ apiBaseUrl: '/api/assistant', getAccessToken: () => 'admin-token' }),
        { provide: NH_ASSISTANT_FETCH, useFactory: () => fetchSpy }
      ]
    });
    admin = TestBed.inject(NhAssistantAdminApiService);
    api = TestBed.inject(NhAssistantApiService);
  });

  function lastCall(): { url: string; method: string; headers: Record<string, string>; body: unknown } {
    const [url, init] = fetchSpy.calls.mostRecent().args;
    return {
      url,
      method: init.method ?? 'GET',
      headers: init.headers as Record<string, string>,
      body: typeof init.body === 'string' ? JSON.parse(init.body) : undefined
    };
  }

  it('calls every admin endpoint with the documented method and path', async () => {
    fetchSpy.and.callFake(() => Promise.resolve(jsonResponse({})));
    const agent = {
      id: 'agent-1', displayName: 'Agent', description: '', instructions: '', toolSelectors: [], mcpServerIds: [],
      requiredPolicy: null, autonomy: 'explain' as const, isEnabled: true
    };
    const server = { id: 'files', displayName: 'Files', url: 'https://mcp.example', authMode: 'none' as const, headerName: null, requiredPolicy: null, isEnabled: true };
    const calls: [() => Promise<unknown>, string, string][] = [
      [() => firstValueFrom(admin.getContext()), 'GET', 'admin/context'],
      [() => firstValueFrom(admin.updateContext({ text: 'x', expectedVersion: 3 })), 'PUT', 'admin/context'],
      [() => firstValueFrom(admin.getContextVersions()), 'GET', 'admin/context/versions'],
      [() => firstValueFrom(admin.getTools()), 'GET', 'admin/tools'],
      [() => firstValueFrom(admin.getAgents()), 'GET', 'admin/agents'],
      [() => firstValueFrom(admin.createAgent(agent)), 'POST', 'admin/agents'],
      [() => firstValueFrom(admin.updateAgent('agent 1', { ...agent, expectedVersion: 2 })), 'PUT', 'admin/agents/agent%201'],
      [() => firstValueFrom(admin.resetAgent('agent-1')), 'POST', 'admin/agents/agent-1/reset'],
      [() => firstValueFrom(admin.getAgentState('agent 1')), 'GET', 'admin/agents/agent%201/state'],
      [() => firstValueFrom(admin.getAgentCompositionStatus('agent 1')), 'GET', 'admin/agents/agent%201/compositions'],
      [() => firstValueFrom(admin.setAgentState('agent-1', { state: 'paused', reason: 'Import' })), 'POST', 'admin/agents/agent-1/state'],
      [() => firstValueFrom(admin.setSkillState('agent-1', 'deadline-risk', { state: 'stopped' })), 'POST', 'admin/agents/agent-1/skills/deadline-risk/state'],
      [() => firstValueFrom(admin.setAgentShadow('agent 1', { mode: 'shadow', reason: 'Evaluate' })), 'POST', 'admin/agents/agent%201/shadow'],
      [() => firstValueFrom(admin.setSkillShadow('agent-1', 'deadline-risk', { mode: 'code' })), 'POST', 'admin/agents/agent-1/skills/deadline-risk/shadow'],
      [() => firstValueFrom(admin.getAgentWithoutApproval('agent 1')), 'GET', 'admin/agents/agent%201/without-approval'],
      [() => firstValueFrom(admin.setAgentWithoutApproval('agent-1', 'tasks.complete', { mode: 'shadow', expectedVersion: 0 })), 'PUT', 'admin/agents/agent-1/tools/tasks.complete/without-approval'],
      [() => firstValueFrom(admin.getAgentWithoutApprovalVersions('agent-1', 'tasks.complete')), 'GET', 'admin/agents/agent-1/tools/tasks.complete/without-approval/versions'],
      [() => firstValueFrom(admin.getWithoutApprovalReport({ from: '2026-12-01', agentId: 'agent 1', toolId: 'tasks.complete', maxRuns: 50 })),
        'GET', 'admin/without-approval/report?from=2026-12-01&agentId=agent+1&toolId=tasks.complete&maxRuns=50'],
      [() => firstValueFrom(admin.getSchedule({ agentId: 'agent 1', source: 'schedule', mode: 'shadow', maxTriggers: 50 })),
        'GET', 'admin/schedule?agentId=agent+1&source=schedule&mode=shadow&maxTriggers=50'],
      [() => firstValueFrom(admin.setServiceAccount('agent-1', { actorId: 'service-2' })), 'POST', 'admin/agents/agent-1/service-account'],
      [() => firstValueFrom(admin.getRunCatalog()), 'GET', 'admin/run-catalog'],
      [() => firstValueFrom(admin.getAgentConfiguration('agent 1')), 'GET', 'admin/agents/agent%201/configuration'],
      [() => firstValueFrom(admin.saveRunSettings('agent-1', { accountability: 'service-account', serviceAccountActorId: 'service-1' })), 'PUT', 'admin/agents/agent-1/run-settings'],
      [() => firstValueFrom(admin.removeRunSettings('agent-1', { expectedVersion: 2, reason: 'Chat only' }), { defaultValue: undefined }), 'DELETE', 'admin/agents/agent-1/run-settings?expectedVersion=2&reason=Chat+only'],
      [() => firstValueFrom(admin.saveDataSkill('agent-1', 'follow-up', { description: 'Follows up.', apply: 'shadow', expectedVersion: 1 })), 'PUT', 'admin/agents/agent-1/skills/follow-up'],
      [() => firstValueFrom(admin.removeDataSkill('agent-1', 'follow-up'), { defaultValue: undefined }), 'DELETE', 'admin/agents/agent-1/skills/follow-up'],
      [() => firstValueFrom(admin.getDataSkillVersions('agent-1', 'follow-up')), 'GET', 'admin/agents/agent-1/skills/follow-up/versions'],
      [() => firstValueFrom(admin.promoteSkillCandidate('agent-1', 'follow-up', { version: 2 })), 'POST', 'admin/agents/agent-1/skills/follow-up/candidate/promote'],
      [() => firstValueFrom(admin.discardSkillCandidate('agent-1', 'follow-up', { version: 2 }), { defaultValue: undefined }), 'POST', 'admin/agents/agent-1/skills/follow-up/candidate/discard'],
      [() => firstValueFrom(admin.compareSkillCandidate('agent-1', 'follow-up', { from: '2026-10-01' })), 'GET', 'admin/agents/agent-1/skills/follow-up/candidate/comparison?from=2026-10-01'],
      [() => firstValueFrom(admin.saveDataTrigger('agent-1', 'task-done', { source: 'event', event: 'project.task-completed' })), 'PUT', 'admin/agents/agent-1/triggers/task-done'],
      [() => firstValueFrom(admin.removeDataTrigger('agent-1', 'task-done'), { defaultValue: undefined }), 'DELETE', 'admin/agents/agent-1/triggers/task-done'],
      [() => firstValueFrom(admin.setDataTriggerShadow('agent-1', 'task-done', { mode: 'live' })), 'POST', 'admin/agents/agent-1/triggers/task-done/shadow'],
      [() => firstValueFrom(admin.getDataTriggerVersions('agent-1', 'task-done')), 'GET', 'admin/agents/agent-1/triggers/task-done/versions'],
      [() => firstValueFrom(admin.promoteTriggerCandidate('agent-1', 'task-done', { version: 2 })), 'POST', 'admin/agents/agent-1/triggers/task-done/candidate/promote'],
      [() => firstValueFrom(admin.discardTriggerCandidate('agent-1', 'task-done', { version: 2 }), { defaultValue: undefined }), 'POST', 'admin/agents/agent-1/triggers/task-done/candidate/discard'],
      [() => firstValueFrom(admin.compareTriggerCandidate('agent-1', 'task-done', { from: '2026-10-01' })), 'GET', 'admin/agents/agent-1/triggers/task-done/candidate/comparison?from=2026-10-01'],
      [() => firstValueFrom(admin.setDataConsultationState('agent-1', 'project', { state: 'on', reason: 'Reviewed' })), 'POST', 'admin/agents/agent-1/consultations/project/state'],
      [() => firstValueFrom(admin.saveDataConsultation('agent-1', 'project', { description: 'Answers about projects.', routes: ['asker-decides'] })),
        'PUT', 'admin/agents/agent-1/consultations/project'],
      [() => firstValueFrom(admin.removeDataConsultation('agent-1', 'project', { expectedVersion: 3, reason: 'Not needed' }), { defaultValue: undefined }),
        'DELETE', 'admin/agents/agent-1/consultations/project?expectedVersion=3&reason=Not+needed'],
      [() => firstValueFrom(admin.deleteAgent('agent-1'), { defaultValue: undefined }), 'DELETE', 'admin/agents/agent-1'],
      [() => firstValueFrom(admin.getMcpServers()), 'GET', 'admin/mcp-servers'],
      [() => firstValueFrom(admin.createMcpServer(server)), 'POST', 'admin/mcp-servers'],
      [() => firstValueFrom(admin.updateMcpServer('files', server)), 'PUT', 'admin/mcp-servers/files'],
      [() => firstValueFrom(admin.deleteMcpServer('files'), { defaultValue: undefined }), 'DELETE', 'admin/mcp-servers/files'],
      [() => firstValueFrom(admin.testMcpServer('files')), 'POST', 'admin/mcp-servers/files/test'],
      [() => firstValueFrom(admin.syncMcpServer('files')), 'POST', 'admin/mcp-servers/files/sync'],
      [() => firstValueFrom(admin.getMcpTools('files')), 'GET', 'admin/mcp-servers/files/tools'],
      [() => firstValueFrom(admin.updateMcpTool('files', 'read/file', { isEnabled: true, effect: 'read-only', descriptionOverride: null })),
        'PUT', 'admin/mcp-servers/files/tools/read%2Ffile'],
      [() => firstValueFrom(admin.getDefaultPreferences()), 'GET', 'admin/default-preferences'],
      [() => firstValueFrom(admin.updateDefaultPreferences({ style: 'default', addressForm: 'formal', responseLength: 'short', languageLevel: 'plain', expectedVersion: 0 })),
        'PUT', 'admin/default-preferences'],
      [() => firstValueFrom(api.getPreferences()), 'GET', 'preferences'],
      [() => firstValueFrom(api.updatePreferences({ style: 'direct', addressForm: 'formal', responseLength: 'short', customInstructions: null })),
        'PUT', 'preferences']
    ];

    for (const [call, method, path] of calls) {
      await call();
      const request = lastCall();
      expect(request.method).withContext(path).toBe(method);
      expect(request.url).withContext(path).toBe(`/api/assistant/${path}`);
      expect(request.headers['Authorization']).withContext(path).toBe('Bearer admin-token');
    }
  });

  it('switches the consultation routes of an agent with only the routes it changes', async () => {
    fetchSpy.and.callFake(() => Promise.resolve(jsonResponse({ agentId: 'intake', consultationRoutes: null })));

    await firstValueFrom(admin.setConsultationRoutes('intake reviewer', { askerDecides: 'off', subjectAgentRights: 'code', reason: 'Review first' }));

    expect(lastCall().method).toBe('POST');
    expect(lastCall().url).toBe('/api/assistant/admin/agents/intake%20reviewer/consultation-routes');
    expect(lastCall().body).toEqual({ askerDecides: 'off', subjectAgentRights: 'code', reason: 'Review first' });
  });

  it('keeps the code of a refused route switch', async () => {
    fetchSpy.and.callFake(() => Promise.resolve(jsonResponse(
      { code: 'assistant-consult-route-not-allowed', messageKey: 'nh-assistant.errors.assistant-consult-route-not-allowed' }, 409)));

    const failure = await firstValueFrom(admin.setConsultationRoutes('intake', { subjectAgentRights: 'on' })).catch((error: unknown) => error);

    expect(failure).toEqual(jasmine.objectContaining({ status: 409, code: 'assistant-consult-route-not-allowed' }));
  });

  it('sends the named filters a data trigger selects in its body', async () => {
    fetchSpy.and.callFake(() => Promise.resolve(jsonResponse({ triggerId: 'status-check', filters: ['not-own-change'] })));

    const saved = await firstValueFrom(admin.saveDataTrigger('agent-1', 'status-check', {
      source: 'event', event: 'project.status-changed', filters: ['not-own-change'], expectedVersion: 2
    }));

    expect(lastCall().method).toBe('PUT');
    expect(lastCall().url).toBe('/api/assistant/admin/agents/agent-1/triggers/status-check');
    expect(lastCall().body).toEqual({ source: 'event', event: 'project.status-changed', filters: ['not-own-change'], expectedVersion: 2 });
    expect(saved.filters).toEqual(['not-own-change']);
  });

  it('reads the feedback report of an agent with the filters as query parameters', async () => {
    fetchSpy.and.callFake(() => Promise.resolve(jsonResponse({})));
    const period = { from: '2026-09-13T00:00:00.000Z', to: '2026-10-13T00:00:00.000Z' };

    await firstValueFrom(admin.getAgentFeedbackSummary('intake reviewer'));
    expect(lastCall().url).toBe('/api/assistant/admin/agents/intake%20reviewer/feedback/summary');

    await firstValueFrom(admin.getAgentFeedbackSummary('intake', { ...period, toolId: 'projects.change-status', agentVersion: 0 }));
    expect(lastCall().method).toBe('GET');
    expect(lastCall().url).toBe('/api/assistant/admin/agents/intake/feedback/summary'
      + '?from=2026-09-13T00%3A00%3A00.000Z&to=2026-10-13T00%3A00%3A00.000Z&toolId=projects.change-status&agentVersion=0');

    await firstValueFrom(admin.getAgentFeedback('intake', {
      ...period, scopeKey: 'division:1', toolId: undefined, category: 'not-now', page: 2, itemsPerPage: 50
    }));
    expect(lastCall().url).toBe('/api/assistant/admin/agents/intake/feedback'
      + '?from=2026-09-13T00%3A00%3A00.000Z&to=2026-10-13T00%3A00%3A00.000Z&scopeKey=division%3A1&category=not-now&page=2&itemsPerPage=50');
    expect(lastCall().headers['Authorization']).toBe('Bearer admin-token');
  });

  it('downloads the feedback export as JSON Lines', async () => {
    fetchSpy.and.returnValue(Promise.resolve(new Response('{"feedback":{}}\n', {
      status: 200,
      headers: { 'content-type': 'application/x-ndjson' }
    })));

    const blob = await admin.exportAgentFeedback('intake', { category: 'wrong-value', limit: 500 });

    expect(lastCall().method).toBe('GET');
    expect(lastCall().url).toBe('/api/assistant/admin/agents/intake/feedback/export?category=wrong-value&limit=500');
    expect(lastCall().headers['Accept']).toBe('application/x-ndjson');
    expect(lastCall().headers['Authorization']).toBe('Bearer admin-token');
    expect(await blob.text()).toBe('{"feedback":{}}\n');
  });

  it('rejects a refused export with a stable code instead of response text', async () => {
    let calls = 0;
    fetchSpy.and.callFake(() => ++calls === 1
      ? Promise.resolve(jsonResponse({ code: 'assistant-forbidden', messageKey: 'nh-assistant.errors.assistant-forbidden' }, 403))
      : Promise.reject(new TypeError('Failed to fetch')));

    const refused = await admin.exportAgentFeedback('intake').catch((error: unknown) => error);
    const offline = await admin.exportAgentFeedback('intake').catch((error: unknown) => error);

    expect(refused).toEqual(jasmine.any(NhAssistantApiError));
    expect((refused as NhAssistantApiError).code).toBe('assistant-forbidden');
    expect((offline as NhAssistantApiError).status).toBe(0);
    expect((offline as NhAssistantApiError).messageKey).toBe(`nh-assistant.errors.${(offline as NhAssistantApiError).code}`);
  });

  it('omits an unchanged secret and sends an empty string to clear it', async () => {
    fetchSpy.and.callFake(() => Promise.resolve(jsonResponse({})));
    const server = { id: 'files', displayName: 'Files', url: 'https://mcp.example', authMode: 'bearer' as const, headerName: null, requiredPolicy: null, isEnabled: true };

    await firstValueFrom(admin.updateMcpServer('files', server));
    expect(Object.keys(lastCall().body as object)).not.toContain('secret');

    await firstValueFrom(admin.updateMcpServer('files', { ...server, secret: '' }));
    expect((lastCall().body as { secret: string }).secret).toBe('');
  });

  it('maps an admin 409 to a version conflict', async () => {
    fetchSpy.and.returnValue(Promise.resolve(new Response(null, { status: 409 })));

    const error = await firstValueFrom(admin.updateContext({ text: 'x', expectedVersion: 1 })).catch(caught => caught as NhAssistantApiError);

    expect((error as NhAssistantApiError).code).toBe('assistant-version-conflict');
    expect((error as NhAssistantApiError).messageKey).toBe('nh-assistant.errors.assistant-version-conflict');
  });

  it('prefers a safe code from the error body and ignores unsafe text', async () => {
    fetchSpy.and.returnValues(
      Promise.resolve(jsonResponse({ code: 'assistant-mcp-unreachable' }, 502)),
      Promise.resolve(jsonResponse({ code: '<b>Stack trace at Foo.Bar()</b>' }, 400))
    );

    const first = await firstValueFrom(admin.syncMcpServer('files')).catch(caught => caught as NhAssistantApiError);
    const second = await firstValueFrom(admin.createAgent({} as never)).catch(caught => caught as NhAssistantApiError);

    expect((first as NhAssistantApiError).code).toBe('assistant-mcp-unreachable');
    expect((second as NhAssistantApiError).code).toBe('assistant-validation');
  });

  it('exports an agent package with the JSON of its download and the safe warnings of its header', async () => {
    const json = JSON.stringify({ format: 'newheap.assistant.agent-package', formatVersion: 1, package: { id: 'desks', version: 2 }, agents: [] }, null, 2);
    const warnings = [
      { agentId: 'kickoff-desk', part: 'handOff:project', code: 'hand-off-source', referencedAgentId: 'intake-desk' },
      { agentId: 'kickoff-desk', part: 'agent', code: '<script>', referencedAgentId: 'x' }
    ];
    fetchSpy.and.resolveTo(new Response(json, { status: 200, headers: { 'content-type': 'application/json', 'X-NewHeap-Package-Warnings': JSON.stringify(warnings) } }));

    const exported = await firstValueFrom(admin.exportAgentPackage(['kickoff-desk'], { version: 2, locks: { 'kickoff-desk': { agent: ['instructions'] } } }));

    expect(lastCall()).toEqual(jasmine.objectContaining({
      url: '/api/assistant/admin/agent-packages/export',
      method: 'POST',
      body: { agentIds: ['kickoff-desk'], options: { version: 2, locks: { 'kickoff-desk': { agent: ['instructions'] } } } }
    }));
    expect(exported.json).toBe(json);
    expect(exported.package.package).toEqual({ id: 'desks', version: 2 });
    expect(exported.warnings).toEqual([warnings[0]]);
  });

  it('previews, imports and unlinks agent packages with the package and its options', async () => {
    fetchSpy.and.callFake(() => Promise.resolve(jsonResponse({})));
    const agentPackage = { format: 'newheap.assistant.agent-package', formatVersion: 1, package: { id: 'desks', version: 1 }, agents: [] };
    const options = { serviceAccounts: { 'intake-desk': 'ops' }, apply: 'shadow' as const, relink: [{ agentId: 'intake-desk', part: 'skill:intake' }] };

    await firstValueFrom(admin.previewAgentPackageImport(agentPackage, options));
    expect(lastCall()).toEqual(jasmine.objectContaining({ url: '/api/assistant/admin/agent-packages/preview', method: 'POST', body: { package: agentPackage, options } }));
    await firstValueFrom(admin.importAgentPackage(agentPackage));
    expect(lastCall()).toEqual(jasmine.objectContaining({ url: '/api/assistant/admin/agent-packages/import', method: 'POST', body: { package: agentPackage, options: {} } }));
    await firstValueFrom(admin.unlinkAgentPackage('intake desk', { part: 'skill:intake', reason: 'Our wording.' }));
    expect(lastCall()).toEqual(jasmine.objectContaining({ url: '/api/assistant/admin/agents/intake%20desk/package/unlink', method: 'POST', body: { part: 'skill:intake', reason: 'Our wording.' } }));

    fetchSpy.and.resolveTo(jsonResponse({ code: 'assistant-package-locked' }, 409));
    const locked = await firstValueFrom(admin.unlinkAgentPackage('intake-desk')).catch(caught => caught as NhAssistantApiError);
    expect((locked as NhAssistantApiError).code).toBe('assistant-package-locked');
  });
});
