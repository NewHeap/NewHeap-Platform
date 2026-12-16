import {
  AdminAgent,
  AssistantDataClassification,
  McpAuthMode,
  McpAuthorization,
  McpAuthorizationStart,
  McpCompletion,
  McpConnection,
  McpConnectionScope,
  McpConnectionStatus,
  McpCustomAuthMode,
  McpDiscovery,
  McpHeadlessUse,
  McpOrganizationConnection,
  McpReader,
  McpServer,
  McpServerInput,
  McpServerTestResult,
  McpTool,
  McpToolEffect,
  NhAssistantMcpAuthorizationOutcome,
  ToolCatalogEntry
} from '@newheap/platform-ai-chat';
import { NhAssistantMockRemoteTool, NhAssistantMockScenario } from './nh-assistant-mock.models';
import {
  NhAssistantMockResult,
  mockDashCase,
  mockFailure as failure,
  mockValidationFailure as validationFailure
} from './nh-assistant-mock-admin-shared';

interface StoredServer {
  server: Omit<McpServer, 'hasSecret' | 'assignedAgentIds' | 'organizationConnection'>;
  /** A stored secret; a secret reference is `server.secretReference`. They exclude each other. */
  secret: string | null;
  /** The OAuth client secret; never returned. */
  oauthSecret: string | null;
  /** The organization's OAuth connection; null while not connected. */
  organization: McpOrganizationConnection | null;
  /** The caller's own OAuth connection of a server each person connects to; null while not connected. */
  personal: McpOrganizationConnection | null;
  remoteTools: NhAssistantMockRemoteTool[];
  tools: Map<string, McpTool & { inputSchemaHash: string }>;
}

/** An authorization the mock started; the mock authorization window plays its callback. */
interface StoredFlow {
  serverId: string;
  owner: 'organization' | 'user';
  completionCode: string;
  status: 'pending' | 'exchanged' | 'completed' | 'failed';
  allowBackgroundUse: boolean;
  expiresAt: number;
}

/** What the MCP servers read of the agents and the caller. */
export interface NhAssistantMockMcpContext {
  /** Every agent, for the servers assigned to them. */
  agents(): AdminAgent[];
  /** The ids of the agents the caller may use in the chat. */
  chatAgentIds(): string[];
  /** Removes a deleted server from the agents it was assigned to. */
  removeServer(serverId: string): void;
  /** Assigns a server to an agent or removes the assignment, without a new agent version. */
  setAssignment(serverId: string, agentId: string, assign: boolean): 'agent-not-found' | 'too-long' | 'changed' | 'unchanged';
  /** Whether the caller passes the administration policy. */
  canAdminister(): boolean;
  /** The refusal of changes of an agent's rights by a caller who may not make them; `null` when they may go ahead. */
  rightsRefusal(changes: readonly string[]): NhAssistantMockResult | null;
  /** Whether an HTTP connection has the id (AO-8); connections and servers share one namespace. */
  hasHttpConnection?(id: string): boolean;
}

const authModes = ['none', 'bearer', 'api-key', 'basic', 'forward-user-token', 'oauth', 'oauth-client-credentials'];
const secretModes = ['bearer', 'api-key', 'basic'];
const oauthModes = ['oauth', 'oauth-client-credentials'];
const connectionScopes: McpConnectionScope[] = ['organization', 'user'];
const scopeTokens = /^[\x21\x23-\x5B\x5D-\x7E]+( [\x21\x23-\x5B\x5D-\x7E]+)*$/;
const flowLifetimeMs = 10 * 60_000;
const headlessUses: McpHeadlessUse[] = ['never', 'organization', 'personal'];
/** The minutes a server's request for input waits for the person, as the server bounds them. */
const minElicitationWaitMinutes = 1;
const defaultElicitationWaitMinutes = 5;
const maxElicitationWaitMinutes = 10;
const transports = ['streamable-http', 'auto'];
const secretReference = /^[a-z][a-z0-9-]{0,31}:[A-Za-z0-9][A-Za-z0-9._/-]{0,199}$/;
const certificateName = /^[A-Za-z0-9][A-Za-z0-9._-]{0,99}$/;
const headerName = /^[A-Za-z0-9-]{1,128}$/;
/** The longest values the server accepts per field of a server. */
const maxServerId = 40;
const maxDisplayName = 200;
const maxUrl = 2048;
const maxSecret = 2000;
const maxUserName = 256;
const maxPolicy = 256;
const maxClientId = 512;
const maxAccountLabel = 200;
/**
 * The readers of a server: at most 16, each with at most 16 media types, a tool name of at most 128
 * characters and a priority from -1000 to 1000.
 */
