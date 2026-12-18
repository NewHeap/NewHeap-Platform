import { Signal, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router } from '@angular/router';
import { NhAssistantAdminLocation, NhAssistantAdminTab, nhAssistantAgentTab, nhAssistantNewAgentView } from '@newheap/platform-ai-chat/admin';

/**
 * The sections a link may name besides the agents. A host that switches over `NhAssistantAdminTab`
 * exhaustively adds a section the library adds, as `without-approval` (SPM-413) and `schedule` (SPM-419) were.
 */
const sections: readonly NhAssistantAdminTab[] = ['proposal-kinds', 'without-approval', 'schedule', 'alert-kinds', 'subject-sets', 'mcp-servers', 'context'];

/** Where the administration is, as the page's URL keeps it, and how a navigation in it updates the URL. */
export interface SampleAssistantAdminLocation {
  location: Signal<NhAssistantAdminLocation>;
  follow(location: NhAssistantAdminLocation): void;
}

/**
 * SPM-253: keeps the administration's section, the open agent and its tab in the URL's query
 * (`?section=…&agent=…&view=…`), so a link opens the same agent page and the browser's back button
 * returns to the previous one. AO-31: `?new=form` opens "New agent" and `?new=with-help` "New agent
 * with help", so a link or the application's own button opens them without pressing the administration's
 * buttons. Call it in the injection context of the page that hosts `nh-assistant-admin`; bind `location`
 * to its `location` and `follow` to its `locationChange`.
 */
export function sampleAssistantAdminLocation(): SampleAssistantAdminLocation {
  const route = inject(ActivatedRoute);
  const router = inject(Router);
  const query = toSignal(route.queryParamMap, { initialValue: route.snapshot.queryParamMap });

  const location = computed<NhAssistantAdminLocation>(() => {
    const params = query();
    const section = params.get('section');
    const agentId = params.get('agent');
    return {
      // SPM-279: `?section=proposal-kinds` opens the view per kind of action over all agents,
      // SPM-392 `?section=alert-kinds` the administration of the kinds of alert, SPM-413
      // `?section=without-approval` what ran without approval over all agents ("Ran on its own"),
      // SPM-419 `?section=schedule` what starts the agents when ("Schedule"), and SPM-417
      // `?section=subject-sets` the subject sets composed over the gateway's project resources.
      tab: sections.find(item => item === section) ?? 'agents',
      agentId,
      agentTab: agentId ? nhAssistantAgentTab(params.get('view')) : null,
      // AO-31: the views of a new agent, on the agents section without an open agent.
      newAgent: agentId ? null : nhAssistantNewAgentView(params.get('new'))
    };
  });

  return {
    location,
    follow: next => {
      void router.navigate([], {
        relativeTo: route,
        queryParams: {
          section: next.tab === 'agents' ? null : next.tab,
          agent: next.agentId,
          view: next.agentId && next.agentTab !== 'overview' ? next.agentTab : null,
          new: next.newAgent ?? null
        },
        queryParamsHandling: 'merge'
      });
    }
  };
}
