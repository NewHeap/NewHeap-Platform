import { Routes } from '@angular/router';
import { provideNhAssistantMockApi } from '@newheap/platform-ai-chat/testing';
import { AssistantPlaygroundAccess, AssistantPlaygroundAccessPolicy } from './assistant-playground-access';
import {
  ASSISTANT_PLAYGROUND_ADMIN_ROUTE,
  ASSISTANT_PLAYGROUND_SCENARIO,
  PROJECT_ASSISTANT_ID
} from './assistant-playground.scenario';
import { provideSampleAssistant } from './sample-assistant.config';
import { provideSampleAgentMetadataEditors } from '../assistant-administration/sample-agent-metadata-editors';
import { inject } from '@angular/core';
import { SampleAuthService } from 'sample-project-management-common';

/**
 * The playground hosts its own assistant scope on the scripted mock API, so it works
 * without the assistant back-end. The root scope in `app.config.ts` uses the real API.
 */
export const ASSISTANT_PLAYGROUND_ROUTES: Routes = [
  {
    path: '',
    providers: [
      AssistantPlaygroundAccess,
      provideSampleAssistant({
        accessPolicy: AssistantPlaygroundAccessPolicy,
        defaultAgentId: PROJECT_ASSISTANT_ID,
        markdown: { enabled: true, utmSource: 'sample-portal' },
        // Executable host seam: the lab uses fixture text, uploads no recording and calls no provider.
        dictation: {transcribe: async request => {
          request.signal.throwIfAborted();
          return 'Sample dictation: review this draft before sending.';
        }},
        getStateScope: () => {
          const userId = inject(SampleAuthService).getAuthorization()?.user?.id;
          return userId ? `sample-playground:${userId}` : null;
        },
        adminRoute: ASSISTANT_PLAYGROUND_ADMIN_ROUTE
      }),
      provideNhAssistantMockApi(ASSISTANT_PLAYGROUND_SCENARIO)
    ],
    children: [
      {
        path: '',
        title: 'Assistant lab',
        loadComponent: () => import('./assistant-playground.component')
          .then(module => module.AssistantPlaygroundComponent)
      },
      {
        // The same scope as the playground, so administration changes show up in its panel.
        path: 'admin',
        title: 'Assistant administration',
        // SPM-313: the same editor of the cost center as the real administration, on the mock API.
        providers: [provideSampleAgentMetadataEditors()],
        loadComponent: () => import('./assistant-admin-page.component')
          .then(module => module.AssistantAdminPageComponent)
      },
      {
        // SPM-392: the portal's Alerts page on the mock API's alerts and notification choices.
        path: 'alerts',
        title: 'Alerts lab',
        loadComponent: () => import('../alerts/alerts-page.component')
          .then(module => module.AlertsPageComponent)
      }
    ]
  }
];
