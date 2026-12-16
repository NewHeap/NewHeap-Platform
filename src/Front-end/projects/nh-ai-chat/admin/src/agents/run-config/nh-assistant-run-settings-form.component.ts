import { ChangeDetectionStrategy, Component, OnInit, Signal, computed, inject, input, output, signal } from '@angular/core';
import { TranslatePipe } from '@ngx-translate/core';
import {
  AgentAccountability,
  AgentElevatedReads,
  AgentRunSettings,
  AgentRunSettingsRequest,
  NH_ASSISTANT_MAX_MEMORY_SCHEMA_LENGTH,
  NhAssistantAdminApiService,
  RunCatalog,
  ɵNhAssistantIconComponent as NhAssistantIconComponent,
  ɵNhAssistantTokensDirective as NhAssistantTokensDirective,
  ɵNhAssistantTranslatePipe as NhAssistantTranslatePipe,
  ɵprovideNhAssistantSelect as provideNhAssistantSelect
} from '@newheap/platform-ai-chat';
import { NhComboboxComponent } from '@newheap/platform-common/select';
import { agentRightsRunSettingsFields, mayChangeAgentRights } from '../agent-rights';
import { NhAssistantAgentRightsHintComponent } from '../nh-assistant-agent-rights-hint.component';
import { NhAssistantAccountPickerComponent } from './nh-assistant-account-picker.component';
import { NhAssistantAlertKindsFieldComponent, alertKindsToSave } from './nh-assistant-alert-kinds-field.component';
import { NhAssistantFileLimitsFieldsComponent } from './nh-assistant-file-limits-fields.component';
import { memorySchemaToSave } from './memory-schema';
import { NhAssistantPackageLockComponent } from '../agent-packages/nh-assistant-package-lock.component';
import { NhAssistantPackageLockedMarkComponent } from '../agent-packages/nh-assistant-package-locked-mark.component';
import { PackageLockView } from '../agent-packages/package-parts';
import { RunConfigForm } from './run-config-form';
import {
  RunConfigErrors,
  blank,
  checkBudget,
  checkWhole,
  describePolicy,
  FileLimitsDraft,
  numberText,
  policyOptions,
  profileOptions,
  ruleOptions,
  runConfigLimits,
  toNumber,
  withBudgetField
} from './run-config-shared';

let nextId = 0;

const defaults = { retries: '3', concurrent: '4', perSubject: '10' };

/**
 * The run settings of an agent created in the administration, as questions: who the agent answers to,
 * how it works, who approves its proposals, the alerts it may raise and its limits, with the rarely
 * changed options under "Advanced". Errors appear at their fields and next to the actions. A person without
 * the agent rights policy sees who the agent answers to, who approves and the rights under "Advanced", but
 * changes the rest; new settings then answer to the agent itself, which is all such a person may give it.
 */
