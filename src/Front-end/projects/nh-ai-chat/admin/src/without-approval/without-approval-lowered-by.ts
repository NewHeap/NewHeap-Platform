import { WithoutApprovalSetting } from '@newheap/platform-ai-chat';

/** The text that says which layer lowered the application's setting of running without approval, with its name. */
export interface NhAssistantLoweredByText {
  key: string;
  params: { name: string };
}

/**
 * AO-24: why the application's setting reads lower than `allowed`: its code, the installation's configuration or
 * the application's own setting by the name its source reports; `null` while everything is allowed or an older
 * server does not say.
 */
export function nhAssistantLoweredByText(setting: WithoutApprovalSetting | null | undefined): NhAssistantLoweredByText | null {
  const layer = setting?.loweredBy;
  if (!setting || setting.mode === 'allowed' || !layer) {
    return null;
  }

  const kind = layer === 'code' || layer === 'configuration' ? layer : 'source';
  return { key: `nh-assistant.admin.without-approval-report.setting.lowered-by.${kind}`, params: { name: layer } };
}
