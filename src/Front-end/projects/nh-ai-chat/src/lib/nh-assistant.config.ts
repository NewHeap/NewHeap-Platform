import { InjectionToken, Type } from '@angular/core';
import { Observable } from 'rxjs';
import { ClientContext } from './models/assistant-api.models';

/** Decides whether the current user may see and use the assistant. */
export interface NhAssistantAccessPolicy {
  canUse(): boolean | Observable<boolean>;
}

export interface NhAssistantConfig {
  /** Optional host-owned transcription transport. Recording never sends a chat message automatically. */
  dictation?: {
    /** Optional access/capability check before the browser requests microphone permission. */
    isAvailable?: (signal: AbortSignal) => Promise<boolean>;
    transcribe: (request: NhAssistantDictationRequest) => Promise<string>;
  };
  /** Base URL of the assistant endpoints, for example `environment.api.baseUrl + '/assistant'`. */
  apiBaseUrl: string;
  /**
   * Returns the caller's bearer token, or null when the request should be anonymous. It runs
   * in the injection context of the assistant scope before every request, so it may call
   * `inject(...)`, for example `() => inject(MyAuthService).getAuthorization()?.token ?? null`.
   */
  getAccessToken: () => string | null | Promise<string | null>;
  /**
   * Emits when the token `getAccessToken` returns may have changed, for example when the session
   * renewed it: `() => inject(MyAuthService).authSubject`. Runs once in the assistant's injection
   * context. While the server's hub accepts authentication refresh (`GET status` reports
   * `collaboration.hubAuthenticationRefresh`, ASP.NET Core 11 with
   * `NewHeap:AI:Assistant:HubAuthenticationRefresh`) and `@microsoft/signalr` 11 is installed, the open
   * live connection then presents the new token instead of closing when its old one expires. It skips
   * a token of another state scope (`getStateScope`), such as after an account switch, which restarts
   * the connection as before; a refresh the server refuses restarts the connection and reloads
   * snapshots. Default: none, so the connection closes on expiry and reconnects.
   */
  accessTokenChanges?: () => Observable<unknown>;
  /**
   * Returns extra headers for every assistant request, for example the NewHeap active division:
   * `() => ({ 'X-NH-ActiveDivisionId': inject(MyAuthService).getAuthorization()?.activeDivision?.id ?? '' })`.
   * Runs in the assistant's injection context before every request, like `getAccessToken`, and
   * when the live-update connection starts. `Authorization`, `Accept`, `Accept-Language` and
   * `Content-Type` stay under the library's control, and empty values are left out. Browsers send
   * no custom headers with the WebSocket and server-sent event transports of the live connection;
   * pass what the hub needs with `getHubQueryParameters`. Default: none.
   */
  getRequestHeaders?: () => Record<string, string> | null | Promise<Record<string, string> | null>;
  /**
   * Returns query parameters for the live-update hub URL: the values the hub needs that browsers
   * cannot send as headers, because the WebSocket and server-sent event transports carry none.
   * Without them a hub that requires such a value refuses those transports and the connection
   * falls back to long polling. For example the NewHeap active division, which the platform's JWT
   * handler copies from `divisionId` to `X-NH-ActiveDivisionId` on `/hub` paths:
   * `() => ({ divisionId: inject(MyAuthService).getAuthorization()?.activeDivision?.id ?? '' })`.
   * Runs in the assistant's injection context each time the connection starts. `access_token`,
   * `id` and `negotiateVersion` stay under the control of the library and SignalR, empty values
   * are left out and a failing getter only leaves the parameters out. Never return a secret: URLs
   * appear in server and proxy logs. Default: none.
   */
  getHubQueryParameters?: () => Record<string, string> | null | Promise<Record<string, string> | null>;
  /**
   * Returns what the user has open, sent with each message as untrusted page context.
   * Runs in the assistant's injection context when the panel opens and before every
   * message, like `getAccessToken`. The library validates and truncates the result; a
   * failing getter or an invalid shape only leaves the context out. Default: none.
   */
  getPageContext?: () => ClientContext | null | Promise<ClientContext | null>;
  /**
   * Offers a one-off image of the visible application page when the agent accepts PNG uploads.
   * Default false. Also lets the AI request capture in this client's message turn.
   * The user consents before capture and reviews locally. Confirming an AI-requested image
   * uploads and sends it as a separate follow-up without sending or clearing the composer draft.
   * A manually opened screenshot remains an attachment for the next message.
   * html2canvas loads only after consent. Mark private content with
   * `data-nh-assistant-screenshot-exclude`; password fields and assistant panels are excluded.
   */
  screenshots?: boolean;
  /**
   * Stable, non-secret identity for browser UI state (for example a user id plus tenant id).
   * Runs in the assistant injection context. Return null on sign-out. Without this callback
   * the assistant keeps UI state in memory only. Never return an access token.
   */
  getStateScope?: () => string | null | Promise<string | null>;
  /** Injectable access policy. Default: always allowed. */
  accessPolicy?: Type<NhAssistantAccessPolicy>;
  /** Agent selected when the user has not chosen one. Default: the first agent the server lists. */
  defaultAgentId?: string;
  /** `'bundled'` merges the library's `en` and `nl` texts into `TranslateService`; `'host'` leaves translations to the host. Default `'bundled'`. */
  translations?: 'bundled' | 'host';
  /**
   * Router link of the host's assistant administration page. The panel shows a link to it
   * only when the server reports `canAdminister`. Default: no link.
   */
  adminRoute?: string | any[];
  /** Renders assistant text as sanitized Markdown. Default `{ enabled: true }`. */
  markdown?: {
    enabled: boolean;
    /**
     * Set one `utm_source` on HTTP(S) and root-relative links in assistant Markdown.
     * Omit or leave blank to preserve the original links. Use a public application name.
     */
    utmSource?: string;
  };
  /**
   * Live updates of shared and parallel conversations through the server's SignalR hub, which
   * `GET status` reports. Uses `@microsoft/signalr`, loaded on first use. Default `true`; when off
   * or unavailable the assistant reloads snapshots instead.
   */
  liveUpdates?: boolean;
  /**
   * Base the server's hub path is appended to, for example `'/api'` when a proxy serves the API
   * below a prefix, as for the NewHeap background operation hub. Default: the origin of `apiBaseUrl`.
   */
  hubBaseUrl?: string;
  /**
   * Web Push notifications for people who are away. Copy the bundled worker from
   * `node_modules/@newheap/platform-ai-chat/push` into the application's assets and point
   * `serviceWorkerUrl` to it. Without this setting the assistant never subscribes the browser.
   */
  push?: NhAssistantPushConfig;
  /**
   * Builds the invitation link an owner copies. Default: the current page with
   * `#nh-assistant-join=<conversationId>.<token>`; the panel joins when the page opens with it.
   */
  buildShareLink?: (conversationId: string, token: string) => string;
  /**
   * Replaces the server's links to subjects, which come from the link template of the subject type
   * (`AddSubjectType(...).OpenAt("/projects/{id}")`), with the host's own routes, per subject type:
   * for example `{ project: subject => ['/projects', subject.id] }`. Return router commands or a URL
   * within the application, `null` to show no link, or `undefined` to keep the server's link.
   * Runs in the assistant's injection context. Default: the server's links.
   */
  subjectLinks?: Record<string, NhAssistantSubjectLinkBuilder>;
  /**
   * How MCP authorizations open. `popup` (default) opens a window from the click and stays on the
   * page. `redirect` sends the page to the authorization server and back to `mcpConnectReturnUrl`,
   * where the assistant completes the connection; its origin must be in
   * `NewHeap:AI:Assistant:Mcp:OAuth:ReturnOrigins`.
   */
  mcpConnectMode?: 'popup' | 'redirect';
  /** The page a redirect-mode authorization returns to. Default: the current address without its fragment. */
  mcpConnectReturnUrl?: () => string;
}

