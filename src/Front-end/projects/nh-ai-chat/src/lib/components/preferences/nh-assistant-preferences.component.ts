import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, output, signal } from '@angular/core';
import { TranslatePipe } from '@ngx-translate/core';
import { Subscription } from 'rxjs';
import {
  AssistantAddressForm,
  AssistantLanguageLevel,
  AssistantPreferences,
  AssistantResponseLength,
  AssistantStyle,
  NH_ASSISTANT_LANGUAGE_LEVELS
} from '../../models/assistant-admin.models';
import { nhAssistantErrorKeys, toNhAssistantError } from '../../internal/nh-assistant-errors';
import { NhAssistantIconComponent } from '../../internal/nh-assistant-icon.component';
import { NhAssistantMcpConnectionsComponent } from './nh-assistant-mcp-connections.component';
import { NhAssistantPushSwitchComponent } from '../../internal/nh-assistant-push-switch.component';
import { NhAssistantTranslatePipe } from '../../internal/nh-assistant-translate.pipe';
import { NhAssistantApiService } from '../../services/nh-assistant-api.service';
import { NhAssistantPushService } from '../../services/nh-assistant-push.service';
import { NhAssistantError } from '../../services/nh-assistant.store';
import { NhAssistantTokensDirective } from '../../internal/nh-assistant-tokens';

/** Maximum length of the user's own instructions. */
export const NH_ASSISTANT_MAX_CUSTOM_INSTRUCTIONS = 1_000;

let nextId = 0;

/**
 * The user's own assistant preferences: desktop notifications, background use of MCP servers
 * with the user's own account, style, language level, form of address, answer length and optional
 * instructions. Notifications and background use apply immediately; the other
 * preferences steer style only and are saved together, below the application context and
 * agent instructions. The language level is optional: each level shows a description and an example
 * answer, and none is selected until the person, or the application's default, chose one. Until the
 * person saves preferences of their own, the form shows the application's defaults, and every choice
 * that is the application's default says so.
 */
