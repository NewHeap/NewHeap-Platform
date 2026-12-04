import { EnvironmentProviders, Injectable, inject, makeEnvironmentProviders, signal } from '@angular/core';
import { Title } from '@angular/platform-browser';
import { Router } from '@angular/router';
import {
  ClientContext,
  NH_ASSISTANT_ICONS,
  NhAssistantAccessPolicy,
  NhAssistantClientToolHandler,
  NhAssistantConfig,
  NhAssistantIconName,
  NhAssistantPushConfig,
  provideNhAssistant,
  provideNhAssistantClientTools,
  provideNhAssistantToolResultRenderers
} from '@newheap/platform-ai-chat';
import { nhAssistantModalTool, nhAssistantNavigateTool } from '@newheap/platform-ai-chat/client-tools';
import { TranslateService } from '@ngx-translate/core';
import { ProjectTaskViewModel, SampleAuthService } from 'sample-project-management-common';
import { Observable, map } from 'rxjs';
import { SampleProjectSearchResultComponent } from './sample-project-search-result.component';

/** Application permission that grants the assistant, matching the API access policy. */
export const SAMPLE_ASSISTANT_PERMISSION = 'app.assistant.access';

/**
 * Shows the assistant only to users with the assistant permission. It re-evaluates when
 * the signed-in user changes, so the launcher disappears after sign-out.
 */
@Injectable()
export class SampleAssistantAccessPolicy implements NhAssistantAccessPolicy {
  private readonly authService = inject(SampleAuthService);

  canUse(): Observable<boolean> {
    return this.authService.authSubject.pipe(
      map(() => this.authService.isOnePermissionGranted([SAMPLE_ASSISTANT_PERMISSION]))
    );
  }
}

/** Phosphor icons from the sample's icon library for every assistant control. */
export const SAMPLE_ASSISTANT_ICONS: Record<NhAssistantIconName, string> = {
  assistant: 'ph ph-sparkle',
  close: 'ph ph-x',
  send: 'ph ph-paper-plane-right',
  stop: 'ph ph-stop',
  plus: 'ph ph-plus',
  list: 'ph ph-chats',
  trash: 'ph ph-trash',
  tool: 'ph ph-wrench',
  check: 'ph ph-check-circle',
  x: 'ph ph-x-circle',
  warning: 'ph ph-warning',
  'chevron-down': 'ph ph-caret-down',
  clock: 'ph ph-clock',
  settings: 'ph ph-sliders-horizontal',
  admin: 'ph ph-shield-check',
  edit: 'ph ph-pencil-simple',
  refresh: 'ph ph-arrows-clockwise',
  link: 'ph ph-plugs-connected',
  page: 'ph ph-file-text',
  users: 'ph ph-users',
  copy: 'ph ph-copy',
  bell: 'ph ph-bell',
  leave: 'ph ph-sign-out',
  // SPM-305: the composer's attach control and the files of a message.
  attach: 'ph ph-paperclip',
  file: 'ph ph-file',
  // The parts of an agent that an agent package locks show read-only with a lock.
  lock: 'ph ph-lock-simple',
  // SPM-403: the thumbs below a finished answer of the assistant.
  'thumb-up': 'ph ph-thumbs-up',
  'thumb-down': 'ph ph-thumbs-down'
};

/** The bearer token of the NewHeap session; runs in the assistant's injection context. */
export function sampleAssistantAccessToken(): string | null {
  return inject(SampleAuthService).getAuthorization()?.token || null;
}

/**
 * The active division of the session, which the API's access policy and the project tools need,
 * like the `X-NH-ActiveDivisionId` header that the NewHeap HTTP interceptor adds to other calls.
 */
export function sampleAssistantRequestHeaders(): Record<string, string> | null {
  const divisionId = inject(SampleAuthService).getAuthorization()?.activeDivision?.id;
  return divisionId ? { 'X-NH-ActiveDivisionId': divisionId } : null;
}

/**
 * The active division for the live-update hub. Browsers send no custom headers with WebSockets, so
 * the division travels as `divisionId`, which the NewHeap JWT handler copies to
 * `X-NH-ActiveDivisionId` on `/hub` paths before the hub's access policy runs.
 */
export function sampleAssistantHubQueryParameters(): Record<string, string> | null {
  const divisionId = inject(SampleAuthService).getAuthorization()?.activeDivision?.id;
  return divisionId ? { divisionId } : null;
}

/** Separates the portal's browser UI pointers by account; no token or page hints are stored. */
export function sampleAssistantStateScope(): string | null {
  const userId = inject(SampleAuthService).getAuthorization()?.user?.id;
  return userId ? `sample-portal:${userId}` : null;
}

/**
 * SPM-263: the session's changes, such as a renewed token. The API reports
 * `collaboration.hubAuthenticationRefresh`, so the open live connection presents a renewed token of
 * the same account instead of closing when its old one expires; an account switch restarts it.
 */
export function sampleAssistantAccessTokenChanges(): Observable<unknown> {
  return inject(SampleAuthService).authSubject;
}

