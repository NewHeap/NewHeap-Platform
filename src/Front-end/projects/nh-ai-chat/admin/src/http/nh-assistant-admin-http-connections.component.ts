import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { TranslatePipe } from '@ngx-translate/core';
import { Subscription, forkJoin } from 'rxjs';
import {
  HttpConnection,
  HttpConnectionSettings,
  HttpConnectionTestResult,
  NhAssistantAdminApiService,
  NhAssistantApiError,
  NhAssistantError,
  ɵnhAssistantCodeKeys as nhAssistantCodeKeys,
  ɵnhAssistantErrorKeys as nhAssistantErrorKeys,
  ɵNhAssistantIconComponent as NhAssistantIconComponent,
  ɵNhAssistantTokensDirective as NhAssistantTokensDirective,
  ɵNhAssistantTranslatePipe as NhAssistantTranslatePipe,
  ɵtoNhAssistantError as toNhAssistantError
} from '@newheap/platform-ai-chat';
import { readMayChangeAgentRights } from '../agents/agent-rights';
import { NhAssistantAgentRightsHintComponent } from '../agents/nh-assistant-agent-rights-hint.component';
import { NhAssistantAdminHttpConnectionEditorComponent } from './nh-assistant-admin-http-connection-editor.component';
import { startNhAssistantAdminTranslations } from '../i18n/nh-assistant-admin-translations';

/** Result of the latest test per connection. */
interface TestState {
  running: boolean;
  result: HttpConnectionTestResult | null;
}

let nextId = 0;

/**
 * The named HTTP connections of the governed tools `http.get` and `http.send` (AO-8), next to the MCP servers
 * under "Tools & connections": list, create, edit, test with the harmless request `GET` of the base address, and
 * remove. A connection with a send tool of its own (AO-15) shows the tool's id, and whether its requests are decided
 * together. Shown only when the server has them (`AddHttpConnections`); a server without them answers `404`, and
 * the section stays out. Secrets are entered only in the editor and never shown again. A connection decides what
 * agents with the HTTP tools can reach, so a person without the agent rights policy adds none and changes none.
 */
@Component({
  selector: 'nh-assistant-admin-http-connections',
  standalone: true,
  hostDirectives: [NhAssistantTokensDirective],
  imports: [DatePipe, TranslatePipe, NhAssistantTranslatePipe, NhAssistantIconComponent, NhAssistantAgentRightsHintComponent, NhAssistantAdminHttpConnectionEditorComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './nh-assistant-admin-http-connections.component.html',
  styleUrl: '../nh-assistant-admin-shared.scss'
})
export class NhAssistantAdminHttpConnectionsComponent {
  private readonly admin = inject(NhAssistantAdminApiService);
  private subscription?: Subscription;
  private readonly actions = new Subscription();

  readonly id = `nh-assistant-admin-http-${nextId++}`;
  readonly mayChangeRights = readMayChangeAgentRights();
  readonly loading = signal(true);
  readonly loadFailed = signal(false);
  /** `false` while the server has no HTTP connections: the section stays out. */
  readonly available = signal(false);
  readonly settings = signal<HttpConnectionSettings | null>(null);
  readonly connections = signal<HttpConnection[]>([]);
  /** `undefined`: list; `null`: new connection; a connection: editing that one. */
  readonly editing = signal<HttpConnection | null | undefined>(undefined);
  readonly tests = signal<Record<string, TestState>>({});
  readonly confirmingDelete = signal<string | null>(null);
  readonly error = signal<NhAssistantError | null>(null);
  readonly errorKeys = computed(() => nhAssistantErrorKeys(this.error()));

  constructor() {
    startNhAssistantAdminTranslations();
    inject(DestroyRef).onDestroy(() => {
      this.subscription?.unsubscribe();
      this.actions.unsubscribe();
    });
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.loadFailed.set(false);
    this.subscription?.unsubscribe();
    this.subscription = forkJoin({ settings: this.admin.getHttpConnectionSettings(), connections: this.admin.getHttpConnections() }).subscribe({
      next: ({ settings, connections }) => {
        this.settings.set(settings);
        this.connections.set(connections);
        this.available.set(true);
        this.loading.set(false);
      },
      error: (error: unknown) => {
        this.loading.set(false);
        // A server without HTTP connections has no such routes: the section stays out.
        if (error instanceof NhAssistantApiError && error.status === 404) {
          this.available.set(false);
          return;
        }
        this.available.set(true);
        this.loadFailed.set(true);
      }
    });
  }

  create(): void {
    this.error.set(null);
    this.editing.set(null);
  }

  edit(connection: HttpConnection): void {
    this.error.set(null);
    this.editing.set(connection);
  }

  onSaved(connection: HttpConnection): void {
    this.connections.update(connections => connections.some(item => item.id === connection.id)
      ? connections.map(item => item.id === connection.id ? connection : item)
      : [...connections, connection].sort((left, right) => left.id.localeCompare(right.id)));
    this.editing.set(undefined);
  }

  test(connection: HttpConnection): void {
    this.setTest(connection.id, { running: true, result: null });
    this.actions.add(this.admin.testHttpConnection(connection.id).subscribe({
      next: result => {
        this.setTest(connection.id, { running: false, result });
        this.connections.update(connections => connections.map(item => item.id === connection.id
          ? { ...item, lastTestAt: new Date().toISOString(), lastTestCode: result.code }
          : item));
      },
      error: (error: unknown) => {
        const failure = toNhAssistantError(error);
        this.setTest(connection.id, { running: false, result: { ok: false, code: failure.code, status: null } });
      }
    }));
  }

  testState(connectionId: string): TestState | null {
    return this.tests()[connectionId] ?? null;
  }

  codeKeys(code: string | null | undefined): string[] {
    return code ? nhAssistantCodeKeys(code) : ['nh-assistant.errors.generic'];
  }

  /** The label of an authentication mode: the MCP servers' label of a built-in mode, the mode's name otherwise. */
  modeKeys(mode: string): string[] {
    return [`nh-assistant.admin.mcp.auth.${mode}`];
  }

  /** Whether the requests of the connection's own send tool are decided together: stored so and within the code's ceiling. */
  decidedTogether(connection: HttpConnection): boolean {
    return connection.ownSendToolRequiresIndividualDecision === false && this.settings()?.sendToolWithoutIndividualDecisionAllowed === true;
  }

  usesSecret(connection: HttpConnection): boolean {
    return connection.authMode === 'bearer' || connection.authMode === 'api-key' || connection.authMode === 'basic';
  }

  remove(connection: HttpConnection): void {
    this.confirmingDelete.set(null);
    this.error.set(null);
    this.actions.add(this.admin.deleteHttpConnection(connection.id).subscribe({
      complete: () => this.connections.update(connections => connections.filter(item => item.id !== connection.id)),
      error: (error: unknown) => this.error.set(toNhAssistantError(error))
    }));
  }

  private setTest(connectionId: string, state: TestState): void {
    this.tests.update(tests => ({ ...tests, [connectionId]: state }));
  }
}
