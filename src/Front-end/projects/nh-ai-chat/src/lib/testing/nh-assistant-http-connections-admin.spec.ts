import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateService, provideTranslateService } from '@ngx-translate/core';
import { NhAssistantMockBackend, NhAssistantMockScenario, provideNhAssistantMockApi } from '@newheap/platform-ai-chat/testing';
import { HttpConnectionSettings } from '@newheap/platform-ai-chat';
import { firstValueFrom } from 'rxjs';
import { NhAssistantAdminHttpConnectionsComponent } from '../../../admin/src/public-api';
import { provideNhAssistant } from '../provide-nh-assistant';
import { settleAdmin as settle } from './nh-assistant-admin-navigation';

/**
 * AO-8 in the administration: the HTTP connections next to the MCP servers. The section lists the connections
 * with their address, authentication and last test, tests one with the harmless request of the server, creates
 * and edits them with a write-only secret that the page never shows, shows the server's refusals at their field
 * or with their code, removes one after a confirmation, and stays out entirely on a server without HTTP
 * connections. AO-15: within the code's ceiling an administrator gives a connection a send tool of its own and may
 * let its requests be decided together; outside it the editor shows neither and keeps what is stored. AO-17: the
 * editor says whether hosts in a private network are refused and which the code still allows, and a test the server
 * refused for a private network shows its code. AO-24: a host source of the application allows hosts next to the
 * configured list, and the editor says so. The mock API keeps connections as the server does.
 */

/** A form flow of several requests; generous, so it only matters when the spec fails. */
const formFlowTimeout = 20_000;

const secret = 'SECRET-ORDERS-TOKEN-4711';

function scenario(withConnections = true, settings: Partial<HttpConnectionSettings> = {}, sourceHosts?: string[]): NhAssistantMockScenario {
  return {
    agents: [{ id: 'chat-helper', version: 1, displayNameKey: 'Chat helper', descriptionKey: 'Helps in the chat.', canMutate: false }],
    turns: [],
    admin: {
      mcpServers: [{ id: 'planning', displayName: 'Planning', url: 'https://planning.example.org/mcp', authMode: 'none', headerName: null, secret: null, requiredPolicy: null, isEnabled: true }],
      httpConnections: withConnections
        ? {
            settings: { allowedHosts: ['api.example.org', '*.partner.example.org'], ...settings },
            connections: [{ id: 'orders', displayName: 'Order desk', url: 'https://api.example.org/v1', authMode: 'bearer', hasSecret: true }],
            testOutcomes: { refused: { ok: false, code: 'assistant-http-error-status', status: 401 } },
            sourceHosts
          }
        : undefined
    }
  };
}

async function configure(withConnections = true, language = 'en', settings: Partial<HttpConnectionSettings> = {}, sourceHosts?: string[]): Promise<void> {
  TestBed.configureTestingModule({
    providers: [
      provideTranslateService({ fallbackLang: 'en' }),
      provideNhAssistant({ apiBaseUrl: '/api/assistant', getAccessToken: () => 'token' }),
      provideNhAssistantMockApi(scenario(withConnections, settings, sourceHosts))
    ]
  });
  await firstValueFrom(TestBed.inject(TranslateService).use(language));
}