/**
 * What the user has open. Pages that show an entity set it while they are active, for
 * example a project page with `{ type: 'project', id: 'PRJ-ALPHA' }`, and clear it when
 * they close.
 */
@Injectable({ providedIn: 'root' })
export class SampleAssistantPageContext {
  private readonly current = signal<ClientContext | null>(null);

  readonly value = this.current.asReadonly();

  set(context: ClientContext): void {
    this.current.set(context);
  }

  clear(): void {
    this.current.set(null);
  }
}

/**
 * Page context for each message: the entity page the user has open, otherwise the route
 * and title. Runs in the assistant's injection context. It only describes the screen;
 * the API still authorizes every tool call.
 */
export function sampleAssistantPageContext(): ClientContext | null {
  const page = inject(SampleAssistantPageContext).value();
  if (page) {
    return page;
  }

  return { route: inject(Router).url, title: inject(Title).getTitle() };
}

/**
 * Web Push for the portal. `angular.json` copies the bundled worker from
 * `@newheap/platform-ai-chat/push` to `/nh-assistant/`; the worker gets its own scope there and
 * opens the portal when a notification is clicked while no portal window is open. A notification of
 * alerts opens the portal's Alerts page (SPM-392), the server's `NewHeap:AI:Assistant:Alerts:ListUrl`.
 */
export const SAMPLE_ASSISTANT_PUSH: NhAssistantPushConfig = {
  serviceWorkerUrl: '/nh-assistant/nh-assistant-push-worker.js',
  openUrl: '/management',
  alertsUrl: '/management/alerts'
};

/** An id as the API writes it; anything else never reaches a route or a form. */
const idPattern = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

function isId(value: unknown): value is string {
  return typeof value === 'string' && idPattern.test(value);
}

/**
 * SPM-400: the handlers of the client tools the API declares in `SampleClientToolsComposition`. They run
 * in this browser when the person's own turn calls them. `sample-ui.open-project` opens the project on
 * the portal's project page, which the portal allows for a project id only. `sample-ui.create-task`
 * opens the create-task form prefilled, loaded on first use; the person saves it through
 * `POST project-tasks`, and the assistant learns whether they saved, cancelled or closed it, with the
 * new task's id.
 */
export const SAMPLE_CLIENT_TOOLS: NhAssistantClientToolHandler[] = [
  nhAssistantNavigateTool<{ projectId?: unknown }>({
    toolId: 'sample-ui.open-project',
    route: args => isId(args.projectId)
      ? inject(Router).createUrlTree(['/management/intake-reviews'], { queryParams: { project: args.projectId } })
      : null
  }),
  nhAssistantModalTool<{ projectId?: unknown; title?: unknown }, ProjectTaskViewModel>({
    toolId: 'sample-ui.create-task',
    loadComponent: () => import('../project-task-create-modal/project-task-create-modal.component')
      .then(module => module.ProjectTaskCreateModalComponent),
    accepts: args => isId(args.projectId),
    options: () => ({ title: inject(TranslateService).instant('project-task.modal-title'), modalClasses: 'large' }),
    inputs: args => ({
      prefill: { projectId: args.projectId, title: typeof args.title === 'string' ? args.title : '' }
    }),
    resultId: task => task.id
  })
];

/** The project search of the API, whose result card the portal renders itself. */
export const SAMPLE_PROJECT_SEARCH_TOOL_ID = 'projects.search';

/**
 * Registers the assistant for the management portal: the `/api/assistant` endpoints, the
 * NewHeap session token and active division, the page context, the permission-based access
 * policy, live updates over WebSockets through the `/hub/assistant` hub the server reports, Web
 * Push, the sample icons, the handlers of the API's client tools (SPM-400) and the portal's renderer of
 * the project search's result card.
 */
export function provideSampleAssistant(overrides: Partial<NhAssistantConfig> = {}): EnvironmentProviders {
  return makeEnvironmentProviders([
    provideNhAssistant({
      apiBaseUrl: '/api/assistant',
      getAccessToken: sampleAssistantAccessToken,
      accessTokenChanges: sampleAssistantAccessTokenChanges,
      getRequestHeaders: sampleAssistantRequestHeaders,
      getHubQueryParameters: sampleAssistantHubQueryParameters,
      getPageContext: sampleAssistantPageContext,
      screenshots: true,
      getStateScope: sampleAssistantStateScope,
      accessPolicy: SampleAssistantAccessPolicy,
      // The development proxy serves the API below /api, like the background operation hub.
      hubBaseUrl: '/api',
      push: SAMPLE_ASSISTANT_PUSH,
      ...overrides
    }),
    provideNhAssistantClientTools(...SAMPLE_CLIENT_TOOLS),
    { provide: NH_ASSISTANT_ICONS, useValue: SAMPLE_ASSISTANT_ICONS },
    // SPM-248: the portal renders the result card of the project search with its own component; the
    // cards of other tools, such as the project read, use the default card of the assistant.
    provideNhAssistantToolResultRenderers({ toolId: SAMPLE_PROJECT_SEARCH_TOOL_ID, component: SampleProjectSearchResultComponent })
  ]);
}
