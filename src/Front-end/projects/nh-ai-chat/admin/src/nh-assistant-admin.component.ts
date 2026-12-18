import { ChangeDetectionStrategy, Component, ElementRef, Injector, afterNextRender, computed, effect, inject, input, output, signal, untracked } from '@angular/core';
import { TranslatePipe } from '@ngx-translate/core';
import {
  ɵNhAssistantIconComponent as NhAssistantIconComponent,
  NhAssistantStore,
  ɵNhAssistantTokensDirective as NhAssistantTokensDirective
} from '@newheap/platform-ai-chat';
import { NhAssistantAdminAgentsComponent, NhAssistantAgentsLocation } from './agents/nh-assistant-admin-agents.component';
import { NhAssistantAdminContextComponent } from './context/nh-assistant-admin-context.component';
import { NhAssistantAdminDefaultPreferencesComponent } from './context/nh-assistant-admin-default-preferences.component';
import { NhAssistantAdminMcpServersComponent } from './mcp/nh-assistant-admin-mcp-servers.component';
import { NhAssistantAdminHttpConnectionsComponent } from './http/nh-assistant-admin-http-connections.component';
import { NhAssistantAdminProposalKindsComponent } from './proposal-kinds/nh-assistant-admin-proposal-kinds.component';
import { NhAssistantAdminAlertKindsComponent } from './alert-kinds/nh-assistant-admin-alert-kinds.component';
import { NhAssistantAdminSubjectSetsComponent } from './subject-sets/nh-assistant-admin-subject-sets.component';
import { NhAssistantWithoutApprovalActionComponent } from './agents/page/nh-assistant-without-approval-action.component';
import { NhAssistantAdminLocation, NhAssistantAdminTab, NhAssistantAgentTab } from './nh-assistant-admin-location';
import { startNhAssistantAdminTranslations } from './i18n/nh-assistant-admin-translations';
import {
  NhAssistantAdminWithoutApprovalReportComponent,
  NhAssistantWithoutApprovalSwitchTarget
} from './without-approval/nh-assistant-admin-without-approval-report.component';
import { NhAssistantAdminScheduleComponent, NhAssistantScheduleTriggerTarget } from './schedule/nh-assistant-admin-schedule.component';

let nextId = 0;

/**
 * The assistant administration page with the sections Agents, Kinds of action (how people decide
 * each kind of action over all agents, with candidates for running without approval), Ran on its own
 * (what ran without approval over all agents, AO-12), Schedule (what starts the agents when over all
 * agents, AO-12), Alerts (the kinds of alert in code with their
 * numbers and settings), Subject sets (sets of objects composed over the application's gateway resources
 * that data schedules start agents for, AO-9), Tools & connections (the MCP servers and, when the server has them, the HTTP
 * connections) and Application context, which also
 * holds the application's default preferences. The host routes to it and guards the route with its
 * admin permission; the component additionally shows a no-access state unless the server reports
 * `canAdminister`.
 *
 * It opens on `initialTab`, Agents unless the host chooses otherwise. A host that keeps the section
 * and the open agent in its URL binds them to `location` and follows `locationChange`, which reports
 * every navigation of the administrator: a section, an agent's page and its tab, the views "New agent" and "New agent
 * with help" (`newAgent`, AO-31), or the list. A
 * switch opened from Ran on its own opens its agent's Rollout, and a trigger opened from Schedule its
 * agent's Build, where the run configuration changes, reported the same way.
 */
