import { EnvironmentProviders, inject, makeEnvironmentProviders, provideEnvironmentInitializer } from '@angular/core';
import { NhAssistantTranslationMerger } from './i18n/nh-assistant-translations';
import { NhAssistantMarkdownRenderer } from './internal/nh-assistant-markdown';
import {
  NH_ASSISTANT_ACCESS_POLICY,
  NH_ASSISTANT_CONFIG,
  NhAssistantAllowAllAccessPolicy,
  NhAssistantConfig
} from './nh-assistant.config';
import { NhAssistantAdminApiService } from './services/nh-assistant-admin-api.service';
import { NhAssistantAgentRunApiService } from './services/nh-assistant-agent-run-api.service';
import { NhAssistantAlertBadgeService } from './services/nh-assistant-alert-badge.service';
import { NhAssistantApiService } from './services/nh-assistant-api.service';
import { NhAssistantClientTools } from './services/nh-assistant-client-tools';
import { NhAssistantLiveService } from './services/nh-assistant-live.service';
import { NhAssistantMcpConnectService } from './services/nh-assistant-mcp-connect.service';
import { NhAssistantPushService } from './services/nh-assistant-push.service';
import { NhAssistantPanelService } from './services/nh-assistant-panel.service';
import { NhAssistantStore } from './services/nh-assistant.store';
import { NhAssistantSubjectSummaryService } from './services/nh-assistant-subject-summary.service';
import { NhAssistantUiState } from './services/nh-assistant-ui-state';
import { NhAssistantTransport } from './services/nh-assistant-transport';

/**
 * Registers the assistant client, store and panel for one application or route scope.
 * Call it once in the root providers; a route may call it again to host an isolated
 * assistant with its own configuration.
 */
export function provideNhAssistant(config: NhAssistantConfig): EnvironmentProviders {
  return makeEnvironmentProviders([
    { provide: NH_ASSISTANT_CONFIG, useValue: config },
    NhAssistantMarkdownRenderer,
    { provide: NH_ASSISTANT_ACCESS_POLICY, useClass: config.accessPolicy ?? NhAssistantAllowAllAccessPolicy },
    NhAssistantTransport,
    NhAssistantApiService,
    NhAssistantAdminApiService,
    NhAssistantAgentRunApiService,
    NhAssistantLiveService,
    NhAssistantPushService,
    // The handlers of client tools that provideNhAssistantClientTools registers in the same scope.
    NhAssistantClientTools,
    NhAssistantStore,
    NhAssistantUiState,
    NhAssistantPanelService,
    NhAssistantSubjectSummaryService,
    NhAssistantMcpConnectService,
    NhAssistantAlertBadgeService,
    // A redirect-mode MCP authorization returns to the page with its outcome in the fragment. Every
    // outcome, a failure to complete it included, arrives in `NhAssistantMcpConnectService.returned`,
    // where the connection screens show it.
    ...(config.mcpConnectMode === 'redirect'
      ? [provideEnvironmentInitializer(() => {
        inject(NhAssistantMcpConnectService).completeReturn().subscribe();
      })]
      : []),
    ...(config.translations === 'host'
      ? []
      : [provideEnvironmentInitializer(() => inject(NhAssistantTranslationMerger).start())])
  ]);
}
