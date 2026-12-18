/**
 * The named HTTP connections of the governed HTTP tools `http.get` and `http.send` (AO-8), as
 * `admin/http-connections` returns them. Present only when the application registered them with
 * `AddHttpConnections`; otherwise the routes answer `404`. A connection never carries its secret, only
 * whether one is stored (`hasSecret`) or the reference that names it.
 */
export interface HttpConnection {
  /** The connection's dash-case name, which the tools take as `connection`. */
  id: string;
  displayName: string;
  /** The base address; every path a tool sends stays below it. */
  url: string;
  /** One of the modes `HttpConnectionSettings.authModes` lists. */
  authMode: string;
  /** The header of `api-key`. */
  headerName: string | null;
  hasSecret: boolean;
  isEnabled: boolean;
  createdAt: string;
  updatedAt: string;
  /** The user name of `basic`. */
  userName?: string | null;
  /** A reference to the secret instead of a stored one, such as `config:orders-api-key`. */
  secretReference?: string | null;
  /** The name of a configured client certificate for mutual TLS. */
  clientCertificateReference?: string | null;
  /** When an administrator last tested the connection. */
  lastTestAt?: string | null;
  /** The failure code of that test; `null` when it succeeded. */
  lastTestCode?: string | null;
  /** Whether the code still allows the connection's mode; the tools refuse it otherwise. */
  authModeAllowed?: boolean;
  /**
   * Whether an administrator gave the connection a send tool of its own, `http.send.{id}` (AO-15), next to the
   * generic `http.send`.
   */
  ownSendTool?: boolean;
  /**
   * Whether every proposal of the connection's own send tool is decided on its own; while the code does not let a
   * connection drop that, each one is, whatever is stored.
   */
  ownSendToolRequiresIndividualDecision?: boolean;
  /** The id of the connection's own send tool while it is offered; `null` otherwise. */
  ownSendToolId?: string | null;
}

/**
 * A connection as an administrator saves it. `secret`, `secretReference` and `userName`: omitted or `null`
 * keeps the stored value, `''` clears it. The secret is write-only.
 */
export interface HttpConnectionInput {
  id: string;
  displayName: string;
  url: string;
  authMode: string;
  headerName?: string | null;
  secret?: string | null;
  secretReference?: string | null;
  userName?: string | null;
  clientCertificateReference?: string | null;
  isEnabled: boolean;
  /**
   * A send tool of its own, `http.send.{id}` (AO-15), only where `HttpConnectionSettings.sendToolPerConnectionAllowed`;
   * omitted or `null` keeps the stored setting, off for a new connection.
   */
  ownSendTool?: boolean | null;
  /**
   * Whether every proposal of the connection's own send tool is decided on its own; `false` only where
   * `HttpConnectionSettings.sendToolWithoutIndividualDecisionAllowed`. Omitted or `null` keeps the stored setting,
   * `true` for a new connection.
   */
  ownSendToolRequiresIndividualDecision?: boolean | null;
}

/**
 * The outcome of a connection test, a `GET` of the base address: `ok` when the server answered without
 * refusing the credential, otherwise the code; the status the server answered with.
 */
export interface HttpConnectionTestResult {
  ok: boolean;
  code: string | null;
  status: number | null;
}

/** What the code and the configuration allow for HTTP connections. */
export interface HttpConnectionSettings {
  /** The authentication modes administrators may choose. */
  authModes: string[];
  /** The hosts and `*.` patterns a base address may use; empty allows none. */
  allowedHosts: string[];
  /** Whether `http.send` is registered next to `http.get`. */
  sendEnabled: boolean;
  maxResponseBytes: number;
  maxRequestBytes: number;
  requestTimeoutSeconds: number;
  /** Whether a connection may have a send tool of its own, `http.send.{id}` (AO-15). */
  sendToolPerConnectionAllowed?: boolean;
  /** Whether the proposals of a connection's own send tool may be decided together (AO-15). */
  sendToolWithoutIndividualDecisionAllowed?: boolean;
  /**
   * Whether a host that resolves into a private network is refused when a request is sent (AO-17), with
   * `assistant-http-private-network-blocked`; on unless the installation turned it off. An older server leaves it out.
   */
  privateNetworksBlocked?: boolean;
  /** The private hosts the application's code still allows while private networks are blocked. */
  allowedPrivateHosts?: string[];
  /**
   * Whether the application's code registered a host source (AO-24) that allows hosts its own data names next to
   * `allowedHosts`, read per call; such hosts are not listed here.
   */
  hostSource?: boolean;
}

/** The longest id of a connection, shared with the MCP servers. */
export const NH_ASSISTANT_HTTP_CONNECTION_MAX_ID = 40;

/** The tool ids of HTTP connections, for an agent's tool selectors and grants. */
export const NH_ASSISTANT_HTTP_TOOL_IDS = ['http.get', 'http.send'] as const;

/**
 * The prefix of the send tools of single connections (AO-15), `http.send.{id}`; `http.send.*` selects all of them in
 * an agent's tool selectors and grants, never the generic `http.send`.
 */
export const NH_ASSISTANT_HTTP_SEND_TOOL_PREFIX = 'http.send.';
