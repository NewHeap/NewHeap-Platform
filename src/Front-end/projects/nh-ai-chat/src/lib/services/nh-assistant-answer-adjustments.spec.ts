import { AssistantPreferences } from '../models/assistant-admin.models';
import { nhAssistantAdjustedPreferences } from './nh-assistant-answer-adjustments';

const base: AssistantPreferences = { style: 'direct', addressForm: 'formal', responseLength: 'normal', customInstructions: 'Use tables.' };

describe('nhAssistantAdjustedPreferences', () => {
  it('moves the language level one step towards plain or technical', () => {
    expect(nhAssistantAdjustedPreferences({ ...base, languageLevel: 'technical' }, 'simpler')?.languageLevel).toBe('professional');
    expect(nhAssistantAdjustedPreferences({ ...base, languageLevel: 'professional' }, 'simpler')?.languageLevel).toBe('plain');
    expect(nhAssistantAdjustedPreferences({ ...base, languageLevel: 'plain' }, 'more-technical')?.languageLevel).toBe('professional');
    expect(nhAssistantAdjustedPreferences({ ...base, languageLevel: 'professional' }, 'more-technical')?.languageLevel).toBe('technical');
  });

  it('goes from no level straight to the end the person asks for', () => {
    expect(nhAssistantAdjustedPreferences(base, 'simpler')?.languageLevel).toBe('plain');
    expect(nhAssistantAdjustedPreferences({ ...base, languageLevel: null }, 'more-technical')?.languageLevel).toBe('technical');
  });

  it('moves the answer length one step and keeps the other preferences', () => {
    expect(nhAssistantAdjustedPreferences(base, 'shorter')).toEqual({ ...base, responseLength: 'short' });
    expect(nhAssistantAdjustedPreferences(base, 'more-detail')).toEqual({ ...base, responseLength: 'long' });
    expect(nhAssistantAdjustedPreferences({ ...base, responseLength: 'long', languageLevel: 'plain', languageLevelChosen: true }, 'shorter'))
      .toEqual({ ...base, responseLength: 'normal', languageLevel: 'plain' });
  });

  it('has no step left at the end of a scale', () => {
    expect(nhAssistantAdjustedPreferences({ ...base, languageLevel: 'plain' }, 'simpler')).toBeNull();
    expect(nhAssistantAdjustedPreferences({ ...base, languageLevel: 'technical' }, 'more-technical')).toBeNull();
    expect(nhAssistantAdjustedPreferences({ ...base, responseLength: 'short' }, 'shorter')).toBeNull();
    expect(nhAssistantAdjustedPreferences({ ...base, responseLength: 'long' }, 'more-detail')).toBeNull();
  });

  it('steps from the application default level and leaves it the application\'s when the length changes', () => {
    const followsDefault: AssistantPreferences = {
      ...base, languageLevel: 'professional', chosen: false, languageLevelChosen: false,
      applicationDefaults: { style: 'direct', addressForm: 'formal', responseLength: 'normal', languageLevel: 'professional' }
    };

    // The server's own fields never go back in the request.
    expect(nhAssistantAdjustedPreferences(followsDefault, 'simpler')).toEqual({ ...base, languageLevel: 'plain' });
    expect(nhAssistantAdjustedPreferences(followsDefault, 'shorter')).toEqual({ ...base, responseLength: 'short' });
  });
});
