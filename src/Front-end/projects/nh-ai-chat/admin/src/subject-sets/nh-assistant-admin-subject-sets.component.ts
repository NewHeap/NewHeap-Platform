import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { TranslatePipe } from '@ngx-translate/core';
import { Subscription } from 'rxjs';
import {
  NH_ASSISTANT_SUBJECT_SET_LIMITS,
  NhAssistantAdminApiService,
  NhAssistantError,
  SubjectSet,
  SubjectSetDirection,
  SubjectSetPreview,
  SubjectSetRequest,
  SubjectSets,
  SubjectSetVersion,
  SubjectSource,
  SubjectSourceField,
  ɵnhAssistantErrorKeys as nhAssistantErrorKeys,
  ɵNhAssistantIconComponent as NhAssistantIconComponent,
  ɵNhAssistantTokensDirective as NhAssistantTokensDirective,
  ɵNhAssistantTranslatePipe as NhAssistantTranslatePipe,
  ɵtoNhAssistantError as toNhAssistantError
} from '@newheap/platform-ai-chat';
import { RunConfigErrors, fieldErrorKey, serverFieldErrors } from '../agents/run-config/run-config-shared';
import { startNhAssistantAdminTranslations } from '../i18n/nh-assistant-admin-translations';

/** A filter row of the form: a filter field of the source, one of its operators and the value. */
interface FilterRow {
  key: string;
  operator: string;
  value: string;
}

/** An order row of the form. */
interface OrderRow {
  key: string;
  direction: SubjectSetDirection;
}

/** The dash-case segments joined by dots of a set's name, as the server checks it. */
const setName = /^[a-z0-9]+(?:-[a-z0-9]+)*(?:\.[a-z0-9]+(?:-[a-z0-9]+)*)*$/;

let nextId = 0;

/**
 * Subject sets composed in the administration (AO-9): over a gateway resource that code declares as a
 * source, an administrator chooses the filters and order the gateway offers and the most subjects a tick
 * starts. A data schedule names a set as it names one in code, in the trigger form and the work setup; every
 * tick reads it with the gateway reads of the schedule's agent, so an agent never starts on an object it may
 * not read. The preview reads with the administrator's own rights. Sets keep their versions; a set a trigger
 * names stays until the trigger changes.
 */
