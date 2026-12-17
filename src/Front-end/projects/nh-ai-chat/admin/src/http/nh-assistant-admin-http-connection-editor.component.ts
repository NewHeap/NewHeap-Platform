import { ChangeDetectionStrategy, Component, DestroyRef, computed, effect, inject, input, output, signal, untracked } from '@angular/core';
import { TranslatePipe } from '@ngx-translate/core';
import { Subscription } from 'rxjs';
import {
  HttpConnection,
  HttpConnectionInput,
  HttpConnectionSettings,
  NH_ASSISTANT_HTTP_CONNECTION_MAX_ID,
  NH_ASSISTANT_HTTP_SEND_TOOL_PREFIX,
  NhAssistantAdminApiService,
  NhAssistantError,
  ɵnhAssistantErrorKeys as nhAssistantErrorKeys,
  ɵNhAssistantIconComponent as NhAssistantIconComponent,
  ɵNhAssistantTokensDirective as NhAssistantTokensDirective,
  ɵNhAssistantTranslatePipe as NhAssistantTranslatePipe,
  ɵtoNhAssistantError as toNhAssistantError
} from '@newheap/platform-ai-chat';
import { readMayChangeAgentRights } from '../agents/agent-rights';
import { NhAssistantAgentRightsHintComponent } from '../agents/nh-assistant-agent-rights-hint.component';
import { startNhAssistantAdminTranslations } from '../i18n/nh-assistant-admin-translations';

/** The fields of a connection the server reports errors for, as the editor shows them. */
const connectionFields = [
  'id',
  'displayName',
  'url',
  'authMode',
  'headerName',
  'secret',
  'secretReference',
  'userName',
  'clientCertificateReference',
  'ownSendTool',
  'ownSendToolRequiresIndividualDecision'
] as const;

/** The modes that send a stored secret or its reference. */
const secretModes = new Set(['bearer', 'api-key', 'basic']);

const dashCase = /^[a-z0-9]+(?:-[a-z0-9]+)*$/;

let nextId = 0;

/**
 * The editor of one HTTP connection (AO-8): its name, display name, base address on an allowed host,
 * authentication within the modes the code allows, and the secret, which is write-only: a stored secret is never
 * shown again, an empty field keeps it and "Remove secret" clears it. Where the code allows it, the connection gets a
 * send tool of its own, `http.send.{id}` (AO-15), whose requests are decided on their own unless the code lets the
 * administrator drop that; the editor shows those settings only within the code's ceiling and otherwise leaves the
 * stored ones alone. A refused save shows each of the server's field errors at its field. A connection decides what
 * agents with the HTTP tools can reach, so a person without the agent rights policy sees its settings without
 * changing them.
 */
