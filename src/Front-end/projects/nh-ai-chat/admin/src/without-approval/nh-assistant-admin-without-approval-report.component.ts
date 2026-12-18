import { DatePipe } from '@angular/common';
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
  NH_ASSISTANT_WITHOUT_APPROVAL_REPORT_MAX_RUNS,
  NhAssistantAdminApiService,
  NhAssistantError,
  NhAssistantPanelService,
  ToolCatalogEntry,
  WithoutApprovalFallback,
  WithoutApprovalReport,
  WithoutApprovalReportRun,
  WithoutApprovalReportSwitch,
  ɵnhAssistantCodeKeys as nhAssistantCodeKeys,
  ɵnhAssistantErrorKeys as nhAssistantErrorKeys,
  ɵNhAssistantIconComponent as NhAssistantIconComponent,
  ɵNhAssistantTokensDirective as NhAssistantTokensDirective,
  ɵNhAssistantTranslatePipe as NhAssistantTranslatePipe,
  ɵtoNhAssistantError as toNhAssistantError
} from '@newheap/platform-ai-chat';
import { NhAssistantRunResultComponent } from '@newheap/platform-ai-chat/agent-runs';
import { agentDisplayName } from '../agents/agent-texts';
import { NhAssistantAccountNames } from '../nh-assistant-account-names';
import { startNhAssistantAdminTranslations } from '../i18n/nh-assistant-admin-translations';
import { nhAssistantLoweredByText } from './without-approval-lowered-by';

/** Periods the view offers, in days up to today. */
export type NhAssistantWithoutApprovalReportPeriod = 7 | 30 | 90;

/** The switch of one agent for one kind of action, which the view asks its host to open. */
export interface NhAssistantWithoutApprovalSwitchTarget {
  agentId: string;
  toolId: string;
}

/** One agent's runs of one kind of action in the period, added up over its days. */
export interface NhAssistantWithoutApprovalKindRow {
  toolId: string;
  agentId: string;
  runs: number;
  succeeded: number;
  failed: number;
  stale: number;
  uncertain: number;
  refused: number;
  pending: number;
  /** The most runs on one day of the period. */
  busiestDay: number;
  /** The daily maximum in effect now: the switch's, or else the application's; `null` without either. */
  maxRunsPerDay: number | null;
}

/** The runs the view lists first; "Show more runs" asks for the most the server lists. */
const firstRuns = 200;

/** The actor the platform changes a switch as, such as after a fallback to shadow. */
const platformActor = 'assistant-system';

const dayMs = 24 * 60 * 60 * 1000;

let nextId = 0;

/**
 * The view "Ran on its own" across agents, for administrators (AO-12, `GET admin/without-approval/report`):
 * the application's setting in effect; per kind of action and agent the runs without approval in the period
 * with their outcomes, the busiest day against the daily maximum; the switches that are not off; the switches
 * the platform returned to shadow, with their reason and time; the history of the switches in the period (AO-30):
 * every version that put one live, raised it to shadow, lowered it or let it fall back, from which mode to which, by
 * whom and when; and the newest runs with the version of the switch that let them run and their source and outcome. "Show the run" opens a run's whole result in
 * `nh-assistant-run-result`, as the runs view does, and "Open the conversation" opens the agent's thread of
 * the call in the assistant panel. Filters on agent, kind of action and period. The view only reads; a switch
 * changes on the agent's Rollout, which `openSwitch` asks the host to open, as the administration page does.
 */