const maxReaders = 16;
const maxReaderMediaTypes = 16;
const maxReaderToolName = 128;
const readerPriority = { min: -1000, max: 1000 } as const;
const classifications: AssistantDataClassification[] = ['public', 'internal', 'confidential', 'restricted'];
const mediaTypePattern = /^[a-z0-9][a-z0-9!#$&^_.+-]*\/[a-z0-9][a-z0-9!#$&^_.+-]*$/;
const controlCharacters = /[\u0000-\u001f\u007f]/;
/** The longest remote tool name a sync stores, and the most tools of a server that wait for a sync. */
const maxRemoteName = 128;
const maxToolsAwaitingSync = 100;

/** Records one field error of a server change; the first value per field wins. */
type AddFieldError = (field: string, value: 'required' | 'invalid' | 'too-long' | 'not-found') => void;

/**
 * The MCP servers of the mock administration and the caller's own connections: secrets are
 * write-only, new tools start disabled as mutations, a changed remote schema disables a tool, OAuth
 * servers are discovered and confirmed, and authorizations play through the mock window. The mock
 * has one person, the caller, so "personal connections" are the caller's.
 */
export class NhAssistantMockAdminMcp {
  private readonly servers = new Map<string, StoredServer>();
  /** The caller's consent per server, with the server's address and authentication it holds for. */
  private readonly consents = new Map<string, { fingerprint: string; consentedAt: string }>();
  /** Authorizations started through the mock, by flow id. */
  private readonly flows = new Map<string, StoredFlow>();
  /** What the mock authorization window answers: the person approves, denies or closes the window. */
  private authorizationOutcome: 'approve' | 'deny' | 'cancel';

  /**
   * `GET admin/mcp-auth-modes`: the authentication modes the application registered in code, by name,
   * for administrators.
   */
  authModesEndpoint(method: string, segmentCount: number): NhAssistantMockResult {
    if (method !== 'GET' || segmentCount !== 2) {
      return failure('assistant-not-found');
    }
    const modes = [...(this.scenario.admin?.mcpAuthModes ?? [])]
      .sort((left, right) => left.mode.localeCompare(right.mode))
      .map(item => ({ ...item }));
    return { status: 200, body: modes };
  }

  constructor(
    private readonly scenario: NhAssistantMockScenario,
    private readonly now: () => string,
    private readonly context: NhAssistantMockMcpContext
  ) {
    const admin = scenario.admin ?? {};
    this.authorizationOutcome = admin.mcpAuthorization ?? 'approve';

    for (const { remoteTools, secret, organizationConnected, personalConnected, ...input } of admin.mcpServers ?? []) {
      const stored: StoredServer = {
        server: { ...toServerFields(input), ...newServerState(input), ...oauthFields(input, null, null) },
        secret: secret ?? null,
        oauthSecret: input.oauth?.clientSecret || null,
        organization: null,
        personal: null,
        remoteTools: remoteTools ?? [],
        tools: new Map()
      };
      const readers = readersAfter(input, []);
      if (readers.length > 0) {
        // Preconfigured readers were set up after a sync of the server's tools.
        this.sync(stored);
        stored.server.readers = readers;
      }
      if (oauthModes.includes(input.authMode)) {
        // A preconfigured OAuth server was confirmed by an administrator before.
        const found = this.discovery(input.url);
        stored.server.authorization = typeof found === 'string'
          ? null
          : { issuer: found.issuer, resource: found.resource, confirmedAt: now(), confirmedBy: 'current-user' };
        if (organizationConnected) {
          stored.organization = activeConnection(now(), 'current-user', input.oauth?.scopes ?? null);
        }
        if (personalConnected) {
          stored.personal = activeConnection(now(), 'current-user', input.oauth?.scopes ?? null);
        }
      }
      this.servers.set(input.id, stored);
    }
    for (const consent of admin.mcpConnections ?? []) {
      const stored = this.servers.get(consent.serverId);
      if (stored && consent.allowBackgroundUse) {
        this.consents.set(consent.serverId, { fingerprint: consentFingerprint(stored), consentedAt: now() });
      }
    }
  }

  hasServer(serverId: string): boolean {
    return this.servers.has(serverId);
  }

  /** What the mock authorization window answers next. */
  setAuthorizationOutcome(outcome: 'approve' | 'deny' | 'cancel'): void {
    this.authorizationOutcome = outcome;
  }

  /**
   * Simulates what happens to a server's OAuth connections outside the application: the
   * authorization server refused a refresh (`reauthorization-required`), or the server named another
   * authorization server (`issuer-changed`).
   */
  setConnectionStatus(serverId: string, status: Exclude<McpConnectionStatus, 'not-connected' | 'active'>): void {
    const stored = this.servers.get(serverId);
    const failure = status === 'reauthorization-required' ? 'assistant-mcp-reauthorization-required' : null;
    if (stored?.organization) {
      stored.organization = { ...stored.organization, status, lastFailureCode: failure };
    }
    if (stored?.personal) {
      stored.personal = { ...stored.personal, status, lastFailureCode: failure };
    }
  }

  /**
   * Why the caller has to connect a server each person connects to before a turn can use it, or null
   * when the caller's connection is active.
   */
  connectionNeeded(serverId: string): { displayName: string; reason: 'not-connected' | 'reauthorization-required' | 'insufficient-scope' } | null {
    const stored = this.servers.get(serverId);
    if (!stored) {
      return null;
    }
    const personal = stored.personal;
    if (personal?.status === 'active') {
      return personal.requiredScopes ? { displayName: stored.server.displayName, reason: 'insufficient-scope' } : null;
    }
    return {
      displayName: stored.server.displayName,
      reason: personal?.status === 'reauthorization-required' ? 'reauthorization-required' : 'not-connected'
    };
  }

  /**
   * Plays the callback of a started authorization as the authorization server and the callback page
   * would: the person approves, denies or closes the window.
   */
  authorizeFlow(flowId: string): NhAssistantMcpAuthorizationOutcome {
    const flow = this.flows.get(flowId);
    if (!flow || flow.status !== 'pending' || flow.expiresAt < Date.parse(this.now())) {
      return { flowId: null, code: 'assistant-mcp-authorization-expired' };
    }
    if (this.authorizationOutcome === 'cancel') {
      return { flowId, code: 'assistant-mcp-authorization-cancelled' };
    }
    if (this.authorizationOutcome === 'deny') {
      flow.status = 'failed';
      return { flowId, code: 'assistant-mcp-authorization-failed' };
    }
    flow.status = 'exchanged';
    return { flowId, completionCode: flow.completionCode };
  }

  /** Replaces the tool list of a simulated remote server; the next sync picks it up. */
  setRemoteTools(serverId: string, tools: NhAssistantMockRemoteTool[]): void {
    const stored = this.servers.get(serverId);
    if (stored) {
      stored.remoteTools = structuredClone(tools);
    }
  }

  /** The enabled MCP tools for the tool catalog of the administration. */
  catalogEntries(): ToolCatalogEntry[] {
    const catalog: ToolCatalogEntry[] = [];
    for (const stored of this.servers.values()) {
      for (const tool of stored.tools.values()) {
        if (tool.isEnabled) {
          // MCP tools never declare the object they concern.
          catalog.push({ id: tool.localId, source: 'mcp', effect: tool.effect, description: tool.descriptionOverride ?? tool.description, subjectType: null });
        }
      }
    }
    return catalog;
  }

  /**
   * `GET mcp-connections` and `PUT mcp-connections/{serverId}`: the caller's consent to background
   * use of servers that run with the caller's own account. A consent holds for the server's address
   * and authentication as they were; a change shows it as not allowed again.
   */
  handleConnections(method: string, segments: string[], body: unknown): NhAssistantMockResult {
    if (segments.length === 2 && segments[1] === 'complete') {
      return method === 'POST' ? this.complete(body) : { status: 405 };
    }
    const personal = this.personalServers();
    if (segments.length === 1) {
      return method === 'GET' ? { status: 200, body: personal } : { status: 405 };
    }
    const serverId = segments[1];
    const listed = personal.find(connection => connection.serverId === serverId);
    if (segments.length === 3 && segments[2] === 'authorize') {
      if (method !== 'POST') {
        return { status: 405 };
      }
      const found = this.personalServer(serverId, listed);
      if ('failure' in found) {
        return found.failure;
      }
      const request = body as { returnUrl?: unknown; allowBackgroundUse?: unknown } | undefined;
      if (request?.returnUrl !== undefined && request.returnUrl !== null && !this.allowedReturnUrl(request.returnUrl)) {
        return validationFailure('returnUrl');
      }
      return this.startFlow(found.stored, 'user', request?.allowBackgroundUse === true && found.connection.offersBackgroundUse);
    }
    if (segments.length === 2 && method === 'DELETE') {
      const found = this.personalServer(serverId, listed);
      if ('failure' in found) {
        return found.failure;
      }
      // The consent to background use stays until the person withdraws it.
      found.stored.personal = null;
      return { status: 204 };
    }
    if (segments.length !== 2 || method !== 'PUT') {
      return segments.length === 2 ? { status: 405 } : failure('assistant-not-found');
    }

    if (!listed) {
      return failure('assistant-mcp-server-not-found');
    }
    if (!listed.offersBackgroundUse) {
      return failure('assistant-mcp-headless-not-allowed');
    }
    const allow = (body as { allowBackgroundUse?: unknown } | undefined)?.allowBackgroundUse;
    if (typeof allow !== 'boolean') {
      return failure('assistant-validation', { allowBackgroundUse: ['required'] });
    }
    if (allow) {
      this.consents.set(serverId, { fingerprint: consentFingerprint(this.servers.get(serverId)!), consentedAt: this.now() });
    } else {
      this.consents.delete(serverId);
    }
    return { status: 200, body: this.personalServers().find(connection => connection.serverId === serverId) };
  }

  /**
   * The caller's personal OAuth server, or why it is none: only a server each person connects to with
   * OAuth has personal connections, and the caller's are those of agents the caller may use.
   */
  private personalServer(
    serverId: string,
    listed: McpConnection | undefined
  ): { failure: NhAssistantMockResult } | { stored: StoredServer; connection: McpConnection } {
    const stored = this.servers.get(serverId);
    if (!stored) {
      return { failure: failure('assistant-mcp-server-not-found') };
    }
    if (!isPersonalOAuth(stored.server)) {
      return { failure: failure('assistant-mcp-connection-not-supported') };
    }
    if (!listed) {
      return { failure: failure('assistant-mcp-server-not-found') };
    }
    return { stored, connection: listed };
  }

  /** `admin/mcp-servers` and everything below it. */
  serversEndpoint(
    method: string,
    id: string | undefined,
    action: string | undefined,
    child: string | undefined,
    body: unknown,
    length: number
  ): NhAssistantMockResult {
    if (id === 'discover' && length === 3 && method === 'POST') {
      const url = (body as { url?: unknown } | undefined)?.url;
      if (typeof url !== 'string' || url.trim().length === 0) {
        return failure('assistant-validation', { url: ['required'] });
      }
      const found = this.discovery(url.trim());
      return typeof found === 'string' ? discoveryFailure(found) : { status: 200, body: found };
    }
    if (id === undefined) {
      if (method === 'GET') {
        return { status: 200, body: [...this.servers.values()].map(stored => this.toServer(stored)) };
      }
      if (method !== 'POST') {
        return { status: 405 };
      }

      const input = body as McpServerInput;
      if (!isServerInput(input)) {
        return validationFailure();
      }
      const errors = this.fieldErrors(input, null);
      if (Object.keys(errors).length > 0) {
        return failure('assistant-validation', errors);
      }
      const createRefused = this.context.rightsRefusal(['mcpServer']);
      if (createRefused) {
        return createRefused;
      }
      if (this.servers.has(input.id) || this.context.hasHttpConnection?.(input.id)) {
        return failure('assistant-mcp-server-exists');
      }
      const oauth = this.confirmOAuth(input, null);
      if ('failure' in oauth) {
        return oauth.failure;
      }

      const stored: StoredServer = {
        server: { ...toServerFields(input), ...newServerState(input), ...oauthFields(input, null, oauth.authorization) },
        secret: secretModes.includes(input.authMode) && input.secret ? input.secret : null,
        oauthSecret: oauthModes.includes(input.authMode) && input.oauth?.clientSecret ? input.oauth.clientSecret : null,
        organization: null,
        personal: null,
        remoteTools: [],
        tools: new Map()
      };
      this.servers.set(input.id, stored);
      return { status: 201, body: this.toServer(stored) };
    }

    const stored = this.servers.get(id);
    if (!stored) {
      return failure('assistant-mcp-server-not-found');
    }

    if (length === 3) {
      if (method === 'PUT') {
        const input = body as McpServerInput;
        if (!isServerInput(input)) {
          return validationFailure();
        }
        const errors = this.fieldErrors(input, stored);
        if (input.id !== id) {
          errors['id'] = ['invalid'];
        }
        if (Object.keys(errors).length > 0) {
          return failure('assistant-validation', errors);
        }
        const updateRefused = this.context.rightsRefusal(['mcpServer']);
        if (updateRefused) {
          return updateRefused;
        }
        // An omitted headless use, transport or user name keeps the stored value, as on the server.
        const headlessUse = input.headlessUse ?? stored.server.headlessUse;
        const oauth = this.confirmOAuth(input, stored);
        if ('failure' in oauth) {
          return oauth.failure;
        }
        const before = stored.server;
        stored.server = {
          ...stored.server,
          ...toServerFields(input, stored.server),
          ...oauthFields(input, stored.server, oauth.authorization),
          headlessUse,
          transport: input.transport ?? stored.server.transport,
          readers: readersAfter(input, stored.server.readers)
        };
        if (!oauthModes.includes(input.authMode)) {
          stored.oauthSecret = null;
        } else if (input.oauth?.clientSecret) {
          stored.oauthSecret = input.oauth.clientSecret;
        } else if (input.oauth?.clientSecretReference) {
          stored.oauthSecret = null;
        }
        stored.server = { ...stored.server, oauth: stored.server.oauth && { ...stored.server.oauth, hasClientSecret: stored.oauthSecret !== null } };
        if (oauthChanged(before, stored.server)) {
          // The tokens no longer fit the server: they are revoked and everyone connects again.
          stored.organization = null;
          stored.personal = null;
        } else if (oauth.authorization !== null && before.authorization?.issuer === oauth.authorization.issuer &&
          stored.organization?.status === 'issuer-changed') {
          stored.organization = { ...stored.organization, status: 'active' };
        }
        if (!keepsSecret(before, input)) {
          // As on the server: a stored secret never follows the server to another destination.
          stored.secret = null;
        }
        if (!secretModes.includes(input.authMode)) {
          stored.secret = null;
          stored.server.secretReference = null;
        } else if (input.secret) {
          stored.secret = input.secret;
          stored.server.secretReference = null;
        } else if (input.secret === '') {
          stored.secret = null;
        }
        if (input.secretReference && secretModes.includes(input.authMode)) {
          stored.secret = null;
        }
        return { status: 200, body: this.toServer(stored) };
      }
      if (method === 'DELETE') {
        this.servers.delete(id);
        this.context.removeServer(id);
        return { status: 204 };
      }
      return { status: 405 };
    }

    if (action === 'connection' && length === 4) {
      if (method !== 'GET' && method !== 'DELETE') {
        return { status: 405 };
      }
      // The organization connection exists for OAuth; for a server each person connects to these
      // endpoints act on the administrator's own connection, as the authorization does.
      if (!oauthModes.includes(stored.server.authMode)) {
        return failure('assistant-mcp-connection-not-supported');
      }
      const personal = isPersonalOAuth(stored.server);
      if (method === 'GET') {
        return { status: 200, body: (personal ? stored.personal : this.toServer(stored).organizationConnection) ?? notConnected() };
      }
      if (personal) {
        stored.personal = null;
      } else {
        stored.organization = null;
      }
      return { status: 204 };
    }
    if (action === 'connection' && child === 'authorize' && length === 5) {
      if (method !== 'POST') {
        return { status: 405 };
      }
      return this.context.rightsRefusal(['mcpServer']) ?? this.startAuthorization(stored, body);
    }
    if (action === 'connections' && length === 4) {
      if (method !== 'DELETE') {
        return { status: 405 };
      }
      // Personal connections exist only for a server each person connects to with OAuth.
      if (!isPersonalOAuth(stored.server)) {
        return failure('assistant-mcp-connection-not-supported');
      }
      stored.personal = null;
      return { status: 204 };
    }
    if (action === 'connections' && child === 'summary' && length === 5) {
      if (method !== 'GET') {
        return { status: 405 };
      }
      if (!isPersonalOAuth(stored.server)) {
        return failure('assistant-mcp-connection-not-supported');
      }
      // The mock has one person: the caller.
      const status = stored.personal?.status;
      return {
        status: 200,
        body: {
          active: status === 'active' ? 1 : 0,
          reauthorizationRequired: status === 'reauthorization-required' ? 1 : 0,
          issuerChanged: status === 'issuer-changed' ? 1 : 0
        }
      };
    }

    if (length === 4 && action === 'test' && method === 'POST') {
      const code = this.connectionFailure(stored);
      const result: McpServerTestResult = code
        ? { ok: false, code, toolCount: null }
        : { ok: true, code: null, toolCount: stored.remoteTools.length };
      stored.server = { ...stored.server, lastConnectAt: this.now(), lastConnectCode: code };
      return { status: 200, body: result };
    }
    if (length === 4 && action === 'sync' && method === 'POST') {
      const code = this.connectionFailure(stored);
      const syncedAt = this.now();
      stored.server = {
        ...stored.server,
        lastSyncAt: syncedAt,
        lastSyncStatus: code ? 'failed' : 'ok',
        lastConnectAt: syncedAt,
        lastConnectCode: code
      };
      if (code) {
        // The code's one status: a blocked host 400, a connection the server needs first 409, a
        // failure of the remote server 502.
        return failure(code);
      }
      this.sync(stored);
      return { status: 200, body: toTools(stored) };
    }
    if (length === 4 && action === 'tools' && method === 'GET') {
      return { status: 200, body: toTools(stored) };
    }
    if (length === 5 && action === 'tools' && method === 'PUT' && child !== undefined) {
      const tool = stored.tools.get(child);
      const input = body as { isEnabled?: unknown; effect?: unknown; descriptionOverride?: unknown } | undefined;
      if (typeof input?.isEnabled !== 'boolean' || (input.effect !== 'read-only' && input.effect !== 'mutation') ||
        (input.descriptionOverride !== null && typeof input.descriptionOverride !== 'string')) {
        return validationFailure();
      }
      const override = typeof input.descriptionOverride === 'string' && input.descriptionOverride.trim().length > 0
        ? input.descriptionOverride.slice(0, 1_000)
        : null;
      // A disabled tool is offered to nobody, so disabling one stays open.
      const toolRefused = input.isEnabled ? this.context.rightsRefusal(['mcpTool']) : null;
      if (toolRefused) {
        return toolRefused;
      }
      if (!tool) {
        return this.reviewBeforeSync(stored, child, input.isEnabled, input.effect as McpToolEffect, override);
      }
      // A tool the server no longer lists cannot be enabled; one that no sync has seen yet can.
      if (input.isEnabled && tool.status === 'missing' && !tool.awaitingSync) {
        return failure('assistant-mcp-tool-disabled');
      }

      const updated = {
        ...tool,
        isEnabled: input.isEnabled,
        effect: input.effect as McpToolEffect,
        descriptionOverride: override,
        status: input.isEnabled && tool.status === 'schema-changed' ? 'available' as const : tool.status
      };
      stored.tools.set(child, updated);
      return { status: 200, body: toTool(updated) };
    }
    if (length === 5 && action === 'agents' && child !== undefined) {
      if (method !== 'PUT' && method !== 'DELETE') {
        return { status: 405 };
      }
      // A new assignment gives the agent the server's tools; removing one only takes them away.
      const assignee = this.context.agents().find(agent => agent.id === child);
      const assignRefused = method === 'PUT' && assignee && !assignee.mcpServerIds.includes(stored.server.id)
        ? this.context.rightsRefusal(['mcpServerIds'])
        : null;
      if (assignRefused) {
        return assignRefused;
      }
      // Only the assignment changes, never the agent's version, as on the server.
      const changed = this.context.setAssignment(stored.server.id, child, method === 'PUT');
      if (changed === 'agent-not-found') {
        return failure('assistant-agent-not-found');
      }
      if (changed === 'too-long') {
        return failure('assistant-validation', { mcpServerIds: ['too-long'] });
      }
      return { status: 200, body: this.toServer(stored) };
    }

    return failure('assistant-not-found');
  }

  /**
   * The reviewed settings of a tool that no sync has seen yet, as the server stores them: a missing tool
   * without a schema that waits for its sync, with a name a sync could store and no other spelling of
   * a stored tool's name; at most 100 per server.
   */
  private reviewBeforeSync(
    stored: StoredServer,
    remoteName: string,
    isEnabled: boolean,
    effect: McpToolEffect,
    descriptionOverride: string | null
  ): NhAssistantMockResult {
    if (remoteName.trim().length === 0) {
      return failure('assistant-validation', { remoteName: ['required'] });
    }
    if (remoteName.length > maxRemoteName) {
      return failure('assistant-validation', { remoteName: ['too-long'] });
    }
    const lower = remoteName.toLowerCase();
    if (controlCharacters.test(remoteName) || [...stored.tools.keys()].some(name => name.toLowerCase() === lower)) {
      return failure('assistant-validation', { remoteName: ['invalid'] });
    }
    if ([...stored.tools.values()].filter(tool => tool.awaitingSync).length >= maxToolsAwaitingSync) {
      return failure('assistant-configuration-limit');
    }

    const tool = {
      remoteName,
      localId: `mcp.${stored.server.id}.${kebab(remoteName)}`,
      description: '',
      descriptionOverride,
      isEnabled,
      effect,
      status: 'missing' as const,
      readOnlyHint: null,
      awaitingSync: true,
      inputSchemaHash: ''
    };
    stored.tools.set(remoteName, tool);
    return { status: 200, body: toTool(tool) };
  }

  private sync(stored: StoredServer): void {
    const seen = new Set<string>();
    for (const remote of stored.remoteTools) {
      seen.add(remote.remoteName);
      const existing = stored.tools.get(remote.remoteName) ?? this.reviewedInOtherSpelling(stored, remote.remoteName);
      const description = remote.description.slice(0, 1_000);
      if (existing?.awaitingSync) {
        // The first sync that sees a reviewed tool keeps its settings and takes the server's spelling.
        stored.tools.delete(existing.remoteName);
        stored.tools.set(remote.remoteName, {
          ...existing,
          remoteName: remote.remoteName,
          localId: `mcp.${stored.server.id}.${kebab(remote.remoteName)}`,
          description,
          status: 'available',
          readOnlyHint: remote.readOnlyHint ?? null,
          awaitingSync: false,
          inputSchemaHash: remote.inputSchemaHash
        });
        continue;
      }
      if (!existing) {
        stored.tools.set(remote.remoteName, {
          remoteName: remote.remoteName,
          localId: `mcp.${stored.server.id}.${kebab(remote.remoteName)}`,
          description,
          descriptionOverride: null,
          isEnabled: false,
          effect: 'mutation',
          status: 'available',
          readOnlyHint: remote.readOnlyHint ?? null,
          inputSchemaHash: remote.inputSchemaHash
        });
        continue;
      }

      const changed = existing.inputSchemaHash !== remote.inputSchemaHash;
      stored.tools.set(remote.remoteName, {
        ...existing,
        description,
        readOnlyHint: remote.readOnlyHint ?? null,
        inputSchemaHash: remote.inputSchemaHash,
        isEnabled: changed ? false : existing.isEnabled,
        status: changed ? 'schema-changed' : existing.status === 'missing' ? 'available' : existing.status
      });
    }

    for (const [name, tool] of stored.tools) {
      // A reviewed tool that this sync does not see keeps waiting with its settings.
      if (!seen.has(name) && !tool.awaitingSync) {
        stored.tools.set(name, { ...tool, isEnabled: false, status: 'missing' });
      }
    }
  }

  /** A reviewed tool that waits for its sync under another spelling of a name no remote tool has. */
  private reviewedInOtherSpelling(stored: StoredServer, remoteName: string): (McpTool & { inputSchemaHash: string }) | undefined {
    const lower = remoteName.toLowerCase();
    const names = new Set(stored.remoteTools.map(remote => remote.remoteName));
    return [...stored.tools.values()]
      .find(tool => tool.awaitingSync && !names.has(tool.remoteName) && tool.remoteName.toLowerCase() === lower);
  }

  /**
   * The field errors of a server change, as the server reports them in one refusal: the fields
   * themselves, the credential and the OAuth settings. Empty when the change is valid.
   */
  private fieldErrors(input: McpServerInput, stored: StoredServer | null): Record<string, string[]> {
    const errors: Record<string, string[]> = {};
    const add: AddFieldError = (field, value) => {
      if (!errors[field]) {
        errors[field] = [value];
      }
    };

    checkServerFields(input, stored, this.scenario.admin?.policies, add, this.scenario.admin?.mcpAuthModes ?? []);
    this.checkCredential(input, stored, add);
    this.checkOAuth(input, stored, add);
    checkReaders(input, stored, add);
    return errors;
  }

  /**
   * The OAuth settings of a server change, as on the server: the connection scope, the scopes, a
   * client id and secret where needed, the account label of an organization connection, and the
   * confirmation of discovery for a new server or a new address.
   */
  private checkOAuth(input: McpServerInput, stored: StoredServer | null, add: AddFieldError): void {
    if (!oauthModes.includes(input.authMode)) {
      return;
    }
    const scope = input.connectionScope ?? stored?.server.connectionScope ?? 'organization';
    if (!connectionScopes.includes(scope) || (input.authMode !== 'oauth' && scope !== 'organization')) {
      add('connectionScope', 'invalid');
    }
    const settings = stored?.server.oauth ?? null;
    const clientId = effective(input.oauth?.clientId, settings?.clientId ?? null);
    const scopes = effective(input.oauth?.scopes, settings?.scopes ?? null);
    const label = effective(input.oauth?.organizationAccountLabel, settings?.organizationAccountLabel ?? null);
    const reference = effective(input.oauth?.clientSecretReference, settings?.clientSecretReference ?? null);
    if (scopes !== null && (scopes.length > 1_024 || !scopeTokens.test(scopes.trim()))) {
      add('oauth.scopes', 'invalid');
    }
    if (clientId !== null && clientId.length > maxClientId) {
      add('oauth.clientId', 'too-long');
    }
    if (typeof input.oauth?.clientSecret === 'string' && input.oauth.clientSecret.length > maxSecret) {
      add('oauth.clientSecret', 'too-long');
    }
    if (input.authMode === 'oauth' && scope === 'organization') {
      if (label === null || label.trim().length === 0) {
        add('oauth.organizationAccountLabel', 'required');
      } else if (label.length > maxAccountLabel) {
        add('oauth.organizationAccountLabel', 'too-long');
      }
    }
    if (reference !== null && !input.oauth?.clientSecret) {
      if (!secretReference.test(reference) || reference.includes('..')) {
        add('oauth.clientSecretReference', 'invalid');
      } else if (!this.resolves(reference)) {
        add('oauth.clientSecretReference', 'not-found');
      }
    }
    if (input.authMode === 'oauth-client-credentials') {
      if (clientId === null || clientId.trim().length === 0) {
        add('oauth.clientId', 'required');
      }
      const hasSecret = input.oauth?.clientSecret === undefined || input.oauth?.clientSecret === null
        ? stored?.oauthSecret != null && !input.oauth?.clientSecretReference
        : input.oauth.clientSecret.length > 0;
      const certificate = input.clientCertificateReference === undefined || input.clientCertificateReference === null
        ? stored?.server.clientCertificateReference ?? null
        : input.clientCertificateReference || null;
      if (!hasSecret && reference === null && certificate === null) {
        add('oauth.clientSecret', 'required');
      }
    }
    const pinned = stored !== null && oauthModes.includes(stored.server.authMode) ? stored.server.authorization : null;
    if (input.oauth?.confirmAuthorization !== true && (pinned === null || stored!.server.url !== input.url.trim())) {
      add('oauth.confirmAuthorization', 'required');
    }
  }

  /**
   * The authorization an OAuth server change pins: the confirmed one it had, or what discovery finds
   * now when the administrator confirmed it. Discovery fails with its own code.
   */
  private confirmOAuth(input: McpServerInput, stored: StoredServer | null): { failure: NhAssistantMockResult } | { authorization: McpAuthorization | null } {
    if (!oauthModes.includes(input.authMode)) {
      return { authorization: null };
    }
    if (input.oauth?.confirmAuthorization !== true) {
      return { authorization: stored?.server.authorization ?? null };
    }
    const found = this.discovery(input.url.trim());
    if (typeof found === 'string') {
      return { failure: discoveryFailure(found) };
    }
    if (input.authMode === 'oauth' && !found.pkceSupported) {
      return { failure: failure('assistant-mcp-pkce-unsupported') };
    }
    return { authorization: { issuer: found.issuer, resource: found.resource, confirmedAt: this.now(), confirmedBy: 'current-user' } };
  }

  /** Whether a secret reference names an available secret: by default every `config:` one. */
  private resolves(reference: string): boolean {
    return this.scenario.admin?.secretReferences?.includes(reference) ?? reference.startsWith('config:');
  }

  /**
   * What discovery finds for an address: a host with `no-oauth` has no protected resource metadata,
   * `no-pkce` an authorization server without PKCE; `admin.mcpDiscovery` overrides per host.
   */
  private discovery(url: string): McpDiscovery | string {
    let parsed: URL;
    try {
      parsed = new URL(url);
    } catch {
      return 'assistant-validation';
    }
    const host = parsed.hostname.toLowerCase();
    if (host.startsWith('169.254.') || host.startsWith('[fe80') || host.includes('metadata')) {
      return 'assistant-mcp-host-blocked';
    }
    if (host.includes('no-oauth') || host.includes('unreachable')) {
      return 'assistant-mcp-discovery-failed';
    }
    const issuer = `https://auth.${host}`;
    const path = parsed.pathname.replace(/\/+$/, '');
    return {
      resource: `${parsed.protocol}//${parsed.host.toLowerCase()}${path}${parsed.search}`,
      issuer,
      authorizationServers: [issuer],
      challengedScopes: ['mcp:read'],
      scopesSupported: ['mcp:read', 'mcp:write', 'offline_access'],
      grantTypesSupported: ['authorization_code', 'refresh_token', 'client_credentials'],
      pkceSupported: !host.includes('no-pkce'),
      clientIdMetadataDocumentSupported: false,
      dynamicRegistrationSupported: true,
      tokenEndpointAuthMethods: ['client_secret_basic', 'private_key_jwt', 'none'],
      ...this.scenario.admin?.mcpDiscovery?.[host]
    };
  }

  /** `POST admin/mcp-servers/{id}/connection/authorize`: starts the organization's authorization. */
  private startAuthorization(stored: StoredServer, body: unknown): NhAssistantMockResult {
    // Only an authorization by a person connects: client credentials connect without one.
    if (stored.server.authMode !== 'oauth') {
      return failure('assistant-mcp-connection-not-supported');
    }
    const returnUrl = (body as { returnUrl?: unknown } | undefined)?.returnUrl;
    if (returnUrl !== undefined && returnUrl !== null && !this.allowedReturnUrl(returnUrl)) {
      return validationFailure('returnUrl');
    }
    // For a server each person connects to, the administrator connects their own account.
    return this.startFlow(stored, stored.server.connectionScope === 'user' ? 'user' : 'organization', false);
  }

  private startFlow(stored: StoredServer, owner: 'organization' | 'user', allowBackgroundUse: boolean): NhAssistantMockResult {
    const authorization = stored.server.authorization;
    if (authorization === null) {
      return failure('assistant-mcp-authorization-not-confirmed');
    }
    const flowId = uuid();
    const expiresAt = Date.parse(this.now()) + flowLifetimeMs;
    this.flows.set(flowId, {
      serverId: stored.server.id,
      owner,
      completionCode: `mock-completion-${flowId.replace(/-/g, '')}`,
      status: 'pending',
      allowBackgroundUse,
      expiresAt
    });
    const query = new URLSearchParams({
      response_type: 'code',
      client_id: stored.server.oauth?.clientId ?? 'mock-registered-client',
      resource: authorization.resource,
      state: flowId
    });
    const start: McpAuthorizationStart = {
      flowId,
      authorizationUrl: `${authorization.issuer}/authorize?${query.toString()}`,
      expiresAt: new Date(expiresAt).toISOString(),
      callbackOrigin: 'https://assistant.mock.local'
    };
    return { status: 200, body: start };
  }

  /** `POST mcp-connections/complete`: activates the connection of a flow the caller started. */
  private complete(body: unknown): NhAssistantMockResult {
    const request = body as { flowId?: unknown; completionCode?: unknown } | undefined;
    if (typeof request?.flowId !== 'string' || request.flowId.length === 0) {
      return failure('assistant-validation', { flowId: ['required'] });
    }
    if (typeof request.completionCode !== 'string' || request.completionCode.length === 0) {
      return failure('assistant-validation', { completionCode: ['required'] });
    }
    const flow = this.flows.get(request.flowId);
    if (!flow || flow.status !== 'exchanged' || flow.expiresAt < Date.parse(this.now())) {
      return failure('assistant-mcp-authorization-expired');
    }
    if (flow.completionCode !== request.completionCode) {
      return failure('assistant-mcp-authorization-invalid');
    }
    if (flow.owner === 'organization' && !this.context.canAdminister()) {
      return failure('assistant-forbidden');
    }
    const stored = this.servers.get(flow.serverId);
    if (!stored) {
      return failure('assistant-mcp-server-not-found');
    }
    flow.status = 'completed';
    const connection = activeConnection(this.now(), 'current-user', stored.server.oauth?.scopes ?? null);
    if (flow.owner === 'user') {
      stored.personal = connection;
      if (flow.allowBackgroundUse) {
        this.consents.set(stored.server.id, { fingerprint: consentFingerprint(stored), consentedAt: this.now() });
      }
    } else {
      stored.organization = connection;
    }
    const completion: McpCompletion = { serverId: stored.server.id, ownerKind: flow.owner, status: 'active', grantedScopes: connection.grantedScopes };
    return { status: 200, body: completion };
  }

  /** By default every http(s) address; `admin.mcpReturnOrigins` limits the origins. */
  private allowedReturnUrl(value: unknown): boolean {
    if (typeof value !== 'string') {
      return false;
    }
    try {
      const url = new URL(value);
      const origins = this.scenario.admin?.mcpReturnOrigins;
      return (url.protocol === 'https:' || url.protocol === 'http:') && url.hash.length === 0 &&
        (origins === undefined || origins.includes(url.origin));
    } catch {
      return false;
    }
  }

  private connectionFailure(stored: StoredServer): string | null {
    const oauthFailure = this.oauthConnectionFailure(stored);
    if (oauthFailure !== undefined) {
      return oauthFailure;
    }
    let url: URL;
    try {
      url = new URL(stored.server.url);
    } catch {
      return 'assistant-mcp-unreachable';
    }

    const host = url.hostname.toLowerCase();
    if (host.startsWith('169.254.') || host.startsWith('[fe80') || host.includes('metadata')) {
      return 'assistant-mcp-host-blocked';
    }
    if (stored.server.authMode === 'forward-user-token' && !(this.scenario.admin?.forwardUserTokenHosts ?? []).includes(host)) {
      return 'assistant-mcp-host-blocked';
    }
    if (host.includes('unreachable')) {
      return 'assistant-mcp-unreachable';
    }
    if (secretModes.includes(stored.server.authMode) && !stored.secret && !stored.server.secretReference) {
      return 'assistant-mcp-unauthorized';
    }
    return null;
  }

  /**
   * The state of an OAuth server's organization connection for a test or sync: client credentials
   * connect on first use; an authorization needs an administrator to connect first. `undefined` for
   * servers without OAuth.
   */
  private oauthConnectionFailure(stored: StoredServer): string | null | undefined {
    const server = stored.server;
    if (!oauthModes.includes(server.authMode)) {
      return undefined;
    }
    if (server.authorization === null) {
      return 'assistant-mcp-authorization-not-confirmed';
    }
    if (server.authMode === 'oauth-client-credentials' && stored.organization === null) {
      stored.organization = activeConnection(this.now(), 'client-credentials', server.oauth?.scopes ?? null);
    }
    if (server.authMode === 'oauth' && server.connectionScope === 'user') {
      // Tests and syncs of a server each person connects to use the administrator's own account.
      switch (stored.personal?.status ?? 'not-connected') {
        case 'not-connected':
          return 'assistant-mcp-connection-required';
        case 'reauthorization-required':
          return 'assistant-mcp-reauthorization-required';
        case 'issuer-changed':
          return 'assistant-mcp-issuer-changed';
        default:
          return null;
      }
    }
    switch (stored.organization?.status ?? 'not-connected') {
      case 'not-connected':
        return 'assistant-mcp-connection-required';
      case 'reauthorization-required':
        return 'assistant-mcp-reauthorization-required';
      case 'issuer-changed':
        return 'assistant-mcp-issuer-changed';
      default:
        return null;
    }
  }

  /**
   * The field errors of the input's credential: a basic user name, a secret or a reference that names
   * an available secret, and a configured client certificate. A reference or certificate the
   * application cannot resolve is the field error `not-found`.
   */
  private checkCredential(input: McpServerInput, stored: StoredServer | null, add: AddFieldError): void {
    const admin = this.scenario.admin ?? {};
    const userName = input.userName ?? stored?.server.userName ?? null;
    if (input.authMode === 'basic' && (!userName || userName.trim().length === 0)) {
      add('userName', 'required');
    } else if (userName && (userName.length > maxUserName || userName.includes(':'))) {
      add('userName', 'invalid');
    }
    if (typeof input.secret === 'string' && input.secret.length > maxSecret) {
      add('secret', 'too-long');
    }
    if (input.secret && input.secretReference) {
      add('secretReference', 'invalid');
    }
    // As on the server: a stored secret and reference serve only the destination they were given for.
    const keeps = keepsSecret(stored?.server, input);
    const reference = input.secretReference === undefined || input.secretReference === null
      ? (input.secret || !keeps ? null : stored?.server.secretReference ?? null)
      : input.secretReference || null;
    if (reference !== null && (!secretReference.test(reference) || reference.includes('..'))) {
      add('secretReference', 'invalid');
    }
    if (secretModes.includes(input.authMode)) {
      // As on the server: bearer, api-key and basic need a stored secret or a reference. A new stored
      // secret replaces a reference, a new reference a stored secret, and another destination needs
      // either again.
      const storedSecret = input.secret === undefined || input.secret === null
        ? keeps && !!stored?.secret && !input.secretReference
        : input.secret.length > 0;
      if (!storedSecret && (reference === null || !!input.secret)) {
        add('secret', 'required');
      }
      if (reference !== null && !input.secret && !this.resolves(reference)) {
        add('secretReference', 'not-found');
      }
    }
    const certificate = input.clientCertificateReference === undefined || input.clientCertificateReference === null
      ? stored?.server.clientCertificateReference ?? null
      : input.clientCertificateReference || null;
    if (certificate !== null && !certificateName.test(certificate)) {
      add('clientCertificateReference', 'invalid');
    } else if (certificate !== null && !(admin.clientCertificates ?? []).includes(certificate)) {
      add('clientCertificateReference', 'not-found');
    }
  }

  /** Servers with the caller's own account for background runs, on an agent the caller may use. */
  private personalServers(): McpConnection[] {
    const visible = new Set(this.context.chatAgentIds());
    const agents = this.context.agents();
    const result: McpConnection[] = [];
    for (const stored of this.servers.values()) {
      const server = stored.server;
      const agentIds = agents
        .filter(agent => visible.has(agent.id) && agent.mcpServerIds.includes(server.id))
        .map(agent => agent.id);
      const personalOAuth = server.authMode === 'oauth' && server.connectionScope === 'user';
      const forwardsToken = server.headlessUse === 'personal' &&
        (server.authMode === 'forward-user-token' || customOwnership(this.scenario, server.authMode) === 'person');
      if (!server.isEnabled || !(personalOAuth || forwardsToken) || agentIds.length === 0) {
        continue;
      }
      const consent = this.consents.get(server.id);
      const allowed = consent !== undefined && consent.fingerprint === consentFingerprint(stored);
      let host = '';
      try {
        host = new URL(server.url).hostname;
      } catch {
        host = '';
      }
      result.push({
        serverId: server.id,
        displayName: server.displayName,
        host,
        allowBackgroundUse: allowed,
        consentedAt: allowed ? consent.consentedAt : null,
        agentIds,
        connectionStatus: personalOAuth ? stored.personal?.status ?? 'not-connected' : null,
        grantedScopes: personalOAuth ? stored.personal?.grantedScopes ?? null : null,
        requiredScopes: personalOAuth ? stored.personal?.requiredScopes ?? null : null,
        connectedAt: personalOAuth ? stored.personal?.connectedAt ?? null : null,
        offersBackgroundUse: server.headlessUse === 'personal'
      });
    }
    return result;
  }

  private toServer(stored: StoredServer): McpServer {
    const server = stored.server;
    const organizationCredential = server.authMode === 'oauth-client-credentials' ||
      (server.authMode === 'oauth' && server.connectionScope === 'organization');
    return {
      ...stored.server,
      organizationConnection: organizationCredential ? stored.organization ?? notConnected() : null,
      hasSecret: stored.secret !== null,
      assignedAgentIds: this.context.agents()
        .filter(agent => agent.mcpServerIds.includes(stored.server.id))
        .map(agent => agent.id)
    };
  }
}

/**
 * Whether a stored secret and reference stay with the server after the input, as on the server: the
 * URL keeps its origin (scheme, host and port), and the authentication mode and the `api-key` header,
 * in any letter case, stay the same.
 */
function keepsSecret(
  stored: Omit<McpServer, 'hasSecret' | 'assignedAgentIds' | 'organizationConnection'> | undefined,
  input: McpServerInput
): boolean {
  const before = stored ? originOf(stored.url) : null;
  if (!stored || before === null || stored.authMode !== input.authMode || before !== originOf(input.url)) {
    return false;
  }
  return input.authMode !== 'api-key'
    || (stored.headerName || 'X-Api-Key').toLowerCase() === (input.headerName || 'X-Api-Key').toLowerCase();
}

/** The origin of an absolute URL in lowercase, or `null` for an invalid one. */
function originOf(url: string): string | null {
  try {
    return new URL(url.trim()).origin.toLowerCase();
  } catch {
    return null;
  }
}

function toServerFields(
  input: McpServerInput,
  stored?: Omit<McpServer, 'hasSecret' | 'assignedAgentIds' | 'organizationConnection'>
): Pick<McpServer, 'id' | 'displayName' | 'url' | 'authMode' | 'headerName' | 'requiredPolicy' | 'isEnabled' | 'userName' | 'secretReference' | 'clientCertificateReference' | 'elicitationWaitMinutes'> {
  const usesSecret = secretModes.includes(input.authMode);
  const reference = input.secretReference === undefined || input.secretReference === null
    ? (input.secret || !keepsSecret(stored, input) ? null : stored?.secretReference ?? null)
    : input.secretReference || null;
  const certificate = input.clientCertificateReference === undefined || input.clientCertificateReference === null
    ? stored?.clientCertificateReference ?? null
    : input.clientCertificateReference || null;
  return {
    id: input.id,
    displayName: input.displayName,
    url: input.url,
    authMode: input.authMode,
    headerName: input.authMode === 'api-key' ? (input.headerName || 'X-Api-Key') : null,
    requiredPolicy: input.requiredPolicy,
    isEnabled: input.isEnabled,
    userName: input.authMode === 'basic' ? (input.userName ?? stored?.userName ?? null)?.trim() ?? null : null,
    secretReference: usesSecret ? reference : null,
    clientCertificateReference: certificate,
    // An omitted wait keeps the stored one; a new server waits five minutes, as on the server.
    elicitationWaitMinutes: input.elicitationWaitMinutes ?? stored?.elicitationWaitMinutes ?? defaultElicitationWaitMinutes
  };
}

/**
 * The OAuth fields of a server after an input: the connection scope, the settings without the
 * client secret, and the confirmed authorization.
 */
function oauthFields(
  input: McpServerInput,
  stored: Omit<McpServer, 'hasSecret' | 'assignedAgentIds' | 'organizationConnection'> | null,
  authorization: McpAuthorization | null
): Pick<McpServer, 'connectionScope' | 'oauth' | 'authorization'> {
  if (!oauthModes.includes(input.authMode)) {
    return { connectionScope: 'organization', oauth: null, authorization: null };
  }
  const settings = stored?.oauth ?? null;
  const scope = input.authMode === 'oauth' ? input.connectionScope ?? stored?.connectionScope ?? 'organization' : 'organization';
  const clientId = effective(input.oauth?.clientId, settings?.clientId ?? null)?.trim() || null;
  const scopes = effective(input.oauth?.scopes, settings?.scopes ?? null)?.trim() || null;
  const label = input.authMode === 'oauth' && scope === 'organization'
    ? effective(input.oauth?.organizationAccountLabel, settings?.organizationAccountLabel ?? null)?.trim() || null
    : null;
  const reference = clientId === null || input.oauth?.clientSecret
    ? null
    : effective(input.oauth?.clientSecretReference, settings?.clientSecretReference ?? null) || null;
  return {
    connectionScope: scope,
    oauth: {
      clientId,
      hasClientSecret: clientId !== null && (!!input.oauth?.clientSecret || (input.oauth?.clientSecret !== '' && reference === null && (settings?.hasClientSecret ?? false))),
      clientSecretReference: reference,
      scopes: scopes === null ? null : scopes.split(' ').filter(Boolean).join(' '),
      organizationAccountLabel: label
    },
    authorization
  };
}

/** Whether a change makes the server's stored tokens unusable. */
function oauthChanged(
  before: Omit<McpServer, 'hasSecret' | 'assignedAgentIds' | 'organizationConnection'>,
  after: Omit<McpServer, 'hasSecret' | 'assignedAgentIds' | 'organizationConnection'>
): boolean {
  return before.url !== after.url || before.authMode !== after.authMode || before.connectionScope !== after.connectionScope ||
    before.authorization?.issuer !== after.authorization?.issuer || before.oauth?.scopes !== after.oauth?.scopes ||
    before.oauth?.clientId !== after.oauth?.clientId;
}

/** The value after an input: undefined or null keeps the stored value, `""` clears it. */
function effective(input: string | null | undefined, stored: string | null): string | null {
  if (input === undefined || input === null) {
    return stored;
  }
  return input.length === 0 ? null : input;
}

function notConnected(): McpOrganizationConnection {
  return { status: 'not-connected', connectedAt: null, connectedBy: null, grantedScopes: null, requiredScopes: null, accessTokenExpiresAt: null, lastFailureCode: null };
}

function activeConnection(now: string, connectedBy: string, scopes: string | null): McpOrganizationConnection {
  return {
    status: 'active',
    connectedAt: now,
    connectedBy,
    grantedScopes: scopes ?? 'mcp:read',
    requiredScopes: null,
    accessTokenExpiresAt: new Date(Date.parse(now) + 3_600_000).toISOString(),
    lastFailureCode: null
  };
}

/** The refusal of a discovery: an address that is no URL at its field, otherwise the discovery's code. */
function discoveryFailure(code: string): NhAssistantMockResult {
  return code === 'assistant-validation' ? failure(code, { url: ['invalid'] }) : failure(code);
}

/** A server each person connects to with OAuth: the only kind with personal connections. */
function isPersonalOAuth(server: Pick<McpServer, 'authMode' | 'connectionScope'>): boolean {
  return server.authMode === 'oauth' && server.connectionScope === 'user';
}

function uuid(): string {
  return globalThis.crypto?.randomUUID?.() ?? 'xxxxxxxx-xxxx-4xxx-8xxx-xxxxxxxxxxxx'.replace(/x/g, () => Math.floor(Math.random() * 16).toString(16));
}

/** What a person's consent holds for: the server, its address and its authentication. */
function consentFingerprint(stored: StoredServer): string {
  return [stored.server.id, stored.server.url.trim(), stored.server.authMode, stored.server.authorization?.issuer ?? '', stored.server.oauth?.scopes ?? ''].join('\n');
}

/** The state of a server that was just added: never in headless runs unless the input says so. */
function newServerState(input: McpServerInput): Pick<McpServer, 'lastSyncAt' | 'lastSyncStatus' | 'headlessUse' | 'lastConnectAt' | 'lastConnectCode' | 'transport' | 'readers'> {
  return {
    lastSyncAt: null,
    lastSyncStatus: null,
    headlessUse: input.headlessUse ?? 'never',
    lastConnectAt: null,
    lastConnectCode: null,
    transport: input.transport ?? 'streamable-http',
    // A new server has no synced tools, so it gets its readers after a sync.
    readers: []
  };
}

/** A media type in lowercase without parameters, or null for a value that is not one. */
function normalizeMediaType(value: unknown): string | null {
  if (typeof value !== 'string') {
    return null;
  }
  const essence = value.split(';')[0].trim().toLowerCase();
  return essence.length <= 128 && mediaTypePattern.test(essence) ? essence : null;
}

/**
 * The readers after a valid input, as on the server: omitted or null readers keep the stored ones,
 * an empty list removes them all, and the media types are stored normalized and once each. The
 * server returns them by priority, highest first, then by tool name.
 */
function readersAfter(input: McpServerInput, stored: McpReader[]): McpReader[] {
  const readers = input.readers;
  if (readers === undefined || readers === null) {
    return stored;
  }
  return readers
    .map(reader => ({
      mediaTypes: [...new Set(reader.mediaTypes.map(normalizeMediaType).filter((mediaType): mediaType is string => mediaType !== null))],
      toolName: reader.toolName ?? '',
      maxClassification: reader.maxClassification ?? 'restricted',
      priority: reader.priority ?? 0
    }))
    .sort((left, right) => right.priority - left.priority || compareOrdinal(left.toolName, right.toolName));
}

/**
 * The field errors of the readers, as the server reports them: `readers` (too-long for more than
 * 16) and per reader, with its index: `readers[0].mediaTypes` (required, invalid, too-long for more
 * than 16), `readers[0].toolName` (required, invalid also for a second reader of the same tool,
 * not-found when the server has not synced that tool), `readers[0].maxClassification` (required,
 * invalid) and `readers[0].priority` (invalid outside -1000 to 1000).
 */
function checkReaders(input: McpServerInput, stored: StoredServer | null, add: AddFieldError): void {
  const readers = input.readers;
  if (!Array.isArray(readers) || readers.length === 0) {
    return;
  }
  if (readers.length > maxReaders) {
    add('readers', 'too-long');
    return;
  }

  const readTools = new Set<string>();
  readers.forEach((reader, index) => {
    const field = (name: string) => `readers[${index}].${name}`;
    const mediaTypes = Array.isArray(reader?.mediaTypes) ? reader.mediaTypes.map(normalizeMediaType) : [];
    if (mediaTypes.length === 0) {
      add(field('mediaTypes'), 'required');
    } else if (mediaTypes.some(mediaType => mediaType === null)) {
      add(field('mediaTypes'), 'invalid');
    } else if (new Set(mediaTypes).size > maxReaderMediaTypes) {
      add(field('mediaTypes'), 'too-long');
    }

    const toolName = reader?.toolName;
    if (typeof toolName !== 'string' || toolName.trim().length === 0) {
      add(field('toolName'), 'required');
    } else if (toolName.length > maxReaderToolName || controlCharacters.test(toolName) || readTools.has(toolName)) {
      add(field('toolName'), 'invalid');
    } else if (!stored?.tools.has(toolName)) {
      add(field('toolName'), 'not-found');
    }
    if (typeof toolName === 'string') {
      readTools.add(toolName);
    }

    const classification = reader?.maxClassification;
    if (classification === null || classification === undefined) {
      add(field('maxClassification'), 'required');
    } else if (!classifications.includes(classification)) {
      add(field('maxClassification'), 'invalid');
    }

    const priority = reader?.priority ?? 0;
    if (!Number.isInteger(priority) || priority < readerPriority.min || priority > readerPriority.max) {
      add(field('priority'), 'invalid');
    }
  });
}

/** Compares two names by their characters, as the server orders them. */
function compareOrdinal(left: string, right: string): number {
  return left < right ? -1 : left > right ? 1 : 0;
}

/**
 * `organization` needs a credential of the organization; `personal` is the forwarded token of the
 * person a run acts for.
 */
function fitsHeadlessUse(
  headlessUse: McpHeadlessUse,
  authMode: McpAuthMode,
  connectionScope: McpConnectionScope = 'organization',
  customModes: readonly McpCustomAuthMode[] = []
): boolean {
  const custom = customModes.find(item => item.mode === authMode);
  const personal = custom ? custom.ownership === 'person' : authMode === 'forward-user-token' || (authMode === 'oauth' && connectionScope === 'user');
  return headlessUse === 'never'
    || (headlessUse === 'organization' && !personal)
    || (headlessUse === 'personal' && personal);
}

/** Whose credential an authentication mode the application registered sends; null for a built-in mode. */
function customOwnership(scenario: NhAssistantMockScenario, authMode: McpAuthMode): McpCustomAuthMode['ownership'] | null {
  return scenario.admin?.mcpAuthModes?.find(item => item.mode === authMode)?.ownership ?? null;
}

/** A body the server can read as a server at all; its fields are checked one by one afterwards. */
function isServerInput(input: McpServerInput | undefined): input is McpServerInput {
  return !!input && typeof input === 'object' && typeof input.isEnabled === 'boolean';
}

/**
 * The field errors of a server's own fields, as the server reports them: `id` (invalid, too-long),
 * `displayName` (required, too-long), `url` (required, invalid, too-long), `authMode`, `headerName`,
 * `transport`, `headlessUse` and `elicitationWaitMinutes` (invalid) and `requiredPolicy` (invalid,
 * not-found).
 */
function checkServerFields(
  input: McpServerInput,
  stored: StoredServer | null,
  policies: readonly string[] | undefined,
  add: AddFieldError,
  customModes: readonly McpCustomAuthMode[]
): void {
  if (typeof input.id !== 'string' || (stored === null && !mockDashCase.test(input.id))) {
    add('id', 'invalid');
  } else if (input.id.length > maxServerId) {
    add('id', 'too-long');
  }

  if (typeof input.displayName !== 'string' || input.displayName.trim().length === 0) {
    add('displayName', 'required');
  } else if (input.displayName.length > maxDisplayName) {
    add('displayName', 'too-long');
  }

  if (typeof input.url !== 'string' || input.url.trim().length === 0) {
    add('url', 'required');
  } else if (input.url.length > maxUrl) {
    add('url', 'too-long');
  } else if (!allowedServerUrl(input.url)) {
    add('url', 'invalid');
  }

  if (!authModes.includes(input.authMode) && !customModes.some(item => item.mode === input.authMode)) {
    add('authMode', 'invalid');
  }
  const header = input.headerName?.trim() ?? '';
  if (input.authMode === 'api-key' && header.length > 0 && !headerName.test(header)) {
    add('headerName', 'invalid');
  }
  if (input.transport !== undefined && input.transport !== null && !transports.includes(input.transport)) {
    add('transport', 'invalid');
  }
  const wait = input.elicitationWaitMinutes;
  if (wait !== undefined && wait !== null &&
    (!Number.isInteger(wait) || wait < minElicitationWaitMinutes || wait > maxElicitationWaitMinutes)) {
    add('elicitationWaitMinutes', 'invalid');
  }

  // An omitted headless use or connection scope keeps the stored value, as on the server.
  const headlessUse = input.headlessUse ?? stored?.server.headlessUse ?? 'never';
  const connectionScope = input.connectionScope ?? stored?.server.connectionScope ?? 'organization';
  if (!headlessUses.includes(headlessUse) || !fitsHeadlessUse(headlessUse, input.authMode, connectionScope, customModes)) {
    add('headlessUse', 'invalid');
  }

  const policy = input.requiredPolicy;
  if (policy !== null && policy !== undefined) {
    if (typeof policy !== 'string' || policy.trim().length === 0 || policy.length > maxPolicy) {
      add('requiredPolicy', 'invalid');
    } else if (policies !== undefined && !policies.includes(policy)) {
      add('requiredPolicy', 'not-found');
    }
  }
}

function allowedServerUrl(value: string): boolean {
  try {
    const url = new URL(value);
    return url.protocol === 'https:' || (url.protocol === 'http:' && url.hostname === 'localhost');
  } catch {
    return false;
  }
}

function toTool({ inputSchemaHash, ...tool }: McpTool & { inputSchemaHash: string }): McpTool {
  return { ...tool, awaitingSync: tool.awaitingSync === true };
}

function toTools(stored: StoredServer): McpTool[] {
  return [...stored.tools.values()].map(toTool);
}

function kebab(value: string): string {
  return value
    .replace(/([a-z0-9])([A-Z])/g, '$1-$2')
    .replace(/[^A-Za-z0-9]+/g, '-')
    .replace(/^-+|-+$/g, '')
    .toLowerCase();
}
