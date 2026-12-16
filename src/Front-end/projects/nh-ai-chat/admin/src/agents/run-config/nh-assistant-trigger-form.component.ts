import { ChangeDetectionStrategy, Component, OnInit, computed, inject, input, output, signal } from '@angular/core';
import { TranslatePipe } from '@ngx-translate/core';
import {
  DataTrigger,
  DataTriggerRequest,
  DataTriggerSource,
  NH_ASSISTANT_DEFAULT_LIMITS,
  NhAssistantAdminApiService,
  RunBlock,
  RunCatalog,
  SkillApplyMode,
  TriggerConflict,
  ɵNhAssistantIconComponent as NhAssistantIconComponent,
  ɵNhAssistantTokensDirective as NhAssistantTokensDirective,
  ɵNhAssistantTranslatePipe as NhAssistantTranslatePipe,
  ɵprovideNhAssistantSelect as provideNhAssistantSelect
} from '@newheap/platform-ai-chat';
import { NhComboboxComponent, NhSelectOption } from '@newheap/platform-common/select';
import { NhAssistantPackageLockComponent } from '../agent-packages/nh-assistant-package-lock.component';
import { NhAssistantPackageLockedMarkComponent } from '../agent-packages/nh-assistant-package-locked-mark.component';
import { PackageLockView } from '../agent-packages/package-parts';
import { RunConfigForm } from './run-config-form';
import {
  RunConfigErrors,
  ScheduleTarget,
  blank,
  checkWhole,
  cronExamples,
  dashCase,
  eventOptions,
  WorksOnStatement,
  requireText,
  runConfigLimits,
  subjectSetOptions,
  isDataSubjectSet,
  systemSubjectType,
  timeZoneOptions,
  toNumber,
  withScheduleTargetError,
  worksOnCovers
} from './run-config-shared';

let nextId = 0;

const conflicts: TriggerConflict[] = ['coalesce', 'queue', 'supersede', 'ignore'];

/**
 * The path of a webhook payload's field with the subject's id: property names of letters, digits, `_` and
 * `-` joined by dots, at most eight and 200 characters, as the server checks it.
 */
const fieldPath = /^[A-Za-z0-9_-]{1,64}(?:\.[A-Za-z0-9_-]{1,64}){0,7}$/;

/** What a webhook starts the agent on: the object a field of the payload names, or the whole application. */
export type WebhookTarget = 'object' | 'application';

/**
 * Adds or changes a trigger defined as data: an event of the application or a schedule starts a skill
 * of the agent, or lets the agent choose. A schedule runs for every subject in a set or, for an agent
 * that works on the whole application, for the whole application: once each time, or once per
 * division for an agent that works per division. A new trigger starts in shadow. An event trigger may
 * select named filters the event offers, such as one that skips the agent's own changes; every selected
 * filter must let an event through. A change is the trigger's next version: it applies at once in the
 * trigger's mode, or, when the administrator chooses so, it becomes the candidate that fires in shadow
 * next to the live version until it is promoted or discarded.
 *
 * Where the application allows it for the agent (`RunCatalog.webhookTriggers`, AO-10), a trigger may also
 * be a webhook: a signed call of an external system at a stable address. Its runs receive the message the
 * administrator writes, never text of the call; the call's body reaches the agent's rules as the event's
 * payload. It starts the agent on the object a field of the payload names, of a type the agent works on,
 * or on the whole application. A webhook stays a webhook: its address and secret belong to the trigger.
 * The page fetches the secret of a new webhook once and shows it once.
 */