@Component({
  selector: 'nh-assistant-admin-without-approval-report',
  standalone: true,
  hostDirectives: [NhAssistantTokensDirective],
  imports: [DatePipe, TranslatePipe, NhAssistantTranslatePipe, NhAssistantIconComponent, NhAssistantRunResultComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './nh-assistant-admin-without-approval-report.component.html',
  styleUrls: ['../nh-assistant-admin-shared.scss', './nh-assistant-admin-without-approval-report.component.scss']
})
export class NhAssistantAdminWithoutApprovalReportComponent {
  private readonly admin = inject(NhAssistantAdminApiService);
  private readonly translate = inject(TranslateService);
  private readonly panel = inject(NhAssistantPanelService, { optional: true });
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly subscriptions = new Subscription();
  private subscription?: Subscription;

  /** The administrator asks to change a switch, on the agent's Rollout. */
  readonly openSwitch = output<NhAssistantWithoutApprovalSwitchTarget>();

  readonly id = `nh-assistant-without-approval-report-${nextId++}`;
  readonly periods: readonly NhAssistantWithoutApprovalReportPeriod[] = [7, 30, 90];
  readonly period = signal<NhAssistantWithoutApprovalReportPeriod>(30);
  readonly agentFilter = signal('');
  readonly toolFilter = signal('');
  readonly maxRuns = signal(firstRuns);
  readonly allRuns = NH_ASSISTANT_WITHOUT_APPROVAL_REPORT_MAX_RUNS;

  readonly loading = signal(true);
  readonly error = signal<NhAssistantError | null>(null);
  readonly errorKeys = computed(() => nhAssistantErrorKeys(this.error()));
  /** The filters the server refused, by field (`agentId`, `toolId`, `from`). */
  readonly fieldErrors = computed(() => this.error()?.fieldErrors ?? {});
  readonly codeKeys = nhAssistantCodeKeys;
  readonly report = signal<WithoutApprovalReport | null>(null);
  /** The agents and tools of the administration, for names and the filters; empty when they cannot be read. */
  readonly agents = signal<readonly AdminAgent[]>([]);
  readonly tools = signal<readonly ToolCatalogEntry[]>([]);
  /** The run whose whole result is shown instead of the view. */
  readonly opened = signal<WithoutApprovalReportRun | null>(null);
  readonly names = new NhAssistantAccountNames();

  readonly setting = computed(() => this.report()?.setting ?? null);
  /** AO-24: which layer lowered the setting (code, configuration or the application's own setting), when it is lowered. */
  readonly loweredBy = computed(() => nhAssistantLoweredByText(this.setting()));
  readonly rows = computed(() => kindRows(this.report()));
  readonly runs = computed(() => this.report()?.runs ?? []);
  readonly switches = computed(() => this.report()?.switches ?? []);
  readonly fallbacks = computed(() => this.report()?.fallbacks ?? []);
  /** AO-30: the history of the switches in the period, newest first; empty from an older server. */
  readonly changes = computed(() => this.report()?.changes ?? []);
  /** The agents a filter offers: those of the administration and any the report names, by name. */
  readonly agentOptions = computed(() => {
    const ids = new Set(this.agents().filter(agent => !agent.shadowOf).map(agent => agent.id));
    for (const id of this.reportedIds(item => item.agentId)) {
      ids.add(id);
    }
    if (this.agentFilter()) {
      ids.add(this.agentFilter());
    }
    return [...ids]
      .map(id => ({ id, name: this.agentName(id) }))
      .sort((left, right) => left.name.localeCompare(right.name));
  });
  /** The kinds of action a filter offers: the tools whose code allows it, and any the report names. */
  readonly toolOptions = computed(() => {
    const ids = new Set(this.tools().filter(tool => tool.allowWithoutApproval === true).map(tool => tool.id));
    for (const id of this.reportedIds(item => item.toolId)) {
      ids.add(id);
    }
    if (this.toolFilter()) {
      ids.add(this.toolFilter());
    }
    return [...ids].sort((left, right) => left.localeCompare(right));
  });

  constructor() {
    startNhAssistantAdminTranslations();

    inject(DestroyRef).onDestroy(() => {
      this.subscription?.unsubscribe();
      this.subscriptions.unsubscribe();
    });
    // The names and the filters' choices; the view stays usable with ids when they cannot be read.
    this.subscriptions.add(this.admin.getAgents().subscribe({ next: agents => this.agents.set(agents), error: () => undefined }));
    this.subscriptions.add(this.admin.getTools().subscribe({ next: tools => this.tools.set(tools), error: () => undefined }));
    this.load();
  }

  /** Reads the report of the chosen period and filters. */
  load(): void {
    this.loading.set(true);
    this.error.set(null);
    this.subscription?.unsubscribe();
    this.subscription = this.admin
      .getWithoutApprovalReport({
        // The last day is today on the application's clock, which counts in UTC days.
        from: new Date(Date.now() - (this.period() - 1) * dayMs).toISOString().slice(0, 10),
        agentId: this.agentFilter() || undefined,
        toolId: this.toolFilter() || undefined,
        maxRuns: this.maxRuns()
      })
      .subscribe({
        next: report => {
          this.report.set(report);
          this.loading.set(false);
          this.names.load([...report.switches, ...(report.changes ?? [])].map(item => item.changedBy).filter(actor => actor !== platformActor));
        },
        error: (failure: unknown) => {
          this.report.set(null);
          this.loading.set(false);
          this.error.set(toNhAssistantError(failure));
        }
      });
  }

  onPeriod(event: Event): void {
    this.period.set(Number((event.target as HTMLSelectElement).value) as NhAssistantWithoutApprovalReportPeriod);
    this.maxRuns.set(firstRuns);
    this.load();
  }

  onAgent(event: Event): void {
    this.agentFilter.set((event.target as HTMLSelectElement).value);
    this.maxRuns.set(firstRuns);
    this.load();
  }

  onTool(event: Event): void {
    this.toolFilter.set((event.target as HTMLSelectElement).value);
    this.maxRuns.set(firstRuns);
    this.load();
  }

  /** Lists as many runs of the period as the server lists. */
  showMoreRuns(): void {
    this.maxRuns.set(this.allRuns);
    this.load();
  }

  /** Opens a run's whole result in place of the view, as the runs view does. */
  openRun(run: WithoutApprovalReportRun): void {
    this.opened.set(run);
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLButtonElement>('[data-report-back]')?.focus(), { injector: this.injector });
  }

  /** Returns to the view and to the action of the run that was open. */
  closeRun(): void {
    const id = this.opened()?.id;
    this.opened.set(null);
    afterNextRender(() => {
      const action = Array.from(this.host.nativeElement.querySelectorAll<HTMLButtonElement>('[data-report-open-run]'))
        .find(item => item.dataset['reportOpenRun'] === id);
      action?.focus();
    }, { injector: this.injector });
  }

  /** Opens the agent's thread of a call in the assistant panel. */
  openConversation(conversationId: string): void {
    this.panel?.open(conversationId);
  }

  /** Asks the host to open the switch on the agent's Rollout. */
  open(target: { agentId: string; toolId: string }): void {
    this.openSwitch.emit({ agentId: target.agentId, toolId: target.toolId });
  }

  agentName(agentId: string): string {
    const agent = this.agents().find(item => item.id === agentId);
    return agent ? agentDisplayName(this.translate, agent) : agentId;
  }

  /** Who changed a switch: the platform, a person's name, or their account id while no name is known. */
  changedBy(item: { changedBy: string }): string {
    return item.changedBy === platformActor
      ? this.translate.instant('nh-assistant.admin.without-approval-report.platform') as string
      : this.names.nameOf(item.changedBy);
  }

  switchOf(fallback: WithoutApprovalFallback): WithoutApprovalReportSwitch | null {
    return this.switches().find(item => item.agentId === fallback.agentId && item.toolId === fallback.toolId) ?? null;
  }

  /** The error of a refused filter field, or `null`. */
  fieldError(field: string): string | null {
    return this.fieldErrors()[field]?.[0] ?? null;
  }

  private reportedIds(of: (item: { agentId: string; toolId: string }) => string): string[] {
    const report = this.report();
    if (!report) {
      return [];
    }
    return [...report.days, ...report.switches, ...report.fallbacks, ...(report.changes ?? [])].map(of);
  }
}

