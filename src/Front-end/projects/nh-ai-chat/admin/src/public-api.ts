/*
 * Public API surface of @newheap/platform-ai-chat/admin.
 *
 * The administration page is a separate entry point so hosts load it only on their lazy
 * admin route and the chat panel stays small. Its texts come with it for the same reason.
 */
export { NH_ASSISTANT_ADMIN_TRANSLATIONS, NhAssistantAdminTranslationMerger } from './i18n/nh-assistant-admin-translations';
export * from './nh-assistant-admin.component';
export * from './nh-assistant-admin-location';
export * from './context/nh-assistant-admin-context.component';
export * from './context/nh-assistant-admin-default-preferences.component';
export * from './agents/nh-assistant-admin-agents.component';
export * from './agents/nh-assistant-admin-agent-editor.component';
export * from './agents/metadata/nh-assistant-agent-metadata-slot';
export * from './agents/metadata/nh-assistant-agent-metadata.component';
export * from './agents/nh-assistant-agent-evaluation.component';
export * from './agents/nh-assistant-agent-feedback-report.component';
export * from './agents/nh-assistant-agent-composition-activity.component';
export * from './agents/nh-assistant-agent-run-history.component';
export * from './agents/nh-assistant-agent-run-configuration.component';
export { NhAssistantWithoutApprovalActionComponent } from './agents/page/nh-assistant-without-approval-action.component';
export * from './proposal-kinds/nh-assistant-admin-proposal-kinds.component';
export * from './proposal-kinds/nh-assistant-routine-candidate-row.component';
export * from './without-approval/nh-assistant-admin-without-approval-report.component';
export * from './schedule/nh-assistant-admin-schedule.component';
export * from './alert-kinds/nh-assistant-admin-alert-kinds.component';
export * from './subject-sets/nh-assistant-admin-subject-sets.component';
export * from './mcp/nh-assistant-admin-mcp-servers.component';
export * from './mcp/nh-assistant-admin-mcp-server-editor.component';
export * from './mcp/nh-assistant-admin-mcp-tools.component';
export * from './http/nh-assistant-admin-http-connections.component';
export * from './http/nh-assistant-admin-http-connection-editor.component';