@Component({
  selector: 'nh-assistant-run-settings-form',
  standalone: true,
  hostDirectives: [NhAssistantTokensDirective],
  imports: [
    TranslatePipe,
    NhAssistantTranslatePipe,
    NhAssistantIconComponent,
    NhComboboxComponent,
    NhAssistantAccountPickerComponent,
    NhAssistantAgentRightsHintComponent,
    NhAssistantAlertKindsFieldComponent,
    NhAssistantFileLimitsFieldsComponent,
    NhAssistantPackageLockComponent,
    NhAssistantPackageLockedMarkComponent
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  providers: [provideNhAssistantSelect()],
  templateUrl: './nh-assistant-run-settings-form.component.html',
  styleUrls: ['../../nh-assistant-admin-shared.scss', './run-config-forms.scss']
})
export class NhAssistantRunSettingsFormComponent extends RunConfigForm implements OnInit {
  private readonly admin = inject(NhAssistantAdminApiService);

  readonly agentId = input.required<string>();
  readonly catalog = input<RunCatalog | null>(null);
  /** The current run settings; `null` adds them. */
  readonly settings = input<AgentRunSettings | null>(null);
  /**
   * What the run settings' agent package locks (part `runSettings`); `null` without a link. The
   * technical account never locks.
   */
  override readonly lock = input<PackageLockView | null>(null);
  readonly saved = output<AgentRunSettings>();
  readonly cancelled = output<void>();

  readonly id = `nh-assistant-run-settings-${nextId++}`;
  readonly maxReason = runConfigLimits.reason;
  readonly accountabilities: AgentAccountability[] = ['service-account', 'subject-responsible', 'agent'];
  readonly elevatedReadModes: AgentElevatedReads[] = ['restricted', 'deny'];
  protected readonly fields = [
    'accountability', 'serviceAccountActorId', 'ruleHandler', 'approvalPolicy', 'triageProfile', 'retryCount',
    'maxConcurrentRuns', 'maxRunsPerSubjectPerDay', 'maxTokensPerRun', 'dailyToolCalls', 'dailyTokens',
    'elevatedReads', 'allowGatewayReads', 'delegateFromInitiator', 'reason', 'maxFileBytes', 'maxFilePages', 'maxFilesPerTurn', 'maxFileTokensPerTurn',
    'alertKinds', 'memorySchema', 'memorySchemaVersion'
  ];
  readonly maxMemorySchema = NH_ASSISTANT_MAX_MEMORY_SCHEMA_LENGTH;
  protected override readonly rightsLocks: Signal<readonly string[]> = computed(() =>
    mayChangeAgentRights(this.catalog()) ? [] : agentRightsRunSettingsFields);

  readonly accountability = signal<AgentAccountability>('service-account');
  readonly serviceAccount = signal('');
  readonly approvalPolicy = signal('');
  readonly ruleHandler = signal('');
  readonly triageProfile = signal('');
  readonly retryCount = signal(defaults.retries);
  readonly maxConcurrentRuns = signal(defaults.concurrent);
  readonly maxRunsPerSubjectPerDay = signal(defaults.perSubject);
  readonly maxTokensPerRun = signal('');
  readonly dailyToolCalls = signal('');
  readonly dailyTokens = signal('');
  readonly allowGatewayReads = signal(false);
  readonly delegateFromInitiator = signal(false);
  /** Whether people's messages and the agent's tools may give it files; off for a new agent. */
  readonly acceptsFiles = signal(false);
  /** The agent's lower file limits, next to accepting files; empty keeps the application's. */
  readonly fileLimits = new FileLimitsDraft();
  /** Whether the agent keeps a short visible plan of its work; off for a new agent. */
  readonly keepsPlan = signal(false);
  readonly elevatedReads = signal<AgentElevatedReads>('restricted');
  /** The alert kinds the agent may raise, by id (FB93); none for a new agent. */
  readonly alertKinds = signal<string[]>([]);
  /** The JSON Schema of the agent's working memory as written (AO-7); empty for none. */
  readonly memorySchema = signal('');
  /** The version of the memory schema, from 1. */
  readonly memorySchemaVersion = signal('');
  readonly reason = signal('');
  readonly advancedOpen = signal(false);

  readonly accountSearch = computed(() => this.catalog()?.accountSearch === true);
  /** Every alert kind the application registers; `null` for a server that lists none in its catalog. */
  readonly catalogAlertKinds = computed(() => this.catalog()?.alertKinds ?? null);
  /** The alerts show while the application registers a kind or the settings list one. */
  readonly showsAlertKinds = computed(() => {
    const kinds = this.catalogAlertKinds();
    return kinds !== null && (kinds.length > 0 || this.alertKinds().length > 0);
  });
  readonly rules = computed(() => ruleOptions(this.catalog()));
  readonly profiles = computed(() => profileOptions(this.catalog()));
  readonly policies = computed(() => {
    this.language();
    return policyOptions(this.catalog(), summary => describePolicy(summary, (key, params) => this.t(key, params)));
  });

  /** An error under "Advanced" keeps it open, so the field with the error can be seen. */
  readonly advancedHasErrors = computed(() => ['retryCount', 'maxConcurrentRuns', 'maxRunsPerSubjectPerDay', 'triageProfile',
    'elevatedReads', 'allowGatewayReads', 'delegateFromInitiator'].some(field => this.fieldError(field) !== null));

  /** Whether the advanced options differ from their defaults. */
  private readonly advancedInUse = computed(() =>
    this.retryCount() !== defaults.retries
    || this.maxConcurrentRuns() !== defaults.concurrent
    || this.maxRunsPerSubjectPerDay() !== defaults.perSubject
    || this.triageProfile() !== ''
    || this.elevatedReads() !== 'restricted'
    || this.allowGatewayReads()
    || this.delegateFromInitiator());

  ngOnInit(): void {
    const settings = this.settings();
    this.accountability.set(settings?.accountability ?? (this.rightsLocked('accountability') ? 'agent' : 'service-account'));
    this.serviceAccount.set(settings?.serviceAccountActorId ?? '');
    this.approvalPolicy.set(settings?.approvalPolicy ?? '');
    this.ruleHandler.set(settings?.ruleHandler ?? '');
    this.triageProfile.set(settings?.triageProfile ?? '');
    this.retryCount.set(String(settings?.retryCount ?? defaults.retries));
    this.maxConcurrentRuns.set(String(settings?.maxConcurrentRuns ?? defaults.concurrent));
    this.maxRunsPerSubjectPerDay.set(String(settings?.maxRunsPerSubjectPerDay ?? defaults.perSubject));
    this.maxTokensPerRun.set(numberText(settings?.maxTokensPerRun));
    this.dailyToolCalls.set(numberText(settings?.dailyToolCalls));
    this.dailyTokens.set(numberText(settings?.dailyTokens));
    this.allowGatewayReads.set(settings?.allowGatewayReads ?? false);
    this.delegateFromInitiator.set(settings?.delegateFromInitiator ?? false);
    this.acceptsFiles.set(settings?.acceptsFiles ?? false);
    this.fileLimits.load(settings);
    this.keepsPlan.set(settings?.keepsPlan ?? false);
    this.elevatedReads.set(settings?.elevatedReads ?? 'restricted');
    this.alertKinds.set([...(settings?.alertKinds ?? [])]);
    this.memorySchema.set(settings?.memorySchema ?? '');
    this.memorySchemaVersion.set(numberText(settings?.memorySchemaVersion));
    this.advancedOpen.set(this.advancedInUse());
  }

  setAccountability(accountability: AgentAccountability): void {
    this.accountability.set(accountability);
    this.touch('accountability');
    this.touch('serviceAccountActorId');
  }

  save(): void {
    const errors: RunConfigErrors = {};
    if (this.accountability() === 'service-account' && this.serviceAccount().trim() === '') {
      errors['serviceAccountActorId'] = { code: 'required' };
    }
    checkWhole(errors, 'retryCount', this.retryCount(), ...runConfigLimits.retries, true);
    checkWhole(errors, 'maxConcurrentRuns', this.maxConcurrentRuns(), ...runConfigLimits.concurrent, true);
    checkWhole(errors, 'maxRunsPerSubjectPerDay', this.maxRunsPerSubjectPerDay(), ...runConfigLimits.perSubject, true);
    checkWhole(errors, 'maxTokensPerRun', this.maxTokensPerRun(), 1);
    checkBudget(errors, this.dailyToolCalls(), this.dailyTokens());
    if (this.acceptsFiles()) {
      this.fileLimits.check(errors, this.catalog()?.fileLimits);
    }
    // An unchanged list is kept as it is; a changed one names only kinds the application registers.
    const alertKinds = alertKindsToSave(this.alertKinds(), this.settings()?.alertKinds);
    const registered = this.catalogAlertKinds();
    if (alertKinds && registered && alertKinds.some(kindId => !registered.some(kind => kind.id === kindId))) {
      errors['alertKinds'] = { code: 'not-found' };
    }
    // An unchanged schema and version are kept as they are; an emptied schema removes the memory.
    const memory = memorySchemaToSave(errors, this.memorySchema(), this.memorySchemaVersion(), this.settings());

    const request: AgentRunSettingsRequest = {
      accountability: this.accountability(),
      serviceAccountActorId: this.accountability() === 'service-account' ? blank(this.serviceAccount()) : null,
      delegateFromInitiator: this.delegateFromInitiator(),
      allowGatewayReads: this.allowGatewayReads(),
      elevatedReads: this.elevatedReads(),
      approvalPolicy: blank(this.approvalPolicy()),
      retryCount: toNumber(this.retryCount()),
      maxConcurrentRuns: toNumber(this.maxConcurrentRuns()),
      maxRunsPerSubjectPerDay: toNumber(this.maxRunsPerSubjectPerDay()),
      maxTokensPerRun: toNumber(this.maxTokensPerRun()),
      dailyToolCalls: toNumber(this.dailyToolCalls()),
      dailyTokens: toNumber(this.dailyTokens()),
      triageProfile: blank(this.triageProfile()),
      ruleHandler: blank(this.ruleHandler()),
      expectedVersion: this.settings()?.version ?? null,
      reason: blank(this.reason()),
      acceptsFiles: this.acceptsFiles(),
      ...this.fileLimits.toRequest(this.acceptsFiles()),
      keepsPlan: this.keepsPlan(),
      ...(alertKinds ? { alertKinds } : {}),
      ...memory
    };
    this.submit(errors, () => this.admin.saveRunSettings(this.agentId(), request), settings => this.saved.emit(settings));
  }

  setAlertKinds(kindIds: string[]): void {
    this.alertKinds.set(kindIds);
    this.touch('alertKinds');
  }

  setMemorySchema(text: string): void {
    this.memorySchema.set(text);
    this.touch('memorySchema');
  }

  protected override mapServerErrors(errors: RunConfigErrors): RunConfigErrors {
    const mapped = withBudgetField(errors, this.dailyToolCalls());
    // The server checks the schema against the subset it enforces; the hint names that subset.
    return mapped['memorySchema']?.code === 'invalid'
      ? { ...mapped, memorySchema: { code: 'memory-schema-unsupported' } }
      : mapped;
  }
}
