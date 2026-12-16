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
}

/** The longest id of a connection, shared with the MCP servers. */
export const NH_ASSISTANT_HTTP_CONNECTION_MAX_ID = 40;

/** The tool ids of HTTP connections, for an agent's tool selectors and grants. */
export const NH_ASSISTANT_HTTP_TOOL_IDS = ['http.get', 'http.send'] as const;
