import {
  HttpConnection,
  HttpConnectionSettings,
  HttpConnectionTestResult,
  NH_ASSISTANT_HTTP_CONNECTION_MAX_ID,
  NH_ASSISTANT_HTTP_SEND_TOOL_PREFIX
} from '@newheap/platform-ai-chat';
import { NhAssistantMockResult, mockDashCase, mockFailure as failure } from './nh-assistant-mock-admin-shared';
import { NhAssistantMockHttpConnectionSetup } from './nh-assistant-mock.models';

/** The modes of HTTP connections the server offers by default. */
const defaultAuthModes = ['none', 'bearer', 'api-key', 'basic'];

/** The modes that exist for MCP servers but that HTTP connections never take. */
const knownModes = new Set([...defaultAuthModes, 'forward-user-token', 'oauth', 'oauth-client-credentials']);

/** The modes that send a stored secret or its reference. */
const secretModes = new Set(['bearer', 'api-key', 'basic']);

/** A connection as the mock keeps it, with whether a secret is stored. */
type StoredConnection = HttpConnection;

/** What the HTTP connections of the mock read about the rest of the administration. */
export interface NhAssistantMockHttpConnectionHost {
  /** Whether an MCP server has the id; connections and servers share one namespace. */
  hasServer(serverId: string): boolean;
  /** The refusal of a change by a caller who may not change agents' rights, or `null`. */
  rightsRefusal(changes: readonly string[]): NhAssistantMockResult | null;
}

/**
 * The HTTP connections of the mock API (AO-8): `admin/http-connections` with its settings, list, create,
 * update, delete and test, as the server answers them when the application registered them with
 * `AddHttpConnections`. A scenario without `admin.httpConnections` answers `404` on every route, as a server
 * without them. Secrets are write-only, a base address must be on an allowed host, the modes are those of the
 * settings, and a test reports the scenario's outcome (`ok` with status 200 by default) as the connection's last
 * test. A send tool of its own and a dropped individual decision (AO-15) are refused with `not-allowed` unless the
 * scenario's settings allow them, as the code's ceiling does; a setting left out keeps what is stored. While the
 * settings block private networks (AO-17, the default), a test of a connection whose address is an IPv4 address in a
 * private network the settings do not allow reports `assistant-http-private-network-blocked`, as the server does when
 * the connection is made; the mock resolves no names. A scenario's `sourceHosts` stand for the hosts an application's
 * host source names (AO-24): they are allowed next to the settings' hosts, and the settings say `hostSource`.
 */
export class NhAssistantMockHttpConnections {
  private readonly connections = new Map<string, StoredConnection>();
  private readonly settings: HttpConnectionSettings | null;

  constructor(
    private readonly scenario: NhAssistantMockHttpConnectionSetup | undefined,
    private readonly host: NhAssistantMockHttpConnectionHost,
    private readonly now: () => string
  ) {
    this.settings = scenario
      ? {
          authModes: defaultAuthModes,
          allowedHosts: [],
          sendEnabled: true,
          maxResponseBytes: 256 * 1024,
          maxRequestBytes: 64 * 1024,
          requestTimeoutSeconds: 30,
          sendToolPerConnectionAllowed: false,
          sendToolWithoutIndividualDecisionAllowed: false,
          privateNetworksBlocked: true,
          allowedPrivateHosts: [],
          hostSource: scenario.sourceHosts !== undefined,
          ...structuredClone(scenario.settings ?? {})
        }
      : null;
    for (const connection of scenario?.connections ?? []) {
      this.connections.set(connection.id, {
        headerName: connection.authMode === 'api-key' ? 'X-Api-Key' : null,
        hasSecret: secretModes.has(connection.authMode),
        isEnabled: true,
        createdAt: now(),
        updatedAt: now(),
        userName: null,
        secretReference: null,
        clientCertificateReference: null,
        lastTestAt: null,
        lastTestCode: null,
        authModeAllowed: true,
        ownSendTool: false,
        ownSendToolRequiresIndividualDecision: true,
        ...structuredClone(connection),
        ownSendToolId: null
      });
    }
  }

  /** Whether a connection has the id. */
  has(connectionId: string): boolean {
    return this.connections.has(connectionId);
  }

