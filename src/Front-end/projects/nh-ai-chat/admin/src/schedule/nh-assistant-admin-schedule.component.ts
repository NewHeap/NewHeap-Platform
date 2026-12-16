import { DatePipe, NgTemplateOutlet } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  inject,
  output,
  signal
} from '@angular/core';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { Subscription } from 'rxjs';
import {
  AdminAgent,
  NH_ASSISTANT_SCHEDULE_MAX_TRIGGERS,
  NhAssistantAdminApiService,
  NhAssistantError,
  NhAssistantPanelService,
  ScheduleReport,
  ScheduleTrigger,
  ScheduleTriggerRun,
  ɵnhAssistantCodeKeys as nhAssistantCodeKeys,
  ɵnhAssistantErrorKeys as nhAssistantErrorKeys,
  ɵNhAssistantIconComponent as NhAssistantIconComponent,
  ɵNhAssistantTokensDirective as NhAssistantTokensDirective,
  ɵNhAssistantTranslatePipe as NhAssistantTranslatePipe,
  ɵtoNhAssistantError as toNhAssistantError
} from '@newheap/platform-ai-chat';
import { NhAssistantRunResultComponent } from '@newheap/platform-ai-chat/agent-runs';
import { agentDisplayName } from '../agents/agent-texts';
import { startNhAssistantAdminTranslations } from '../i18n/nh-assistant-admin-translations';

/** A trigger the view asks its host to open, in its agent's run configuration. */
export interface NhAssistantScheduleTriggerTarget {
  agentId: string;
  triggerId: string;
}

/** The triggers of one group of the view: one event, or one source the view has no section of its own for. */
export interface NhAssistantScheduleGroup {
  /** The event's name, or the source's name. */
  name: string;
  triggers: ScheduleTrigger[];
}

/** The modes the filter offers: every trigger, or those whose runs work live or in shadow. */
export type NhAssistantScheduleModeFilter = '' | 'live' | 'shadow';

/** The sources the view knows by a name of its own; another source shows by the name the server sends. */
const knownSources: readonly string[] = ['schedule', 'event', 'webhook'];

/** The triggers the view lists first; "Show more triggers" asks for the most the server lists. */
const firstTriggers = 200;

let nextId = 0;

/**
 * The view "Schedule" across agents, for administrators (AO-12, `GET admin/schedule`): what starts the agents
 * when. Schedules come first, ordered by their next tick on the application's clock, with their cron, time zone
 * and subjects; event triggers follow grouped by their event, then webhooks with their address, and triggers of
 * any other source grouped by its name. Each trigger says whether its runs work live or in shadow and why, marks a
 * candidate version, says what keeps it from firing now (the agent paused, stopped or off, agent work off on the
 * host) and shows the last run it started: "Show the run" opens its whole result in `nh-assistant-run-result`, as
 * the runs view does, and "Open the conversation" opens the agent's thread in the assistant panel. Filters on
 * agent, source and live or shadow. The view only reads; a trigger changes in its agent's run configuration, which
 * `openTrigger` asks the host to open, as the administration page does.
 */