/** The report's days added up per kind of action and agent, by kind and then by most runs. */
function kindRows(report: WithoutApprovalReport | null): NhAssistantWithoutApprovalKindRow[] {
  if (!report) {
    return [];
  }

  const rows = new Map<string, NhAssistantWithoutApprovalKindRow>();
  for (const day of report.days) {
    const key = `${day.toolId}\u0000${day.agentId}`;
    const row = rows.get(key) ?? {
      toolId: day.toolId,
      agentId: day.agentId,
      runs: 0,
      succeeded: 0,
      failed: 0,
      stale: 0,
      uncertain: 0,
      refused: 0,
      pending: 0,
      busiestDay: 0,
      maxRunsPerDay: report.switches.find(item => item.agentId === day.agentId && item.toolId === day.toolId)?.maxRunsPerDayInEffect
        ?? report.setting.maxRunsPerDay
    };
    row.runs += day.runs;
    row.succeeded += day.succeeded;
    row.failed += day.failed;
    row.stale += day.stale;
    row.uncertain += day.uncertain;
    row.refused += day.refused;
    row.pending += day.pending;
    row.busiestDay = Math.max(row.busiestDay, day.runs);
    rows.set(key, row);
  }

  return [...rows.values()].sort((left, right) => left.toolId.localeCompare(right.toolId) || right.runs - left.runs || left.agentId.localeCompare(right.agentId));
}