@Component({
  selector: 'nh-assistant-trigger-form',
  standalone: true,
  hostDirectives: [NhAssistantTokensDirective],
  imports: [
    TranslatePipe,
    NhAssistantTranslatePipe,
    NhAssistantIconComponent,
    NhComboboxComponent,
    NhAssistantPackageLockComponent,
    NhAssistantPackageLockedMarkComponent
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  providers: [provideNhAssistantSelect()],
  templateUrl: './nh-assistant-trigger-form.component.html',
  styleUrls: ['../../nh-assistant-admin-shared.scss', './run-config-forms.scss']
})
export class NhAssistantTriggerFormComponent extends RunConfigForm implements OnInit {
  private readonly admin = inject(NhAssistantAdminApiService);

  readonly agentId = input.required<string>();
  readonly catalog = input<RunCatalog | null>(null);
  /**
   * What the agent works on: events about other object types are not offered, and a schedule runs
   * for the whole application only for an agent that works on it.
   */
  readonly worksOn = input<WorksOnStatement | null>(null);
  /** The agent was created in the administration: the ceiling may allow webhooks for every such agent. */
  readonly createdInAdministration = input(false);
  /**
   * The most characters of JSON the event's payload may have when it reaches the agent's rules: the
   * limits in effect on the server (`RunCatalog.limits`), today's 4,000 on an older server.
   */
  readonly maxPayload = computed(() => this.catalog()?.limits?.maxInputPayloadCharacters ?? NH_ASSISTANT_DEFAULT_LIMITS.maxInputPayloadCharacters);
  /** The agent's skills, in code and as data, a trigger can start. */
  readonly skills = input<readonly NhSelectOption<string>[]>([]);
  /** The trigger to change; `null` adds one. */
  readonly trigger = input<DataTrigger | null>(null);
  readonly takenIds = input<readonly string[]>([]);
  /** What the trigger's agent package locks (part `trigger:{id}`); `null` without a link. */
  override readonly lock = input<PackageLockView | null>(null);
  readonly saved = output<{ trigger: DataTrigger; added: boolean; candidate: boolean }>();
  readonly cancelled = output<void>();

  readonly id = `nh-assistant-trigger-form-${nextId++}`;
  readonly maxReason = runConfigLimits.reason;
  readonly maxMessage = runConfigLimits.message;
  readonly examples = cronExamples;
  readonly timeZones = timeZoneOptions().filter(zone => zone.value !== 'UTC');
  protected readonly fields = [
    'triggerId', 'source', 'event', 'debounceSeconds', 'filters', 'cron', 'timeZone', 'subjectSet', 'subjectType', 'subjectField', 'message', 'skill', 'conflict', 'apply', 'reason'
  ];

  readonly triggerId = signal('');
  readonly source = signal<DataTriggerSource>('event');
  readonly event = signal('');
  readonly cron = signal('');
  readonly timeZone = signal('');
  readonly subjectSet = signal('');
  /** The administrator's choice of what a schedule runs for; see `target`. */
  readonly scheduleTarget = signal<ScheduleTarget>('application');
  readonly message = signal('');
  readonly skill = signal('');
  readonly conflict = signal<TriggerConflict>('coalesce');
  readonly debounce = signal('120');
  /** The names of the event's filters the trigger applies. */
  readonly filters = signal<readonly string[]>([]);
  /**
   * How a change takes effect: at once, as before, or as the candidate that fires in shadow next to
   * the live version first.
   */
  readonly apply = signal<SkillApplyMode>('live');
  readonly reason = signal('');
  /** What a webhook starts the agent on; see `webhookTarget`. */
  readonly webhookChoice = signal<WebhookTarget>('object');
  /** The object type whose subject the payload's field names. */
  readonly subjectType = signal('');
  /** The path of the payload's field with the subject's id, such as `project.id`. */
  readonly subjectField = signal('');

  readonly editing = computed(() => this.trigger() !== null);
  /**
   * The ceiling of webhook triggers as data when it allows them for this agent, with the limits every call
   * meets; `null` otherwise.
   */
  readonly webhookCeiling = computed(() => {
    const ceiling = this.catalog()?.webhookTriggers ?? null;
    if (!ceiling) {
      return null;
    }

    return ceiling.agents.includes(this.agentId()) || (this.createdInAdministration() && ceiling.agentsCreatedInAdministration)
      ? ceiling
      : null;
  });
  /**
   * Whether the webhook source is offered: for a new trigger where the ceiling allows it, and for a stored
   * webhook, which stays one.
   */
  readonly offersWebhook = computed(() => this.trigger() ? this.trigger()!.source === 'webhook' : this.webhookCeiling() !== null);
  /** A stored webhook stays a webhook, and a stored trigger of another source never becomes one. */
  readonly sourceFixed = computed(() => this.trigger()?.source === 'webhook');
  /** The object types a webhook may name: those the agent works on, without the whole application. */
  readonly webhookTypes = computed<NhSelectOption<string>[]>(() => (this.catalog()?.subjectTypes ?? [])
    .filter(type => !type.isSystem && worksOnCovers(this.worksOn(), type.id))
    .map(type => ({ value: type.id, label: type.name ?? type.id })));
  /** A webhook names no division: it runs for the whole application only for an agent that works on it app-wide. */
  readonly offersWebhookApplication = computed(() => this.offersApplication() && !this.perDivision());
  readonly webhookTarget = computed<WebhookTarget>(() => this.offersWebhookApplication() ? this.webhookChoice() : 'object');
  readonly events = computed(() => eventOptions(this.catalog(), this.worksOn()));
  readonly subjectSets = computed(() => subjectSetOptions(this.catalog(), this.worksOn()));
  /** AO-9: the chosen set was composed in the administration and is read with the agent's gateway reads. */
  readonly dataSubjectSet = computed(() => isDataSubjectSet(this.catalog(), this.subjectSet()));
  /** The filters the chosen event offers, in the order the application registered them. */
  readonly eventFilters = computed<readonly RunBlock[]>(() => {
    const event = this.event();
    return this.catalog()?.triggerEvents.find(block => block.name === event)?.filters ?? [];
  });
  /**
   * Selected filters the chosen event no longer offers, such as after a deploy removed one: the trigger
   * starts nothing until they are cleared.
   */
  readonly missingFilters = computed(() => {
    const offered = this.eventFilters();
    return this.catalog() === null
      ? []
      : this.filters().filter(name => !offered.some(filter => filter.name === name));
  });
  /** A schedule may run for the whole application only for an agent that works on it. */
  readonly offersApplication = computed(() => worksOnCovers(this.worksOn(), systemSubjectType));
  /** What the schedule runs for: the whole application while the agent works on it, otherwise a set. */
  readonly target = computed<ScheduleTarget>(() => this.offersApplication() ? this.scheduleTarget() : 'set');
  /** The agent's work for the whole application runs once per division. */
  readonly perDivision = computed(() => this.worksOn()?.perDivision === true);
  /** A stored schedule for the whole application of an agent that no longer works on it. */
  readonly applicationDropped = computed(() => {
    const trigger = this.trigger();
    return trigger?.source === 'schedule' && !trigger.subjectSet && !this.offersApplication();
  });
  readonly conflictOptions = computed<NhSelectOption<string>[]>(() => {
    this.language();
    return conflicts.map(conflict => ({
      value: conflict,
      label: this.t(`nh-assistant.admin.run-config.triggers.conflicts.${conflict}`),
      description: this.t(`nh-assistant.admin.run-config.triggers.conflict-explain.${conflict}`)
    }));
  });

  ngOnInit(): void {
    const trigger = this.trigger();
    this.triggerId.set(trigger?.triggerId ?? '');
    this.source.set(trigger?.source ?? 'event');
    this.subjectType.set(trigger?.subjectType ?? '');
    this.subjectField.set(trigger?.subjectField ?? '');
    this.webhookChoice.set(trigger?.source === 'webhook' && !trigger.subjectType ? 'application' : 'object');
    this.event.set(trigger?.event ?? '');
    this.cron.set(trigger?.cron ?? '');
    this.timeZone.set(trigger?.timeZone ?? '');
    this.subjectSet.set(trigger?.subjectSet ?? '');
    // A stored schedule without a subject set runs for the whole application; a new one starts there
    // for an agent that works on it.
    this.scheduleTarget.set(trigger?.source === 'schedule' && trigger.subjectSet ? 'set' : 'application');
    this.message.set(trigger?.message ?? '');
    this.skill.set(trigger?.skillId ?? '');
    this.conflict.set(trigger?.conflict ?? 'coalesce');
    this.debounce.set(String(trigger?.debounceSeconds ?? 120));
    this.filters.set(trigger?.filters ?? []);
    this.apply.set('live');
  }

  /** Another event offers other filters: those it does not offer no longer apply. */
  setEvent(event: string): void {
    this.event.set(event);
    this.touch('event');
    const offered = this.eventFilters();
    this.filters.update(filters => filters.filter(name => offered.some(filter => filter.name === name)));
  }

  toggleFilter(name: string, selected: boolean): void {
    this.filters.update(filters => selected
      ? [...filters.filter(filter => filter !== name), name]
      : filters.filter(filter => filter !== name));
    this.touch('filters');
  }

  /** A schedule skips a tick while a run is busy by default; an event and a webhook coalesce. */
  setSource(source: DataTriggerSource): void {
    this.source.set(source);
    this.touch('source');
    if (!this.editing()) {
      this.conflict.set(source === 'schedule' ? 'ignore' : 'coalesce');
    }
  }

  setTarget(target: ScheduleTarget): void {
    this.scheduleTarget.set(target);
    this.touch('subjectSet');
  }

  setWebhookTarget(target: WebhookTarget): void {
    this.webhookChoice.set(target);
    this.touch('subjectType');
    this.touch('subjectField');
  }

  useExample(cron: string): void {
    this.cron.set(cron);
    this.touch('cron');
  }

  save(): void {
    const editing = this.trigger();
    const triggerId = editing?.triggerId ?? this.triggerId().trim();
    const schedule = this.source() === 'schedule';
    const webhook = this.source() === 'webhook';
    const event = this.source() === 'event';
    const forSet = schedule && this.target() === 'set';
    const forObject = webhook && this.webhookTarget() === 'object';
    const errors: RunConfigErrors = {};
    if (!editing) {
      if (triggerId.length === 0) {
        errors['triggerId'] = { code: 'required' };
      } else if (!dashCase.test(triggerId) || triggerId.length > 64) {
        errors['triggerId'] = { code: 'dash-case' };
      } else if (this.takenIds().includes(triggerId)) {
        errors['triggerId'] = { code: 'taken' };
      }
    }
    if (schedule) {
      requireText(errors, 'cron', this.cron());
      if (forSet && this.subjectSet() === '') {
        errors['subjectSet'] = { code: 'required' };
      }
      requireText(errors, 'message', this.message(), this.maxMessage);
    } else if (webhook) {
      requireText(errors, 'message', this.message(), this.maxMessage);
      if (forObject) {
        if (this.subjectType() === '') {
          errors['subjectType'] = { code: 'required' };
        }
        const path = this.subjectField().trim();
        if (path.length === 0) {
          errors['subjectField'] = { code: 'required' };
        } else if (path.length > 200 || !fieldPath.test(path)) {
          errors['subjectField'] = { code: 'field-path' };
        }
      }
      checkWhole(errors, 'debounceSeconds', this.debounce(), ...runConfigLimits.debounce, true);
    } else {
      if (this.event() === '') {
        errors['event'] = { code: 'required' };
      }
      if (this.missingFilters().length > 0) {
        errors['filters'] = { code: 'not-found' };
      }
      checkWhole(errors, 'debounceSeconds', this.debounce(), ...runConfigLimits.debounce, true);
    }

    const request: DataTriggerRequest = {
      source: this.source(),
      skill: blank(this.skill()),
      event: event ? blank(this.event()) : null,
      cron: schedule ? blank(this.cron()) : null,
      timeZone: schedule ? blank(this.timeZone()) : null,
      // Without a subject set the schedule runs for the whole application.
      subjectSet: forSet ? blank(this.subjectSet()) : null,
      message: schedule || webhook ? blank(this.message()) : null,
      conflict: this.conflict(),
      debounceSeconds: schedule ? null : toNumber(this.debounce()),
      // In the order the event offers them; a schedule and a webhook take none.
      filters: event ? this.orderedFilters() : [],
      // A webhook without an object type starts the agent on the whole application.
      ...(webhook ? { subjectType: forObject ? blank(this.subjectType()) : null, subjectField: forObject ? blank(this.subjectField()) : null } : {}),
      expectedVersion: editing?.version ?? null,
      reason: blank(this.reason()),
      ...(editing ? { apply: this.apply() } : {})
    };
    this.submit(errors, () => this.admin.saveDataTrigger(this.agentId(), triggerId, request), trigger => this.saved.emit({
      trigger,
      added: editing === null,
      candidate: editing !== null && this.apply() === 'shadow'
    }));
  }

  /** The selected filters in the order the event offers them, those it no longer offers last. */
  private orderedFilters(): string[] {
    const selected = this.filters();
    return [
      ...this.eventFilters().map(filter => filter.name).filter(name => selected.includes(name)),
      ...selected.filter(name => !this.eventFilters().some(filter => filter.name === name))
    ];
  }

  protected override mapServerErrors(errors: RunConfigErrors): RunConfigErrors {
    // A webhook for the whole application of an agent that does not work on it app-wide says why.
    if (this.source() === 'webhook' && this.webhookTarget() === 'application' && errors['subjectType']) {
      return { ...errors, subjectType: { code: 'webhook-application-not-worked-on' } };
    }
    return withScheduleTargetError(errors, this.source() === 'schedule' ? this.target() : 'set');
  }
}