@Component({
  selector: 'nh-assistant-admin-schedule',
  standalone: true,
  hostDirectives: [NhAssistantTokensDirective],
  imports: [DatePipe, NgTemplateOutlet, TranslatePipe, NhAssistantTranslatePipe, NhAssistantIconComponent, NhAssistantRunResultComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './nh-assistant-admin-schedule.component.html',
  styleUrls: ['../nh-assistant-admin-shared.scss', './nh-assistant-admin-schedule.component.scss']
})
export class NhAssistantAdminScheduleComponent {
  private readonly admin = inject(NhAssistantAdminApiService);
  private readonly translate = inject(TranslateService);
  private readonly panel = inject(NhAssistantPanelService, { optional: true });
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly subscriptions = new Subscription();
  private subscription?: Subscription;

  /** The administrator asks to open a trigger in its agent's run configuration. */
  readonly openTrigger = output<NhAssistantScheduleTriggerTarget>();

  readonly id = `nh-assistant-admin-schedule-${nextId++}`;
  readonly agentFilter = signal('');
  readonly sourceFilter = signal('');
  readonly modeFilter = signal<NhAssistantScheduleModeFilter>('');
  readonly maxTriggers = signal(firstTriggers);
  readonly allTriggers = NH_ASSISTANT_SCHEDULE_MAX_TRIGGERS;
  readonly modes: readonly NhAssistantScheduleModeFilter[] = ['live', 'shadow'];

  readonly loading = signal(true);
  readonly error = signal<NhAssistantError | null>(null);
  readonly errorKeys = computed(() => nhAssistantErrorKeys(this.error()));
  /** The filters the server refused, by field (`agentId`, `source`, `mode`). */
  readonly fieldErrors = computed(() => this.error()?.fieldErrors ?? {});
  readonly codeKeys = nhAssistantCodeKeys;
  readonly report = signal<ScheduleReport | null>(null);
  /** The agents of the administration, for names and the filter; empty when they cannot be read. */
  readonly agents = signal<readonly AdminAgent[]>([]);
  /** The trigger whose last run is shown instead of the view. */
  readonly opened = signal<ScheduleTrigger | null>(null);

  readonly triggers = computed(() => this.report()?.triggers ?? []);
  /** Schedules, in the server's order: by their next tick. */
  readonly schedules = computed(() => this.triggers().filter(trigger => trigger.source === 'schedule'));
  /** Event triggers grouped by their event, by name. */
  readonly eventGroups = computed(() => groupBy(this.triggers().filter(trigger => trigger.source === 'event'), trigger => trigger.event ?? ''));
  readonly webhooks = computed(() => this.triggers().filter(trigger => trigger.source === 'webhook'));
  /** Triggers of sources the view has no section for, grouped by the source's name. */
  readonly otherGroups = computed(() => groupBy(this.triggers().filter(trigger => !knownSources.includes(trigger.source)), trigger => trigger.source));
  readonly truncated = computed(() => {
    const report = this.report();
    return report !== null && report.triggers.length < report.total;
  });
  /** The agents the filter offers: those of the administration that are no shadow variant, and any the report names. */
  readonly agentOptions = computed(() => {
    const ids = new Set(this.agents().filter(agent => !agent.shadowOf).map(agent => agent.id));
    for (const trigger of this.triggers()) {
      ids.add(trigger.agentId);
    }
    if (this.agentFilter()) {
      ids.add(this.agentFilter());
    }
    return [...ids]
      .map(id => ({ id, name: this.agentName(id) }))
      .sort((left, right) => left.name.localeCompare(right.name));
  });
  /** The sources the filter offers: the ones the view knows, and any other the report names. */
  readonly sourceOptions = computed(() => {
    const sources = new Set(knownSources);
    for (const trigger of this.triggers()) {
      sources.add(trigger.source);
    }
    if (this.sourceFilter()) {
      sources.add(this.sourceFilter());
    }
    return [...sources];
  });

  constructor() {
    startNhAssistantAdminTranslations();

    inject(DestroyRef).onDestroy(() => {
      this.subscription?.unsubscribe();
      this.subscriptions.unsubscribe();
    });
    // The names and the filter's choices; the view stays usable with ids when they cannot be read.
    this.subscriptions.add(this.admin.getAgents().subscribe({ next: agents => this.agents.set(agents), error: () => undefined }));
    this.load();
  }

  /** Reads the schedule within the chosen filters. */
  load(): void {
    this.loading.set(true);
    this.error.set(null);
    this.subscription?.unsubscribe();
    this.subscription = this.admin
      .getSchedule({
        agentId: this.agentFilter() || undefined,
        source: this.sourceFilter() || undefined,
        mode: this.modeFilter() || undefined,
        maxTriggers: this.maxTriggers()
      })
      .subscribe({
        next: report => {
          this.report.set(report);
          this.loading.set(false);
        },
        error: (failure: unknown) => {
          this.report.set(null);
          this.loading.set(false);
          this.error.set(toNhAssistantError(failure));
        }
      });
  }

  onAgent(event: Event): void {
    this.agentFilter.set((event.target as HTMLSelectElement).value);
    this.maxTriggers.set(firstTriggers);
    this.load();
  }

  onSource(event: Event): void {
    this.sourceFilter.set((event.target as HTMLSelectElement).value);
    this.maxTriggers.set(firstTriggers);
    this.load();
  }

  onMode(event: Event): void {
    this.modeFilter.set((event.target as HTMLSelectElement).value as NhAssistantScheduleModeFilter);
    this.maxTriggers.set(firstTriggers);
    this.load();
  }

  /** Lists as many triggers as the server lists. */
  showMoreTriggers(): void {
    this.maxTriggers.set(this.allTriggers);
    this.load();
  }

  /** Opens a trigger's last run in place of the view, as the runs view does. */
  openRun(trigger: ScheduleTrigger): void {
    this.opened.set(trigger);
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLButtonElement>('[data-schedule-back]')?.focus(), { injector: this.injector });
  }

  /** Returns to the view and to the action of the run that was open. */
  closeRun(): void {
    const runId = this.opened()?.lastRun?.runId;
    this.opened.set(null);
    afterNextRender(() => {
      const action = Array.from(this.host.nativeElement.querySelectorAll<HTMLButtonElement>('[data-schedule-open-run]'))
        .find(item => item.dataset['scheduleOpenRun'] === runId);
      action?.focus();
    }, { injector: this.injector });
  }

  /** Opens the agent's thread of a run in the assistant panel. */
  openConversation(conversationId: string): void {
    this.panel?.open(conversationId);
  }

  /** Asks the host to open the trigger in its agent's run configuration. */
  open(trigger: ScheduleTrigger): void {
    this.openTrigger.emit({ agentId: trigger.agentId, triggerId: trigger.triggerId });
  }

  agentName(agentId: string): string {
    const agent = this.agents().find(item => item.id === agentId);
    return agent ? agentDisplayName(this.translate, agent) : agentId;
  }

  /** The source's name: a text of the view for a source it knows, the server's name for any other. */
  sourceName(source: string): string {
    return knownSources.includes(source)
      ? this.translate.instant(`nh-assistant.admin.schedule.sources.${source}`) as string
      : source;
  }

  /** A stable key of a trigger in a list: its agent, id and whether it is the candidate. */
  key(trigger: ScheduleTrigger): string {
    return `${trigger.agentId}/${trigger.triggerId}/${trigger.candidate ? 'candidate' : 'live'}`;
  }

  /** The error of a refused filter field, or `null`. */
  fieldError(field: string): string | null {
    return this.fieldErrors()[field]?.[0] ?? null;
  }

  /** The run whose whole result the view shows. */
  openedRun(): ScheduleTriggerRun | null {
    return this.opened()?.lastRun ?? null;
  }
}

/** Triggers grouped by a name, the groups in the order of their names, each in the server's order. */
function groupBy(triggers: ScheduleTrigger[], nameOf: (trigger: ScheduleTrigger) => string): NhAssistantScheduleGroup[] {
  const groups = new Map<string, ScheduleTrigger[]>();
  for (const trigger of triggers) {
    const name = nameOf(trigger);
    groups.set(name, [...(groups.get(name) ?? []), trigger]);
  }

  return [...groups.entries()]
    .map(([name, items]) => ({ name, triggers: items }))
    .sort((left, right) => left.name.localeCompare(right.name));
}