@Component({
  selector: 'nh-assistant-admin-http-connection-editor',
  standalone: true,
  hostDirectives: [NhAssistantTokensDirective],
  imports: [TranslatePipe, NhAssistantTranslatePipe, NhAssistantIconComponent, NhAssistantAgentRightsHintComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './nh-assistant-admin-http-connection-editor.component.html',
  styleUrl: '../nh-assistant-admin-shared.scss'
})
export class NhAssistantAdminHttpConnectionEditorComponent {
  private readonly admin = inject(NhAssistantAdminApiService);
  private subscription?: Subscription;

  /** The connection to edit; `null` for a new one. */
  readonly connection = input<HttpConnection | null>(null);
  /** What the code and the configuration allow. */
  readonly settings = input.required<HttpConnectionSettings>();
  readonly saved = output<HttpConnection>();
  readonly cancelled = output<void>();

  readonly id = `nh-assistant-admin-http-editor-${nextId++}`;
  readonly maxId = NH_ASSISTANT_HTTP_CONNECTION_MAX_ID;
  readonly mayChangeRights = readMayChangeAgentRights();
  readonly connectionId = signal('');
  readonly displayName = signal('');
  readonly url = signal('');
  readonly authMode = signal('');
  readonly headerName = signal('');
  readonly userName = signal('');
  readonly secret = signal('');
  readonly secretReference = signal('');
  readonly clearSecret = signal(false);
  readonly isEnabled = signal(true);
  /** A send tool of its own (AO-15). */
  readonly ownSendTool = signal(false);
  /** Whether every request of the connection's own send tool is decided on its own (AO-15). */
  readonly ownSendToolIndividual = signal(true);
  readonly submitted = signal(false);
  readonly saving = signal(false);
  readonly error = signal<NhAssistantError | null>(null);
  /** Fields the administrator changed since the server refused them. */
  readonly touched = signal<ReadonlySet<string>>(new Set());

  readonly isNew = computed(() => this.connection() === null);
  /** Whether the code lets a connection have a send tool of its own. */
  readonly sendToolAllowed = computed(() => this.settings().sendEnabled && this.settings().sendToolPerConnectionAllowed === true);
  /** Whether the code lets a connection's own send tool drop the individual decision. */
  readonly togetherAllowed = computed(() => this.sendToolAllowed() && this.settings().sendToolWithoutIndividualDecisionAllowed === true);
  /** The id the connection's own send tool gets, or would get with a valid name. */
  readonly sendToolId = computed(() => NH_ASSISTANT_HTTP_SEND_TOOL_PREFIX + (this.connectionId() || '…'));
  /**
   * What the server says about hosts in a private network (AO-17): refused, refused except the hosts the code allows,
   * or reachable; `null` for an older server that does not say.
   */
  readonly privateNetworks = computed((): { kind: 'blocked' | 'except' | 'allowed'; hosts: string } | null => {
    const settings = this.settings();
    if (settings.privateNetworksBlocked === undefined) {
      return null;
    }
    if (!settings.privateNetworksBlocked) {
      return { kind: 'allowed', hosts: '' };
    }
    const hosts = settings.allowedPrivateHosts ?? [];
    return hosts.length > 0 ? { kind: 'except', hosts: hosts.join(', ') } : { kind: 'blocked', hosts: '' };
  });
  readonly usesSecret = computed(() => secretModes.has(this.authMode()));
  /** Whether the connection keeps a stored secret when the secret field stays empty. */
  readonly keepsSecret = computed(() => {
    const current = this.connection();
    return current !== null && current.hasSecret && current.authMode === this.authMode() && !this.clearSecret();
  });
  readonly idInvalid = computed(() => !dashCase.test(this.connectionId()) || this.connectionId().length > this.maxId);
  readonly nameMissing = computed(() => this.displayName().trim().length === 0);
  readonly urlInvalid = computed(() => !isAddress(this.url().trim()));
  readonly secretMissing = computed(() => this.usesSecret()
    && this.secret().length === 0
    && this.secretReference().trim().length === 0
    && !this.keepsSecret()
    && !(this.connection()?.secretReference && this.connection()?.authMode === this.authMode()));
  readonly userNameMissing = computed(() => this.authMode() === 'basic' && this.userName().trim().length === 0);
  readonly valid = computed(() => !this.idInvalid() && !this.nameMissing() && !this.urlInvalid() && !this.secretMissing() && !this.userNameMissing() && this.authMode() !== '');
  readonly errorKeys = computed(() => nhAssistantErrorKeys(this.error()));
  /** The server's first error per field of the refused save, until the administrator changes the field. */
  readonly serverErrors = computed<Readonly<Record<string, string>>>(() => {
    const touched = this.touched();
    const errors: Record<string, string> = {};
    for (const [field, values] of Object.entries(this.error()?.fieldErrors ?? {})) {
      if (values.length > 0 && !touched.has(field)) {
        errors[field] = values[0];
      }
    }
    return errors;
  });
  /** Field errors of fields the editor does not show, listed with the form's error. */
  readonly otherServerErrors = computed(() => Object.entries(this.serverErrors())
    .filter(([field]) => !(connectionFields as readonly string[]).includes(field))
    .map(([field, value]) => ({ field, keys: valueKeys(value) })));

  constructor() {
    startNhAssistantAdminTranslations();
    inject(DestroyRef).onDestroy(() => this.subscription?.unsubscribe());
    effect(() => {
      const connection = this.connection();
      const settings = this.settings();
      untracked(() => this.reset(connection, settings));
    });
  }

  value(event: Event): string {
    return (event.target as HTMLInputElement | HTMLSelectElement).value;
  }

  checked(event: Event): boolean {
    return (event.target as HTMLInputElement).checked;
  }

  touch(field: string): void {
    this.touched.update(touched => new Set([...touched, field]));
  }

  serverInvalid(field: string): boolean {
    return this.serverErrors()[field] !== undefined;
  }

  serverErrorKeys(field: string): string[] {
    const value = this.serverErrors()[field];
    return value ? valueKeys(value) : [];
  }

  errorId(field: string): string {
    return `${this.id}-${field}-error`;
  }

  /** The hint of a field, and its server error when it has one, for `aria-describedby`. */
  describedBy(hintId: string, field: string): string {
    return this.serverInvalid(field) ? `${hintId} ${this.errorId(field)}` : hintId;
  }

  /** The label of an authentication mode: the MCP servers' label of a built-in mode, the mode's name otherwise. */
  modeKeys(mode: string): string[] {
    return [`nh-assistant.admin.mcp.auth.${mode}`];
  }

  save(): void {
    this.submitted.set(true);
    if (!this.valid() || this.saving() || !this.mayChangeRights()) {
      return;
    }

    const current = this.connection();
    const input: HttpConnectionInput = {
      id: this.connectionId(),
      displayName: this.displayName().trim(),
      url: this.url().trim(),
      authMode: this.authMode(),
      headerName: this.authMode() === 'api-key' && this.headerName().trim().length > 0 ? this.headerName().trim() : null,
      userName: this.authMode() === 'basic' ? this.userName().trim() : null,
      // An empty field keeps the stored secret; removing it sends an empty one.
      secret: this.secret().length > 0 ? this.secret() : (current !== null && this.clearSecret() ? '' : null),
      secretReference: this.secretReference().trim().length > 0 ? this.secretReference().trim() : (current?.secretReference ? '' : null),
      isEnabled: this.isEnabled(),
      // Outside the code's ceiling the stored settings stay as they are.
      ownSendTool: this.sendToolAllowed() ? this.ownSendTool() : null,
      ownSendToolRequiresIndividualDecision: this.togetherAllowed() ? this.ownSendToolIndividual() : null
    };
    this.saving.set(true);
    this.error.set(null);
    this.touched.set(new Set());
    this.subscription?.unsubscribe();
    const request = current === null
      ? this.admin.createHttpConnection(input)
      : this.admin.updateHttpConnection(current.id, input);
    this.subscription = request.subscribe({
      next: saved => {
        this.saving.set(false);
        // The secret never stays in the form once it is stored.
        this.secret.set('');
        this.saved.emit(saved);
      },
      error: (error: unknown) => {
        this.saving.set(false);
        this.error.set(toNhAssistantError(error));
      }
    });
  }

  private reset(connection: HttpConnection | null, settings: HttpConnectionSettings): void {
    this.connectionId.set(connection?.id ?? '');
    this.displayName.set(connection?.displayName ?? '');
    this.url.set(connection?.url ?? '');
    this.authMode.set(connection?.authMode ?? settings.authModes[0] ?? '');
    this.headerName.set(connection?.headerName ?? '');
    this.userName.set(connection?.userName ?? '');
    this.secret.set('');
    this.secretReference.set(connection?.secretReference ?? '');
    this.clearSecret.set(false);
    this.isEnabled.set(connection?.isEnabled ?? true);
    this.ownSendTool.set(connection?.ownSendTool ?? false);
    this.ownSendToolIndividual.set(connection?.ownSendToolRequiresIndividualDecision ?? true);
    this.submitted.set(false);
    this.error.set(null);
    this.touched.set(new Set());
  }
}

function valueKeys(value: string): string[] {
  return [`nh-assistant.admin.run-config.field-errors.${value}`, 'nh-assistant.errors.generic'];
}

/** Whether a text is an absolute https address, or http on localhost, without a query or fragment. */
function isAddress(text: string): boolean {
  try {
    const url = new URL(text);
    return (url.protocol === 'https:' || (url.protocol === 'http:' && url.hostname === 'localhost'))
      && url.search.length === 0
      && url.hash.length === 0;
  } catch {
    return false;
  }
}
