import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { TranslatePipe } from '@ngx-translate/core';
import { Subscription } from 'rxjs';
import {
  ApplicationDefaultPreferences,
  AssistantAddressForm,
  AssistantLanguageLevel,
  AssistantResponseLength,
  AssistantStyle,
  NH_ASSISTANT_LANGUAGE_LEVELS,
  NhAssistantAdminApiService,
  NhAssistantClientErrorCodes,
  NhAssistantError,
  ɵnhAssistantErrorKeys as nhAssistantErrorKeys,
  ɵNhAssistantIconComponent as NhAssistantIconComponent,
  ɵNhAssistantTokensDirective as NhAssistantTokensDirective,
  ɵNhAssistantTranslatePipe as NhAssistantTranslatePipe,
  ɵtoNhAssistantError as toNhAssistantError
} from '@newheap/platform-ai-chat';
import { NhAssistantAccountNames, NhAssistantAccountNamesErrorComponent } from '../nh-assistant-account-names';
import { startNhAssistantAdminTranslations } from '../i18n/nh-assistant-admin-translations';

let nextId = 0;

/**
 * Editor of the application's default preferences: the style, language level, form of address and
 * answer length of people who saved no preferences of their own. It shows the current version and who
 * saved it, and saves with optimistic concurrency through `expectedVersion`: when someone else saved
 * first, the administrator's choices stay in the form and the latest version can be loaded.
 */
@Component({
  selector: 'nh-assistant-admin-default-preferences',
  standalone: true,
  hostDirectives: [NhAssistantTokensDirective],
  imports: [DatePipe, TranslatePipe, NhAssistantTranslatePipe, NhAssistantIconComponent, NhAssistantAccountNamesErrorComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './nh-assistant-admin-default-preferences.component.html',
  styleUrl: '../nh-assistant-admin-shared.scss'
})
export class NhAssistantAdminDefaultPreferencesComponent {
  private readonly admin = inject(NhAssistantAdminApiService);
  private subscription?: Subscription;

  readonly id = `nh-assistant-admin-default-preferences-${nextId++}`;
  readonly styles: readonly AssistantStyle[] = ['default', 'direct', 'personal', 'detailed'];
  readonly addressForms: readonly AssistantAddressForm[] = ['informal', 'formal'];
  readonly responseLengths: readonly AssistantResponseLength[] = ['short', 'normal', 'long'];
  readonly languageLevels = NH_ASSISTANT_LANGUAGE_LEVELS;

  readonly loading = signal(true);
  readonly loadFailed = signal(false);
  readonly saving = signal(false);
  readonly saved = signal(false);
  readonly conflict = signal(false);
  readonly error = signal<NhAssistantError | null>(null);
  /** The defaults as the server holds them; version 0 while none are stored. */
  readonly stored = signal<ApplicationDefaultPreferences | null>(null);

  readonly style = signal<AssistantStyle>('default');
  readonly addressForm = signal<AssistantAddressForm>('informal');
  readonly responseLength = signal<AssistantResponseLength>('normal');
  /** `null` for no default level: people who chose none then get no language-level line. */
  readonly languageLevel = signal<AssistantLanguageLevel | null>(null);

  readonly dirty = computed(() => {
    const stored = this.stored();
    return !!stored && (stored.style !== this.style() || stored.addressForm !== this.addressForm() ||
      stored.responseLength !== this.responseLength() || (stored.languageLevel ?? null) !== this.languageLevel());
  });
  readonly canSave = computed(() => !this.loading() && !this.loadFailed() && !this.saving() && this.dirty());
  readonly errorKeys = computed(() => nhAssistantErrorKeys(this.error()));
  /** The name of the administrator who saved the defaults, once known, and why it is not. */
  readonly accountNames = new NhAssistantAccountNames();

  constructor() {
    startNhAssistantAdminTranslations();

    inject(DestroyRef).onDestroy(() => this.subscription?.unsubscribe());
    this.load(false);
  }

  /** Loads the latest version; with `keepChoices` the administrator's unsaved choices stay in the form. */
  load(keepChoices: boolean): void {
    this.loading.set(!keepChoices);
    this.loadFailed.set(false);
    this.subscription?.unsubscribe();
    this.subscription = this.admin.getDefaultPreferences().subscribe({
      next: defaults => {
        this.stored.set(defaults);
        if (!keepChoices) {
          this.apply(defaults);
        }
        this.accountNames.load([defaults.updatedBy]);
        this.conflict.set(false);
        this.error.set(null);
        this.loading.set(false);
      },
      error: () => {
        this.loading.set(false);
        this.loadFailed.set(true);
      }
    });
  }

  /** A person's name, or the id when the application does not know it. */
  nameOf(actorId: string | null | undefined): string {
    return this.accountNames.nameOf(actorId);
  }

  /** The account ID as the tooltip of a name shown in its place. */
  accountTitle(actorId: string | null | undefined): string | null {
    return this.accountNames.idTitleOf(actorId);
  }

  choose<T>(target: { set(value: T): void }, value: T): void {
    target.set(value);
    this.saved.set(false);
  }

  save(): void {
    const stored = this.stored();
    if (!this.canSave() || !stored) {
      return;
    }

    const languageLevel = this.languageLevel();
    this.saving.set(true);
    this.saved.set(false);
    this.error.set(null);
    this.subscription?.unsubscribe();
    this.subscription = this.admin.updateDefaultPreferences({
      style: this.style(),
      addressForm: this.addressForm(),
      responseLength: this.responseLength(),
      ...(languageLevel ? { languageLevel } : {}),
      expectedVersion: stored.version
    }).subscribe({
      next: updated => {
        this.stored.set(updated);
        this.apply(updated);
        this.accountNames.load([updated.updatedBy]);
        this.saving.set(false);
        this.saved.set(true);
      },
      error: (error: unknown) => {
        const failure = toNhAssistantError(error);
        this.saving.set(false);
        this.conflict.set(failure.code === NhAssistantClientErrorCodes.versionConflict);
        this.error.set(this.conflict() ? null : failure);
      }
    });
  }

  private apply(defaults: ApplicationDefaultPreferences): void {
    this.style.set(defaults.style);
    this.addressForm.set(defaults.addressForm);
    this.responseLength.set(defaults.responseLength);
    this.languageLevel.set(defaults.languageLevel ?? null);
  }
}