@Component({
  selector: 'nh-assistant-admin-subject-sets',
  standalone: true,
  hostDirectives: [NhAssistantTokensDirective],
  imports: [DatePipe, TranslatePipe, NhAssistantTranslatePipe, NhAssistantIconComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './nh-assistant-admin-subject-sets.component.html',
  styleUrl: '../nh-assistant-admin-shared.scss'
})
export class NhAssistantAdminSubjectSetsComponent {
  private readonly admin = inject(NhAssistantAdminApiService);
  private subscription?: Subscription;
  private readonly actions = new Subscription();

  readonly id = `nh-assistant-admin-subject-sets-${nextId++}`;
  readonly limits = NH_ASSISTANT_SUBJECT_SET_LIMITS;
  readonly loading = signal(true);
  readonly loadFailed = signal(false);
  readonly view = signal<SubjectSets | null>(null);
  readonly sources = computed(() => this.view()?.sources ?? []);
  readonly sets = computed(() => this.view()?.sets ?? []);
  readonly availableSources = computed(() => this.sources().filter(source => source.available));

  /** `undefined`: the list; `null`: a new set; a set: its next version. */
  readonly editing = signal<SubjectSet | null | undefined>(undefined);
  readonly name = signal('');
  readonly description = signal('');
  readonly source = signal('');
  readonly filters = signal<FilterRow[]>([]);
  readonly order = signal<OrderRow[]>([]);
  readonly maxSubjects = signal('');
  readonly reason = signal('');
  readonly saving = signal(false);
  readonly errors = signal<RunConfigErrors>({});

  readonly preview = signal<SubjectSetPreview | null>(null);
  readonly previewing = signal(false);
  /** The set whose versions are open, with them once they loaded. */
  readonly versionsOf = signal<string | null>(null);
  readonly versions = signal<SubjectSetVersion[] | null>(null);
  readonly confirmingRemove = signal<string | null>(null);
  readonly error = signal<NhAssistantError | null>(null);
  readonly errorKeys = computed(() => nhAssistantErrorKeys(this.error()));

  readonly chosenSource = computed<SubjectSource | null>(() => this.sources().find(source => source.name === this.source()) ?? null);

  constructor() {
    startNhAssistantAdminTranslations();
    inject(DestroyRef).onDestroy(() => {
      this.subscription?.unsubscribe();
      this.actions.unsubscribe();
    });
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.loadFailed.set(false);
    this.subscription?.unsubscribe();
    this.subscription = this.admin.getSubjectSets().subscribe({
      next: view => {
        this.view.set(view);
        this.loading.set(false);
      },
      error: () => {
        this.loading.set(false);
        this.loadFailed.set(true);
      }
    });
  }

  create(): void {
    const first = this.availableSources()[0] ?? null;
    this.open(null, {
      name: '',
      description: '',
      source: first?.name ?? '',
      filters: [],
      order: [],
      maxSubjects: first ? String(Math.min(first.maxSubjectsPerTick, 10)) : ''
    });
  }

  edit(set: SubjectSet): void {
    this.open(set, {
      name: set.name,
      description: set.description,
      source: set.source,
      filters: set.filters.map(filter => ({ key: filter.key, operator: filter.operator, value: filter.value ?? '' })),
      order: set.orderBy.map(order => ({ key: order.key, direction: order.direction })),
      maxSubjects: String(set.maxSubjectsPerTick)
    });
  }

  cancel(): void {
    this.editing.set(undefined);
    this.preview.set(null);
    this.errors.set({});
    this.error.set(null);
  }

  setSource(name: string): void {
    this.source.set(name);
    // Fields belong to a source: another source starts without filters and order.
    this.filters.set([]);
    this.order.set([]);
    this.preview.set(null);
    const source = this.chosenSource();
    if (source && Number(this.maxSubjects()) > source.maxSubjectsPerTick) {
      this.maxSubjects.set(String(source.maxSubjectsPerTick));
    }
  }

  addFilter(): void {
    const field = this.chosenSource()?.filterFields[0];
    if (!field) {
      return;
    }
    this.filters.update(rows => [...rows, { key: field.key, operator: field.operators[0] ?? 'eq', value: field.enumValues?.[0] ?? '' }]);
  }

  setFilter(index: number, change: Partial<FilterRow>): void {
    this.filters.update(rows => rows.map((row, position) => {
      if (position !== index) {
        return row;
      }
      const next = { ...row, ...change };
      // Another field starts with its own first operator and value.
      if (change.key !== undefined && change.key !== row.key) {
        const field = this.fieldOf(change.key);
        next.operator = field?.operators[0] ?? next.operator;
        next.value = field?.enumValues?.[0] ?? '';
      }
      return next;
    }));
    this.preview.set(null);
  }

  removeFilter(index: number): void {
    this.filters.update(rows => rows.filter((_, position) => position !== index));
    this.preview.set(null);
  }

  addOrder(): void {
    const used = new Set(this.order().map(row => row.key));
    const key = this.chosenSource()?.orderFields.find(field => !used.has(field));
    if (key) {
      this.order.update(rows => [...rows, { key, direction: 'asc' }]);
    }
  }

  setOrder(index: number, change: Partial<OrderRow>): void {
    this.order.update(rows => rows.map((row, position) => position === index ? { ...row, ...change } : row));
    this.preview.set(null);
  }

  removeOrder(index: number): void {
    this.order.update(rows => rows.filter((_, position) => position !== index));
    this.preview.set(null);
  }

  fieldOf(key: string): SubjectSourceField | null {
    return this.chosenSource()?.filterFields.find(field => field.key === key) ?? null;
  }

  /** Reads the objects the definition selects now, with the administrator's own rights. */
  runPreview(): void {
    if (!this.check()) {
      return;
    }
    this.previewing.set(true);
    this.error.set(null);
    this.actions.add(this.admin.previewSubjectSet(this.request()).subscribe({
      next: preview => {
        this.preview.set(preview);
        this.previewing.set(false);
      },
      error: (error: unknown) => {
        this.previewing.set(false);
        this.fail(error);
      }
    }));
  }

  save(): void {
    if (!this.check()) {
      return;
    }
    const editing = this.editing();
    this.saving.set(true);
    this.error.set(null);
    this.actions.add(this.admin.saveSubjectSet(this.name().trim(), {
      ...this.request(),
      expectedVersion: editing?.version ?? null,
      reason: this.reason().trim() || null
    }).subscribe({
      next: saved => {
        this.saving.set(false);
        this.editing.set(undefined);
        this.preview.set(null);
        this.view.update(view => view ? {
          ...view,
          sets: [...view.sets.filter(set => set.name !== saved.name), { ...saved, usedBy: editing?.usedBy ?? saved.usedBy ?? [] }]
            .sort((left, right) => left.name.localeCompare(right.name))
        } : view);
      },
      error: (error: unknown) => {
        this.saving.set(false);
        this.fail(error);
      }
    }));
  }

  toggleVersions(set: SubjectSet): void {
    if (this.versionsOf() === set.name) {
      this.versionsOf.set(null);
      this.versions.set(null);
      return;
    }
    this.versionsOf.set(set.name);
    this.versions.set(null);
    this.actions.add(this.admin.getSubjectSetVersions(set.name).subscribe({
      next: versions => {
        if (this.versionsOf() === set.name) {
          this.versions.set(versions);
        }
      },
      error: (error: unknown) => this.error.set(toNhAssistantError(error))
    }));
  }

  remove(set: SubjectSet): void {
    this.confirmingRemove.set(null);
    this.error.set(null);
    this.actions.add(this.admin.removeSubjectSet(set.name, set.version).subscribe({
      complete: () => this.view.update(view => view ? { ...view, sets: view.sets.filter(item => item.name !== set.name) } : view),
      error: (error: unknown) => this.error.set(toNhAssistantError(error))
    }));
  }

  sourceOf(set: SubjectSet): SubjectSource | null {
    return this.sources().find(source => source.name === set.source) ?? null;
  }

  fieldError(field: string): string | null {
    return fieldErrorKey(this.errors()[field]);
  }

  value(event: Event): string {
    return (event.target as HTMLInputElement | HTMLSelectElement).value;
  }

  private open(set: SubjectSet | null, values: { name: string; description: string; source: string; filters: FilterRow[]; order: OrderRow[]; maxSubjects: string }): void {
    this.error.set(null);
    this.errors.set({});
    this.preview.set(null);
    this.reason.set('');
    this.name.set(values.name);
    this.description.set(values.description);
    this.source.set(values.source);
    this.filters.set(values.filters);
    this.order.set(values.order);
    this.maxSubjects.set(values.maxSubjects);
    this.editing.set(set);
  }

  private request(): SubjectSetRequest {
    return {
      description: this.description().trim(),
      source: this.source(),
      filters: this.filters().map(row => ({ key: row.key, operator: row.operator, value: row.value === '' ? null : row.value })),
      orderBy: this.order().map(row => ({ key: row.key, direction: row.direction })),
      maxSubjectsPerTick: Number(this.maxSubjects())
    };
  }

  /** The checks the form makes before it asks the server, which checks the fields against the gateway. */
  private check(): boolean {
    const errors: RunConfigErrors = {};
    const name = this.name().trim();
    if (this.editing() === null && (name === '' || !setName.test(name) || name.length > this.limits.name)) {
      errors['name'] = { code: name === '' ? 'required' : 'invalid' };
    }
    const description = this.description().trim();
    if (description === '') {
      errors['description'] = { code: 'required' };
    } else if (description.length > this.limits.description) {
      errors['description'] = { code: 'too-long', params: { max: this.limits.description } };
    }
    const source = this.chosenSource();
    if (!source) {
      errors['source'] = { code: 'required' };
    }
    const max = Number(this.maxSubjects());
    if (!Number.isInteger(max) || max < 1 || (source && max > source.maxSubjectsPerTick)) {
      errors['maxSubjectsPerTick'] = { code: 'between', params: { min: 1, max: source?.maxSubjectsPerTick ?? 1 } };
    }
    if (this.reason().trim().length > this.limits.reason) {
      errors['reason'] = { code: 'too-long', params: { max: this.limits.reason } };
    }
    this.errors.set(errors);
    return Object.keys(errors).length === 0;
  }

  private fail(error: unknown): void {
    const failure = toNhAssistantError(error);
    this.error.set(failure);
    this.errors.set(serverFieldErrors(failure));
  }
}