@Component({
  selector: 'nh-assistant-preferences',
  standalone: true,
  hostDirectives: [NhAssistantTokensDirective],
  imports: [TranslatePipe, NhAssistantTranslatePipe, NhAssistantIconComponent, NhAssistantMcpConnectionsComponent, NhAssistantPushSwitchComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './nh-assistant-preferences.component.html',
  styleUrl: './nh-assistant-preferences.component.scss'
})
export class NhAssistantPreferencesComponent {
  private readonly api = inject(NhAssistantApiService);
  /** @deprecated The push switch is shown by an internal component; use `NhAssistantPushService` directly. */
  readonly push = inject(NhAssistantPushService);
  private subscription?: Subscription;

  /** Emitted when the user leaves the preferences. */
  readonly closed = output<void>();
  /** Emitted with the stored preferences after a successful save. */
  readonly saved = output<AssistantPreferences>();

  readonly id = `nh-assistant-preferences-${nextId++}`;
  readonly styles: readonly AssistantStyle[] = ['default', 'direct', 'personal', 'detailed'];
  readonly addressForms: readonly AssistantAddressForm[] = ['informal', 'formal'];
  readonly responseLengths: readonly AssistantResponseLength[] = ['short', 'normal', 'long'];
  readonly languageLevels = NH_ASSISTANT_LANGUAGE_LEVELS;
  readonly maxInstructions = NH_ASSISTANT_MAX_CUSTOM_INSTRUCTIONS;

  readonly loading = signal(true);
  readonly loadFailed = signal(false);
  readonly saving = signal(false);
  readonly savedMessage = signal(false);
  readonly error = signal<NhAssistantError | null>(null);

  readonly style = signal<AssistantStyle>('default');
  readonly addressForm = signal<AssistantAddressForm>('informal');
  readonly responseLength = signal<AssistantResponseLength>('normal');
  /** The chosen language level; `null` while there is none, when no option is selected. */
  readonly languageLevel = signal<AssistantLanguageLevel | null>(null);
  readonly customInstructions = signal('');
  private readonly stored = signal<AssistantPreferences | null>(null);
  /** The person picked a language level in this form, also when it is the one already shown. */
  private readonly languageLevelPicked = signal(false);
  /** The application's default preferences, which the choices mark; `null` while it has none. */
  readonly applicationDefaults = computed(() => this.stored()?.applicationDefaults ?? null);

  readonly instructionsLength = computed(() => this.customInstructions().length);
  readonly tooLong = computed(() => this.instructionsLength() > this.maxInstructions);
  readonly dirty = computed(() => {
    const stored = this.stored();
    return !stored || stored.style !== this.style() || stored.addressForm !== this.addressForm() ||
      stored.responseLength !== this.responseLength() || (stored.languageLevel ?? null) !== this.languageLevel() ||
      // Picking the level the application's default shows makes it the person's own.
      (this.languageLevelPicked() && stored.languageLevelChosen === false) ||
      (stored.customInstructions ?? '') !== this.customInstructions();
  });
  readonly canSave = computed(() => !this.loading() && !this.saving() && !this.tooLong() && this.dirty());
  readonly errorKeys = computed(() => nhAssistantErrorKeys(this.error()));

  constructor() {
    inject(DestroyRef).onDestroy(() => this.subscription?.unsubscribe());
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.loadFailed.set(false);
    this.subscription?.unsubscribe();
    this.subscription = this.api.getPreferences().subscribe({
      next: preferences => {
        this.apply(preferences);
        this.loading.set(false);
      },
      error: () => {
        this.loading.set(false);
        this.loadFailed.set(true);
      }
    });
  }

  /** Shows why desktop notifications could not be turned on or off. */
  onPushFailed(error: unknown): void {
    this.error.set(toNhAssistantError(error));
  }

  /**
   * Turns desktop notifications on or off; turning them on asks the browser for permission.
   * @deprecated The push switch is shown by an internal component; call `NhAssistantPushService.setEnabled`.
   */
  async toggleNotifications(event: Event): Promise<void> {
    const enabled = (event.target as HTMLInputElement).checked;
    this.error.set(null);
    try {
      await this.push.setEnabled(enabled);
    } catch (error) {
      this.onPushFailed(error);
    }
  }

  onInstructionsInput(event: Event): void {
    this.customInstructions.set((event.target as HTMLTextAreaElement).value);
    this.savedMessage.set(false);
  }

  choose<T>(target: { set(value: T): void }, value: T): void {
    target.set(value);
    this.savedMessage.set(false);
  }

  /** Picks a language level; from then on it is the person's own, not the application's default. */
  chooseLanguageLevel(level: AssistantLanguageLevel): void {
    this.languageLevelPicked.set(true);
    this.choose(this.languageLevel, level);
  }

  save(): void {
    if (!this.canSave()) {
      return;
    }

    const instructions = this.customInstructions().trim();
    // A level the person did not pick, shown because it is the application's default, stays the
    // application's: saving another preference does not pin it.
    const languageLevel = this.languageLevelPicked() || this.stored()?.languageLevelChosen !== false ? this.languageLevel() : null;
    const preferences: AssistantPreferences = {
      style: this.style(),
      addressForm: this.addressForm(),
      responseLength: this.responseLength(),
      customInstructions: instructions.length > 0 ? instructions : null,
      // Left out without a level, so the request is the one of before the level existed.
      ...(languageLevel ? { languageLevel } : {})
    };

    this.saving.set(true);
    this.error.set(null);
    this.savedMessage.set(false);
    this.subscription?.unsubscribe();
    this.subscription = this.api.updatePreferences(preferences).subscribe({
      next: stored => {
        this.apply(stored);
        this.saving.set(false);
        this.savedMessage.set(true);
        this.saved.emit(stored);
      },
      error: (error: unknown) => {
        this.saving.set(false);
        this.error.set(toNhAssistantError(error));
      }
    });
  }

  private apply(preferences: AssistantPreferences): void {
    this.stored.set(preferences);
    this.style.set(preferences.style);
    this.addressForm.set(preferences.addressForm);
    this.responseLength.set(preferences.responseLength);
    this.languageLevel.set(preferences.languageLevel ?? null);
    this.languageLevelPicked.set(false);
    this.customInstructions.set(preferences.customInstructions ?? '');
  }
}
