/**
 * The sections of the administration page: its agents, the kinds of action they propose over all
 * agents, what ran without approval over all agents ("Ran on its own"), what starts the agents when
 * ("Schedule"), the kinds of alert the application declares, its connections to MCP servers and the
 * application context.
 */
export type NhAssistantAdminTab = 'context' | 'agents' | 'proposal-kinds' | 'without-approval' | 'schedule' | 'alert-kinds' | 'subject-sets' | 'mcp-servers';

/**
 * The tabs of one agent's page: its overview, what it is built of, what of it is not live yet and
 * its activity.
 */
export type NhAssistantAgentTab = 'overview' | 'build' | 'rollout' | 'activity';

/** The tabs of an agent's page in their order. */
export const NH_ASSISTANT_AGENT_TABS: readonly NhAssistantAgentTab[] = ['overview', 'build', 'rollout', 'activity'];

/**
 * The views of a new agent in the agents section (AO-31): `form`, "New agent", which asks first for the agent's
 * profile and continues on its page, and `with-help`, "New agent with help", the agent builder's chat for a new
 * agent while the application has the builder switched on.
 */
export type NhAssistantNewAgentView = 'form' | 'with-help';

/** The views of a new agent in their order. */
export const NH_ASSISTANT_NEW_AGENT_VIEWS: readonly NhAssistantNewAgentView[] = ['form', 'with-help'];

/**
 * Where the administration is: its section and, on the agents section, the agent whose page is open
 * with its tab, or the view of a new agent (AO-31). A host that keeps this in its URL binds it to `location` of `nh-assistant-admin` and
 * follows `locationChange`, so a link or the browser's back button opens the same page.
 */
export interface NhAssistantAdminLocation {
  tab: NhAssistantAdminTab;
  /** The agent whose page is open; `null` for the list of agents. */
  agentId: string | null;
  /** The tab of the agent's page; `null` for the list of agents. */
  agentTab: NhAssistantAgentTab | null;
  /**
   * On the agents section without an agent: the view of a new agent that is open (AO-31), "New agent" or "New agent
   * with help"; missing or `null` for the list. `locationChange` names it only while such a view is open, so a host
   * that does not keep it reports the same locations as before.
   */
  newAgent?: NhAssistantNewAgentView | null;
}

/** Reads the view of a new agent from a URL parameter; anything else is none (AO-31). */
export function nhAssistantNewAgentView(value: string | null | undefined): NhAssistantNewAgentView | null {
  return NH_ASSISTANT_NEW_AGENT_VIEWS.find(view => view === value) ?? null;
}

/** Reads an agent tab from a URL parameter; anything else is the overview. */
export function nhAssistantAgentTab(value: string | null | undefined): NhAssistantAgentTab {
  return NH_ASSISTANT_AGENT_TABS.find(tab => tab === value) ?? 'overview';
}