  /** Routes `admin/http-connections/...`; `segments` start after `admin`. */
  handle(method: string, segments: string[], body: unknown): NhAssistantMockResult {
    if (!this.settings) {
      return failure('assistant-not-found');
    }

    const [, id, action] = segments;
    if (segments.length === 2 && id === 'settings' && method === 'GET') {
      return { status: 200, body: this.settings };
    }
    if (segments.length === 1) {
      if (method === 'GET') {
        return {
          status: 200,
          body: [...this.connections.values()].sort((left, right) => left.id.localeCompare(right.id)).map(connection => this.view(connection))
        };
      }
      return method === 'POST' ? this.save(null, body) : { status: 405 };
    }
    if (id === undefined) {
      return failure('assistant-not-found');
    }
    if (segments.length === 2) {
      if (method === 'PUT') {
        return this.save(id, body);
      }
      return method === 'DELETE' ? this.remove(id) : { status: 405 };
    }
    if (segments.length === 3 && action === 'test') {
      return method === 'POST' ? this.test(id) : { status: 405 };
    }
    return failure('assistant-not-found');
  }

  private save(existingId: string | null, body: unknown): NhAssistantMockResult {
    const settings = this.settings!;
    const request = (body ?? {}) as Record<string, unknown>;
    const id = existingId ?? stringOf(request['id']) ?? '';
    const existing = existingId === null ? undefined : this.connections.get(existingId);
    if (existingId !== null && !existing) {
      return failure('assistant-http-connection-not-found');
    }

    const displayName = (stringOf(request['displayName']) ?? '').trim();
    const url = (stringOf(request['url']) ?? '').trim();
    const authMode = stringOf(request['authMode']) ?? '';
    const headerName = stringOf(request['headerName']);
    const secret = stringOf(request['secret']);
    const secretReference = stringOf(request['secretReference']);
    const userName = stringOf(request['userName']) ?? (existing?.userName ?? null);
    const ownSendTool = booleanOf(request['ownSendTool']);
    const ownSendToolRequiresIndividualDecision = booleanOf(request['ownSendToolRequiresIndividualDecision']);
    const errors: Record<string, string[]> = {};
    const add = (field: string, error: string) => (errors[field] ??= []).push(error);
    if (!mockDashCase.test(id)) {
      add('id', 'invalid');
    } else if (id.length > NH_ASSISTANT_HTTP_CONNECTION_MAX_ID) {
      add('id', 'too-long');
    }
    if (displayName.length === 0) {
      add('displayName', 'required');
    } else if (displayName.length > 200) {
      add('displayName', 'too-long');
    }
    const address = parse(url);
    if (url.length === 0) {
      add('url', 'required');
    } else if (!address || address.search.length > 0 || address.hash.length > 0 || address.username.length > 0) {
      add('url', 'invalid');
    }
    if (!settings.authModes.includes(authMode)) {
      add('authMode', knownModes.has(authMode) ? 'not-allowed' : 'invalid');
    }
    if (ownSendTool === true && !settings.sendToolPerConnectionAllowed) {
      add('ownSendTool', 'not-allowed');
    }
    if (ownSendToolRequiresIndividualDecision === false && !settings.sendToolWithoutIndividualDecisionAllowed) {
      add('ownSendToolRequiresIndividualDecision', 'not-allowed');
    }
    const keepsSecret = existing !== undefined && existing.authMode === authMode && sameOrigin(existing.url, url);
    const willHaveReference = referenceOf(secretReference, secret, keepsSecret ? existing!.secretReference ?? null : null) !== null;
    const willHaveSecret = storedSecret(secret, keepsSecret && existing!.hasSecret);
    if (secretModes.has(authMode) && !willHaveSecret && !willHaveReference) {
      add('secret', 'required');
    }
    if (authMode === 'basic' && !userName) {
      add('userName', 'required');
    }
    if (Object.keys(errors).length > 0) {
      return failure('assistant-validation', errors);
    }
    if (!address || !allowed(address, [...settings.allowedHosts, ...(this.scenario?.sourceHosts ?? [])])) {
      return failure('assistant-http-host-blocked');
    }
    const refused = this.host.rightsRefusal(['mcpServer']);
    if (refused) {
      return refused;
    }
    if (existingId === null && (this.connections.has(id) || this.host.hasServer(id))) {
      return failure('assistant-http-connection-exists');
    }

    const now = this.now();
    const saved: StoredConnection = {
      id,
      displayName,
      url,
      authMode,
      headerName: authMode === 'api-key' ? headerName || 'X-Api-Key' : null,
      hasSecret: secretModes.has(authMode) && willHaveSecret && !willHaveReference,
      isEnabled: request['isEnabled'] !== false,
      createdAt: existing?.createdAt ?? now,
      updatedAt: now,
      userName: authMode === 'basic' ? userName : null,
      secretReference: secretModes.has(authMode) ? referenceOf(secretReference, secret, keepsSecret ? existing!.secretReference ?? null : null) : null,
      clientCertificateReference: stringOf(request['clientCertificateReference']) ?? existing?.clientCertificateReference ?? null,
      lastTestAt: existing?.lastTestAt ?? null,
      lastTestCode: existing?.lastTestCode ?? null,
      authModeAllowed: true,
      ownSendTool: ownSendTool ?? existing?.ownSendTool ?? false,
      ownSendToolRequiresIndividualDecision: ownSendToolRequiresIndividualDecision ?? existing?.ownSendToolRequiresIndividualDecision ?? true,
      ownSendToolId: null
    };
    this.connections.set(id, saved);
    return { status: existingId === null ? 201 : 200, body: this.view(saved) };
  }

