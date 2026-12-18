import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, computed, inject, input, output, signal } from '@angular/core';
import { TranslatePipe } from '@ngx-translate/core';
import { Observable, Subscription } from 'rxjs';
import {
  DataTrigger,
  NhAssistantAdminApiService,
  NhAssistantError,
  WebhookTriggerSecret,
  ɵnhAssistantErrorKeys as nhAssistantErrorKeys,
  ɵNhAssistantIconComponent as NhAssistantIconComponent,
  ɵNhAssistantTokensDirective as NhAssistantTokensDirective,
  ɵNhAssistantTranslatePipe as NhAssistantTranslatePipe,
  ɵtoNhAssistantError as toNhAssistantError
} from '@newheap/platform-ai-chat';

let nextId = 0;

/**
 * The address and the secret of a webhook trigger defined as data (AO-10). The address is stable for the
 * trigger; the external system signs `{timestamp}.{deliveryId}.{body}` with HMAC-SHA256 and the secret and
 * sends `X-NH-Timestamp`, `X-NH-Delivery` and `X-NH-Signature`. The secret is given out once: an
 * administrator fetches it after the trigger was created or imported, or rotates it for a new one, which
 * keeps the previous secret valid for a while. The secret shows only in this panel until the administrator
 * closes it; it is never kept elsewhere, logged or shown again. With `reveal` the panel fetches the secret of
 * a trigger that was just created at once.
 */
@Component({
  selector: 'nh-assistant-webhook-trigger',
  standalone: true,
  hostDirectives: [NhAssistantTokensDirective],
  imports: [DatePipe, TranslatePipe, NhAssistantTranslatePipe, NhAssistantIconComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './nh-assistant-webhook-trigger.component.html',
  styleUrls: ['../../nh-assistant-admin-shared.scss', './run-config-forms.scss'],
  styles: [`code { overflow-wrap: anywhere; word-break: break-all; }`]
})
export class NhAssistantWebhookTriggerComponent implements OnInit {
  private readonly admin = inject(NhAssistantAdminApiService);
  private subscription?: Subscription;

  readonly agentId = input.required<string>();
  readonly trigger = input.required<DataTrigger>();
  /** Fetch the secret at once: the trigger was just created, and its secret waits to be shown once. */
  readonly reveal = input(false);
  /** The secret was fetched or rotated: the trigger's state changed. */
  readonly changed = output<void>();

  readonly id = `nh-assistant-webhook-trigger-${nextId++}`;
  readonly busy = signal(false);
  readonly error = signal<NhAssistantError | null>(null);
  readonly errorKeys = computed(() => nhAssistantErrorKeys(this.error()));
  /** The secret while this panel shows it; `null` once the administrator closed it. */
  readonly secret = signal<WebhookTriggerSecret | null>(null);
  readonly confirmingRotation = signal(false);
  /** What was copied last, for a short confirmation next to its button. */
  readonly copied = signal<'address' | 'secret' | null>(null);

  readonly webhook = computed(() => this.trigger().webhook ?? null);
  /**
   * The address a calling system posts to: the server's public address when it has one (AO-25), else the
   * assistant's API base this administration uses with the trigger's path.
   */
  readonly address = computed(() => this.webhook()?.address
    ?? this.admin.webhookAddress(this.webhook()?.path ?? `triggers/${this.trigger().triggerId}`));

  constructor() {
    inject(DestroyRef).onDestroy(() => {
      this.subscription?.unsubscribe();
      this.secret.set(null);
    });
  }

  ngOnInit(): void {
    if (this.reveal() && this.webhook()?.secretToFetch) {
      this.fetch();
    }
  }

  /** Gives out the secret that waits to be fetched; it shows once. */
  fetch(): void {
    this.run(this.admin.fetchWebhookSecret(this.agentId(), this.trigger().triggerId));
  }

  /** Replaces the secret with a new one, shown once; the previous one stays valid for a while. */
  rotate(): void {
    this.confirmingRotation.set(false);
    this.run(this.admin.rotateWebhookSecret(this.agentId(), this.trigger().triggerId));
  }

  /** The administrator stored the secret: it leaves the page. */
  close(): void {
    this.secret.set(null);
    this.copied.set(null);
  }

  async copy(what: 'address' | 'secret'): Promise<void> {
    const text = what === 'address' ? this.address() : this.secret()?.secret;
    if (!text) {
      return;
    }
    try {
      await navigator.clipboard.writeText(text);
      this.copied.set(what);
    } catch {
      // Without clipboard access the text stays selectable to copy by hand.
      this.copied.set(null);
    }
  }

  private run(request: Observable<WebhookTriggerSecret>): void {
    this.busy.set(true);
    this.error.set(null);
    this.copied.set(null);
    this.subscription?.unsubscribe();
    this.subscription = request.subscribe({
      next: secret => {
        this.busy.set(false);
        this.secret.set(secret);
        this.changed.emit();
      },
      error: (error: unknown) => {
        this.busy.set(false);
        this.error.set(toNhAssistantError(error));
      }
    });
  }
}