@Component({
  selector: 'nh-assistant-admin',
  standalone: true,
  hostDirectives: [NhAssistantTokensDirective],
  imports: [
    TranslatePipe,
    NhAssistantIconComponent,
    NhAssistantAdminContextComponent,
    NhAssistantAdminDefaultPreferencesComponent,
    NhAssistantAdminAgentsComponent,
    NhAssistantAdminMcpServersComponent,
    NhAssistantAdminHttpConnectionsComponent,
    NhAssistantAdminProposalKindsComponent,
    NhAssistantAdminAlertKindsComponent,
    NhAssistantAdminSubjectSetsComponent,
    NhAssistantWithoutApprovalActionComponent,
    NhAssistantAdminWithoutApprovalReportComponent,
    NhAssistantAdminScheduleComponent
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './nh-assistant-admin.component.html',
  styleUrl: './nh-assistant-admin.component.scss'
})
export class NhAssistantAdminComponent {
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);
  readonly store = inject(NhAssistantStore);

  /** Section shown first, unless `location` names one. */
  readonly initialTab = input<NhAssistantAdminTab>('agents');
  /** Where to open, for example from the host's URL; missing parts keep what is shown. */
  readonly location = input<Partial<NhAssistantAdminLocation> | null>(null);
  /** The administrator moved to another section, agent page or tab. */
  readonly locationChange = output<NhAssistantAdminLocation>();

  readonly id = `nh-assistant-admin-${nextId++}`;
  readonly tabs: readonly NhAssistantAdminTab[] = ['agents', 'proposal-kinds', 'without-approval', 'schedule', 'alert-kinds', 'subject-sets', 'mcp-servers', 'context'];
  readonly activeTab = signal<NhAssistantAdminTab | null>(null);
  readonly ready = signal(false);
  /** An agent page opened from another section, such as a switch in Ran on its own; a new location wins. */
  private readonly openedAgent = signal<{ agentId: string; agentTab: NhAssistantAgentTab } | null>(null);
  /** The agent and tab the agents section opens, as `location` names them or another section opened them. */
  readonly agentId = computed(() => this.openedAgent()?.agentId ?? this.location()?.agentId ?? null);
  readonly agentTab = computed(() => this.openedAgent()?.agentTab ?? this.location()?.agentTab ?? null);
  /** AO-31: the view of a new agent the location names, unless another section opened an agent's page. */
  readonly newAgent = computed(() => this.openedAgent() ? null : this.location()?.newAgent ?? null);

  constructor() {
    startNhAssistantAdminTranslations();

    afterNextRender(() => {
      void this.store.initialize().then(() => this.ready.set(true));
    });

    // A new location from the host, such as the browser's back button, wins over the section chosen here.
    effect(() => {
      this.location();
      untracked(() => {
        this.activeTab.set(null);
        this.openedAgent.set(null);
      });
    });
  }

  selected(): NhAssistantAdminTab {
    return this.activeTab() ?? this.location()?.tab ?? this.initialTab();
  }

  select(tab: NhAssistantAdminTab): void {
    if (this.selected() === tab) {
      return;
    }
    this.activeTab.set(tab);
    this.openedAgent.set(null);
    this.locationChange.emit({ tab, agentId: null, agentTab: null });
  }

  /**
   * Opens the switch the administrator chose in Ran on its own on its agent's Rollout, where it changes,
   * and moves the focus to the Agents tab, as showing the MCP servers does.
   */
  openSwitch(target: NhAssistantWithoutApprovalSwitchTarget): void {
    this.openAgent(target.agentId, 'rollout');
  }

  /**
   * Opens the trigger the administrator chose in Schedule on its agent's Build, whose run configuration
   * lists and changes the agent's triggers, and moves the focus to the Agents tab, as opening a switch does.
   */
  openTrigger(target: NhAssistantScheduleTriggerTarget): void {
    this.openAgent(target.agentId, 'build');
  }

  /** The agents section reports where the administrator went in it. */
  onAgentsNavigated(location: NhAssistantAgentsLocation): void {
    this.locationChange.emit({ tab: 'agents', ...location });
  }

  /**
   * Shows the MCP servers, for example from an agent's flow that explains why a server is not used in
   * runs without a person, and moves the focus to their tab.
   */
  showMcpServers(): void {
    this.select('mcp-servers');
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>(`#${this.id}-tab-mcp-servers`)?.focus(), { injector: this.injector });
  }

  /** Opens an agent's page at a tab from another section, reports it and moves the focus to the Agents tab. */
  private openAgent(agentId: string, agentTab: NhAssistantAgentTab): void {
    this.activeTab.set('agents');
    this.openedAgent.set({ agentId, agentTab });
    this.locationChange.emit({ tab: 'agents', agentId, agentTab });
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>(`#${this.id}-tab-agents`)?.focus(), { injector: this.injector });
  }

  /** Arrow keys, Home and End move between tabs as the ARIA tabs pattern describes. */
  onTabKeydown(event: KeyboardEvent): void {
    const index = this.tabs.indexOf(this.selected());
    const last = this.tabs.length - 1;
    const targets: Record<string, number> = {
      ArrowRight: index === last ? 0 : index + 1,
      ArrowLeft: index === 0 ? last : index - 1,
      Home: 0,
      End: last
    };
    const next = targets[event.key];
    if (next === undefined) {
      return;
    }

    event.preventDefault();
    this.select(this.tabs[next]);
    this.host.nativeElement.querySelector<HTMLElement>(`#${this.id}-tab-${this.tabs[next]}`)?.focus();
  }
}