/** A recording with the conversation and page context captured before microphone access. */
export interface NhAssistantDictationRequest {
  audio: Blob;
  requestId: string;
  conversationId: string | null;
  pageContext: ClientContext | null;
  signal: AbortSignal;
}

/** A subject an agent works on, by its type and id. */
export interface NhAssistantSubjectRef {
  type: string;
  id: string;
}

/**
 * Builds the link to one subject in the host application: router commands such as
 * `['/projects', subject.id]`, a URL such as `/projects/7`, `null` for no link, or `undefined` to keep
 * the server's link.
 */
export type NhAssistantSubjectLinkBuilder = (subject: NhAssistantSubjectRef) => readonly unknown[] | string | null | undefined;

export interface NhAssistantPushConfig {
  /** URL of the bundled worker, for example `/nh-assistant/nh-assistant-push-worker.js`. */
  serviceWorkerUrl: string;
  /**
   * Scope of the worker. Default: the worker's folder. Keep it apart from an application service
   * worker; the assistant worker only shows notifications and never controls pages.
   */
  scope?: string;
  /** Page a notification opens when no window of the application is open. Default `/`. */
  openUrl?: string;
  /**
   * The host's alert list, which a click on a notification of alerts opens, such as `/alerts`; keep it
   * in line with the server's `NewHeap:AI:Assistant:Alerts:ListUrl`. Default: `openUrl`.
   */
  alertsUrl?: string;
  /** Icon URL of the notifications. */
  icon?: string;
}