async function render(): Promise<{ fixture: ComponentFixture<NhAssistantAdminHttpConnectionsComponent>; element: HTMLElement }> {
  const fixture = TestBed.createComponent(NhAssistantAdminHttpConnectionsComponent);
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

function check(element: HTMLElement, selector: string, checked: boolean): void {
  const box = element.querySelector<HTMLInputElement>(selector)!;
  box.checked = checked;
  box.dispatchEvent(new Event('change'));
}

async function call(method: string, path: string, body?: unknown): Promise<{ status: number; body: any }> {
  const response = await TestBed.inject(NhAssistantMockBackend).fetch(`/api/assistant/${path}`, {
    method,
    body: body === undefined ? undefined : JSON.stringify(body)
  });
  const content = await response.text();
  return { status: response.status, body: content ? JSON.parse(content) : null };
}

describe('HTTP connections in the administration', () => {
  it('lists the connections, tests one and removes one after a confirmation', async () => {
    await configure();
    const { fixture, element } = await render();

    const card = element.querySelector('[data-http-connection]');
    expect(text(card)).toContain('Order desk');
    expect(text(card)).toContain('https://api.example.org/v1');
    expect(text(card)).toContain('Bearer token');
    expect(text(card)).toContain('Secret stored');
    expect(text(card)).toContain('Not tested yet');

    click(element, '[data-http-test]');
    await settle(fixture);
    expect(text(element.querySelector('[data-http-test-ok]'))).toContain('The server answered (status 200).');
    expect(text(card)).toContain('Tested');

    click(element, '[data-http-delete]');
    await settle(fixture);
    click(element, '[data-http-confirm-delete]');
    await settle(fixture);
    expect(element.querySelector('[data-http-connection]')).toBeNull();
    expect(text(element.querySelector('[data-http-empty]'))).toBe('No HTTP connections yet.');
    expect((await call('GET', 'admin/http-connections')).body).toEqual([]);
  });

  it('creates a connection with a write-only secret and shows the refusal of a host outside the list', async () => {
    await configure();
    const { fixture, element } = await render();

    click(element, '[data-http-new]');
    await settle(fixture);
    input(element, '[data-http-id]', 'billing');
    input(element, '[data-http-name]', 'Billing');
    input(element, '[data-http-url]', 'https://billing.example.com/api');
    input(element, '[data-http-mode]', 'api-key');
    // The secret field shows for a mode that sends one.
    await settle(fixture);
    input(element, '[data-http-secret]', secret);
    await settle(fixture);
    click(element, '[data-http-save]');
    await settle(fixture);

    // The host is not on the list the configuration allows.
    expect(text(element.querySelector('[data-http-error]'))).toContain('This address is not allowed.');
    expect(element.querySelector('[data-http-editor]')).not.toBeNull();

    input(element, '[data-http-url]', 'https://billing.partner.example.org/api');
    await settle(fixture);
    click(element, '[data-http-save]');
    await settle(fixture);

    expect(element.querySelector('[data-http-editor]')).toBeNull();
    const cards = Array.from(element.querySelectorAll('[data-http-connection]')).map(text);
    expect(cards.length).toBe(2);
    expect(cards[0]).toContain('Billing');
    expect(cards[0]).toContain('API key');
    expect(cards[0]).toContain('Secret stored');
    // The secret is never shown again, nor returned.
    expect(element.innerHTML).not.toContain(secret);
    const listed = await call('GET', 'admin/http-connections');
    expect(JSON.stringify(listed.body)).not.toContain(secret);
    expect(listed.body[0]).toEqual(jasmine.objectContaining({ id: 'billing', headerName: 'X-Api-Key', hasSecret: true }));

    // Editing keeps the stored secret when the field stays empty.
    click(element, '[data-http-edit]');
    await settle(fixture);
    expect(element.querySelector<HTMLInputElement>('[data-http-secret]')!.value).toBe('');
    expect(element.querySelector<HTMLInputElement>('[data-http-id]')!.disabled).toBeTrue();
    input(element, '[data-http-name]', 'Billing desk');
    await settle(fixture);
    click(element, '[data-http-save]');
    await settle(fixture);
    const edited = (await call('GET', 'admin/http-connections')).body[0];
    expect([edited.displayName, edited.hasSecret]).toEqual(['Billing desk', true]);
  }, formFlowTimeout);

  it('shows the server field errors and a failed test with its code', async () => {
    await configure();
    const { fixture, element } = await render();
    await call('POST', 'admin/http-connections', { id: 'refused', displayName: 'Refused', url: 'https://api.example.org/refused', authMode: 'none', isEnabled: true });
    fixture.componentInstance.load();
    await settle(fixture);

    const refused = Array.from(element.querySelectorAll<HTMLElement>('[data-http-connection]')).find(card => text(card).includes('Refused'))!;
    refused.querySelector<HTMLButtonElement>('[data-http-test]')!.click();
    await settle(fixture);
    expect(text(refused.querySelector('[data-http-test-failed]'))).toContain('The other system answered with an error.');
    expect(text(refused.querySelector('[data-http-test-failed]'))).toContain('Status 401.');

    // The id is taken by an MCP server: connections and servers share one namespace.
    click(element, '[data-http-new]');
    await settle(fixture);
    input(element, '[data-http-id]', 'planning');
    input(element, '[data-http-name]', 'Planning');
    input(element, '[data-http-url]', 'https://api.example.org/planning');
    input(element, '[data-http-mode]', 'none');
    await settle(fixture);
    click(element, '[data-http-save]');
    await settle(fixture);
    expect(text(element.querySelector('[data-http-error]'))).toContain('An HTTP connection or MCP server already has this name.');
  }, formFlowTimeout);

  it('leaves the section out on a server without HTTP connections', async () => {
    await configure(false);
    const { element } = await render();

    expect(element.querySelector('[data-http-connections]')).toBeNull();
    expect(element.textContent?.trim()).toBe('');
    expect((await call('GET', 'admin/http-connections/settings')).status).toBe(404);
  });

  it('keeps connections in the mock API as the server does', async () => {
    await configure();

    const settings = await call('GET', 'admin/http-connections/settings');
    expect(settings.body).toEqual(jasmine.objectContaining({ authModes: ['none', 'bearer', 'api-key', 'basic'], sendEnabled: true }));
    const forwarded = await call('POST', 'admin/http-connections', { id: 'personal', displayName: 'Personal', url: 'https://api.example.org/p', authMode: 'forward-user-token', isEnabled: true });
    expect([forwarded.status, forwarded.body.errors]).toEqual([400, { authMode: ['not-allowed'] }]);
    const query = await call('POST', 'admin/http-connections', { id: 'query', displayName: 'Query', url: 'https://api.example.org/p?key=1', authMode: 'none', isEnabled: true });
    expect([query.status, query.body.errors]).toEqual([400, { url: ['invalid'] }]);
    const noSecret = await call('POST', 'admin/http-connections', { id: 'nosecret', displayName: 'No secret', url: 'https://api.example.org/p', authMode: 'bearer', isEnabled: true });
    expect([noSecret.status, noSecret.body.errors]).toEqual([400, { secret: ['required'] }]);
    const taken = await call('POST', 'admin/http-connections', { id: 'orders', displayName: 'Orders', url: 'https://api.example.org/v1', authMode: 'none', isEnabled: true });
    expect([taken.status, taken.body.code]).toEqual([409, 'assistant-http-connection-exists']);
    const mcp = await call('POST', 'admin/mcp-servers', { id: 'orders', displayName: 'Orders', url: 'https://api.example.org/mcp', authMode: 'none', isEnabled: true });
    expect([mcp.status, mcp.body.code]).toEqual([409, 'assistant-mcp-server-exists']);
    const missing = await call('POST', 'admin/http-connections/billing/test');
    expect([missing.status, missing.body.code]).toEqual([404, 'assistant-http-connection-not-found']);
  });

  it('gives a connection a send tool of its own and lets its requests be decided together within the code\'s ceiling', async () => {
    await configure(true, 'en', { sendToolPerConnectionAllowed: true, sendToolWithoutIndividualDecisionAllowed: true });
    const { fixture, element } = await render();
    expect(element.querySelector('[data-http-own-send-tool-id]')).toBeNull();

    click(element, '[data-http-edit]');
    await settle(fixture);
    expect(text(element.querySelector('[data-http-send-tool]'))).toContain('http.send.orders');
    // Each request is decided on its own until the administrator says otherwise.
    expect(element.querySelector('[data-http-individual-decision]')).toBeNull();
    check(element, '[data-http-own-send-tool]', true);
    await settle(fixture);
    expect(element.querySelector<HTMLInputElement>('[data-http-individual-decision]')!.checked).toBeTrue();
    check(element, '[data-http-individual-decision]', false);
    await settle(fixture);
    expect(text(element.querySelector('[data-http-send-tool]'))).toContain('Decide all');
    click(element, '[data-http-save]');
    await settle(fixture);

    const card = element.querySelector('[data-http-connection]');
    expect(text(card?.querySelector('[data-http-own-send-tool-id]'))).toBe('Own send tool http.send.orders');
    expect(text(card?.querySelector('[data-http-decided-together]'))).toBe('Decided together');
    const saved = (await call('GET', 'admin/http-connections')).body[0];
    expect([saved.ownSendTool, saved.ownSendToolRequiresIndividualDecision, saved.ownSendToolId, saved.hasSecret]).toEqual([true, false, 'http.send.orders', true]);

    // Switched off, the tool is gone and the stored choice of the decision stays.
    click(element, '[data-http-edit]');
    await settle(fixture);
    check(element, '[data-http-own-send-tool]', false);
    await settle(fixture);
    click(element, '[data-http-save]');
    await settle(fixture);
    expect(element.querySelector('[data-http-own-send-tool-id]')).toBeNull();
    const off = (await call('GET', 'admin/http-connections')).body[0];
    expect([off.ownSendTool, off.ownSendToolRequiresIndividualDecision, off.ownSendToolId]).toEqual([false, false, null]);
  }, formFlowTimeout);

  it('shows no send tool settings beyond the code\'s ceiling and keeps what is stored', async () => {
    await configure(true, 'en', { sendToolPerConnectionAllowed: true });
    const { fixture, element } = await render();

    // Send tools are allowed, dropping the individual decision is not.
    click(element, '[data-http-edit]');
    await settle(fixture);
    check(element, '[data-http-own-send-tool]', true);
    await settle(fixture);
    expect(element.querySelector('[data-http-individual-decision]')).toBeNull();
    expect(text(element.querySelector('[data-http-individual-fixed]'))).toContain('Every request is decided on its own');
    click(element, '[data-http-save]');
    await settle(fixture);
    expect(element.querySelector('[data-http-decided-together]')).toBeNull();
    const saved = (await call('GET', 'admin/http-connections')).body[0];
    expect([saved.ownSendTool, saved.ownSendToolRequiresIndividualDecision]).toEqual([true, true]);
    const together = await call('PUT', 'admin/http-connections/orders', { id: 'orders', displayName: 'Order desk', url: 'https://api.example.org/v1', authMode: 'bearer', isEnabled: true, ownSendToolRequiresIndividualDecision: false });
    expect([together.status, together.body.errors]).toEqual([400, { ownSendToolRequiresIndividualDecision: ['not-allowed'] }]);
  }, formFlowTimeout);

  it('leaves the send tool settings out where the code allows no send tool per connection', async () => {
    await configure();
    const { fixture, element } = await render();

    click(element, '[data-http-edit]');
    await settle(fixture);
    expect(element.querySelector('[data-http-send-tool]')).toBeNull();
    const settings = (await call('GET', 'admin/http-connections/settings')).body;
    expect([settings.sendToolPerConnectionAllowed, settings.sendToolWithoutIndividualDecisionAllowed]).toEqual([false, false]);
    const refused = await call('PUT', 'admin/http-connections/orders', { id: 'orders', displayName: 'Order desk', url: 'https://api.example.org/v1', authMode: 'bearer', isEnabled: true, ownSendTool: true });
    expect([refused.status, refused.body.errors]).toEqual([400, { ownSendTool: ['not-allowed'] }]);
  });

  it('says whether hosts in a private network are refused and shows a refused test with its code', async () => {
    const privateHosts = { allowedHosts: ['api.example.org', '10.20.30.40', '10.20.30.41'], allowedPrivateHosts: ['10.20.30.41'] };
    await configure(true, 'en', privateHosts);
    const { fixture, element } = await render();
    await call('POST', 'admin/http-connections', { id: 'warehouse', displayName: 'Warehouse', url: 'https://10.20.30.40/api', authMode: 'none', isEnabled: true });
    await call('POST', 'admin/http-connections', { id: 'stock', displayName: 'Stock', url: 'https://10.20.30.41/api', authMode: 'none', isEnabled: true });
    fixture.componentInstance.load();
    await settle(fixture);

    // AO-17: the server refuses a private address the code does not allow when the connection is made.
    const cards = Array.from(element.querySelectorAll<HTMLElement>('[data-http-connection]'));
    const warehouse = cards.find(card => text(card).includes('Warehouse'))!;
    warehouse.querySelector<HTMLButtonElement>('[data-http-test]')!.click();
    await settle(fixture);
    expect(text(warehouse.querySelector('[data-http-test-failed]'))).toContain('This host is in a private network');
    const stock = cards.find(card => text(card).includes('Stock'))!;
    stock.querySelector<HTMLButtonElement>('[data-http-test]')!.click();
    await settle(fixture);
    expect(text(stock.querySelector('[data-http-test-ok]'))).toContain('The server answered (status 200).');

    click(element, '[data-http-new]');
    await settle(fixture);
    const hint = element.querySelector('[data-http-private-networks]');
    expect(hint?.getAttribute('data-http-private-networks')).toBe('except');
    expect(text(hint)).toBe('A host in a private network is refused when a request is sent, except 10.20.30.41, which the application allows.');
    const settings = (await call('GET', 'admin/http-connections/settings')).body;
    expect([settings.privateNetworksBlocked, settings.allowedPrivateHosts]).toEqual([true, ['10.20.30.41']]);
  }, formFlowTimeout);

  it('says so when the installation lets HTTP connections reach private networks', async () => {
    await configure(true, 'en', { privateNetworksBlocked: false });
    const { fixture, element } = await render();

    click(element, '[data-http-new]');
    await settle(fixture);
    const hint = element.querySelector('[data-http-private-networks]');
    expect(hint?.getAttribute('data-http-private-networks')).toBe('allowed');
    expect(text(hint)).toBe('Hosts in a private network can be reached on this installation.');
  });

  it('allows the hosts of the application\'s host source and says so instead of warning about an empty list', async () => {
    await configure(true, 'en', { allowedHosts: [] }, ['suppliers.example.net']);
    const { fixture, element } = await render();

    // AO-24: the configuration allows no host, but the application's own data names one.
    expect(element.querySelector('[data-http-no-hosts]')).toBeNull();
    click(element, '[data-http-new]');
    await settle(fixture);
    expect(text(element.querySelector('[data-http-host-source]'))).toBe('The application also allows the hosts its own data names; they are checked at every request.');
    expect(element.querySelector('.hint .error-text')).toBeNull();

    const settings = (await call('GET', 'admin/http-connections/settings')).body;
    expect([settings.hostSource, settings.allowedHosts]).toEqual([true, []]);
    const fromData = await call('POST', 'admin/http-connections', { id: 'supplier', displayName: 'Supplier', url: 'https://suppliers.example.net/api', authMode: 'none', isEnabled: true });
    expect(fromData.status).toBe(201);
    const elsewhere = await call('POST', 'admin/http-connections', { id: 'elsewhere', displayName: 'Elsewhere', url: 'https://elsewhere.example.net/api', authMode: 'none', isEnabled: true });
    expect([elsewhere.status, elsewhere.body.code]).toEqual([400, 'assistant-http-host-blocked']);
  }, formFlowTimeout);

  it('speaks Dutch', async () => {
    await configure(true, 'nl');
    const { fixture, element } = await render();

    expect(text(element.querySelector('h3'))).toBe('HTTP-verbindingen');
    expect(text(element.querySelector('[data-http-new]'))).toBe('Nieuwe verbinding');
    click(element, '[data-http-new]');
    await settle(fixture);
    expect(text(element.querySelector('[data-http-private-networks="blocked"]'))).toBe('Een host in een privénetwerk wordt geweigerd wanneer een verzoek wordt verstuurd.');
  });

  it('speaks Dutch about a send tool of its own', async () => {
    await configure(true, 'nl', { sendToolPerConnectionAllowed: true, sendToolWithoutIndividualDecisionAllowed: true });
    const { fixture, element } = await render();

    click(element, '[data-http-edit]');
    await settle(fixture);
    check(element, '[data-http-own-send-tool]', true);
    await settle(fixture);
    expect(text(element.querySelector('[data-http-send-tool] legend'))).toBe('Eigen verzendtool');
    expect(text(element.querySelector('[data-http-send-tool]'))).toContain('Elk verzoek afzonderlijk beslissen');
  });
});