  /** The connection as the server returns it, without anything secret, with the id of its own send tool while it is offered. */
  private view(connection: StoredConnection): HttpConnection {
    const offered = connection.ownSendTool === true && this.settings!.sendEnabled && this.settings!.sendToolPerConnectionAllowed === true;
    return { ...structuredClone(connection), ownSendToolId: offered ? NH_ASSISTANT_HTTP_SEND_TOOL_PREFIX + connection.id : null };
  }

  private remove(id: string): NhAssistantMockResult {
    return this.connections.delete(id) ? { status: 204 } : failure('assistant-http-connection-not-found');
  }

  /** Whether the settings refuse the connection's address for its private network when the connection is made. */
  private refusesPrivateNetwork(url: string): boolean {
    const settings = this.settings!;
    const host = parse(url)?.hostname.toLowerCase() ?? '';
    return settings.privateNetworksBlocked !== false && isPrivateAddress(host) && !(settings.allowedPrivateHosts ?? []).includes(host);
  }

  private test(id: string): NhAssistantMockResult {
    const connection = this.connections.get(id);
    if (!connection) {
      return failure('assistant-http-connection-not-found');
    }

    const outcome: HttpConnectionTestResult = this.scenario?.testOutcomes?.[id]
      ?? (this.refusesPrivateNetwork(connection.url)
        ? { ok: false, code: 'assistant-http-private-network-blocked', status: null }
        : { ok: true, code: null, status: 200 });
    this.connections.set(id, { ...connection, lastTestAt: this.now(), lastTestCode: outcome.code });
    return { status: 200, body: outcome };
  }
}

/** Whether a request to the address is refused for its private network: an IPv4 address of 10/8, 172.16/12, 192.168/16 or 100.64/10. */
function isPrivateAddress(host: string): boolean {
  const parts = host.split('.');
  if (parts.length !== 4 || parts.some(part => !/^\d{1,3}$/.test(part))) {
    return false;
  }
  const [first, second] = parts.map(Number);
  return first === 10 || (first === 172 && second >= 16 && second <= 31) || (first === 192 && second === 168) || (first === 100 && second >= 64 && second <= 127);
}

function booleanOf(value: unknown): boolean | null {
  return typeof value === 'boolean' ? value : null;
}

/** Whether a secret stays stored: a new one replaces it, an empty one clears it, none keeps what is kept. */
function storedSecret(secret: string | null, kept: boolean): boolean {
  return secret === null ? kept : secret.length > 0;
}

/** The reference after a save: a new one replaces it, an empty one or a new secret clears it, none keeps it. */
function referenceOf(reference: string | null, secret: string | null, kept: string | null): string | null {
  if (reference !== null) {
    return reference.length > 0 ? reference : null;
  }
  return secret !== null && secret.length > 0 ? null : kept;
}

function stringOf(value: unknown): string | null {
  return typeof value === 'string' ? value : null;
}

function parse(url: string): URL | null {
  try {
    const parsed = new URL(url);
    return parsed.protocol === 'https:' || (parsed.protocol === 'http:' && parsed.hostname === 'localhost') ? parsed : null;
  } catch {
    return null;
  }
}

function sameOrigin(left: string, right: string): boolean {
  return parse(left)?.origin === parse(right)?.origin;
}

/** Whether the host matches an allowed name or `*.` pattern; an empty list allows none. */
function allowed(address: URL, hosts: readonly string[]): boolean {
  const host = address.hostname.toLowerCase();
  return hosts.some(pattern => {
    const normalized = pattern.trim().toLowerCase();
    return normalized.startsWith('*.') ? host.endsWith(normalized.slice(1)) && host.length > normalized.length - 1 : normalized === host;
  });
}