export const NH_ASSISTANT_CONFIG = new InjectionToken<NhAssistantConfig>('NH_ASSISTANT_CONFIG');

export const NH_ASSISTANT_ACCESS_POLICY = new InjectionToken<NhAssistantAccessPolicy>('NH_ASSISTANT_ACCESS_POLICY');

/** The `fetch` function type the assistant client uses. */
export type NhAssistantFetch = (input: string, init: RequestInit) => Promise<Response>;

/**
 * Transport used by the assistant client. It is deliberately independent of the host's
 * `HttpClient` and interceptors, because streaming responses need `fetch` and the access
 * token comes from `NhAssistantConfig.getAccessToken`. Tests and the mock API from
 * `@newheap/platform-ai-chat/testing` replace it.
 */
export const NH_ASSISTANT_FETCH = new InjectionToken<NhAssistantFetch>('NH_ASSISTANT_FETCH', {
  providedIn: 'root',
  factory: () => (input: string, init: RequestInit) => globalThis.fetch(input, init)
});

/** One file upload of the assistant client, which reports how much of the body was sent. */
export interface NhAssistantUploadRequest {
  url: string;
  /** The request headers; never `Content-Type`, which the browser sets with the multipart boundary. */
  headers: Record<string, string>;
  body: FormData;
  signal: AbortSignal;
  /** Called while the body is sent, with the bytes sent so far and the total. */
  onProgress: (loaded: number, total: number) => void;
}

/** Sends an upload and resolves with the server's response; rejects when the request did not reach the server. */
export type NhAssistantUpload = (request: NhAssistantUploadRequest) => Promise<Response>;

/**
 * Sends the uploads of the assistant client. The default uses `XMLHttpRequest`, because `fetch` does
 * not report upload progress. The mock API from `@newheap/platform-ai-chat/testing` replaces it.
 */
export const NH_ASSISTANT_UPLOAD = new InjectionToken<NhAssistantUpload>('NH_ASSISTANT_UPLOAD', {
  providedIn: 'root',
  factory: () => nhAssistantXhrUpload
});

/** The default upload: `XMLHttpRequest` with upload progress, answered as a `Response`. */
export function nhAssistantXhrUpload(request: NhAssistantUploadRequest): Promise<Response> {
  return new Promise<Response>((resolve, reject) => {
    if (request.signal.aborted) {
      reject(new DOMException('The upload was aborted.', 'AbortError'));
      return;
    }

    const xhr = new XMLHttpRequest();
    const abort = () => xhr.abort();
    request.signal.addEventListener('abort', abort, { once: true });
    const finish = () => request.signal.removeEventListener('abort', abort);

    xhr.open('POST', request.url);
    for (const [name, value] of Object.entries(request.headers)) {
      xhr.setRequestHeader(name, value);
    }
    xhr.upload.onprogress = event => {
      if (event.lengthComputable) {
        request.onProgress(event.loaded, event.total);
      }
    };
    xhr.onload = () => {
      finish();
      const contentType = xhr.getResponseHeader('content-type');
      resolve(new Response(xhr.status === 204 ? null : xhr.responseText, {
        status: xhr.status,
        headers: contentType ? { 'content-type': contentType } : {}
      }));
    };
    xhr.onerror = () => {
      finish();
      reject(new TypeError('The upload did not reach the server.'));
    };
    xhr.onabort = () => {
      finish();
      reject(new DOMException('The upload was aborted.', 'AbortError'));
    };
    xhr.send(request.body);
  });
}

/** Default policy: every user who can reach the host may use the assistant. */
export class NhAssistantAllowAllAccessPolicy implements NhAssistantAccessPolicy {
  canUse(): boolean {
    return true;
  }
}
