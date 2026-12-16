import {
  NH_ASSISTANT_SUBJECT_SET_LIMITS,
  RunBlock,
  SubjectSet,
  SubjectSetFilter,
  SubjectSetOrder,
  SubjectSetPreview,
  SubjectSetRequest,
  SubjectSetVersion,
  SubjectSource,
  SubjectSourceField
} from '@newheap/platform-ai-chat';
import { NhAssistantMockResult, mockFailure as failure, mockSnapshot } from './nh-assistant-mock-admin-shared';
import { NhAssistantMockSubjectSetSetup } from './nh-assistant-mock.models';

/** The name of a subject set: dash-case segments joined by dots. */
const setName = /^[a-z0-9]+(?:-[a-z0-9]+)*(?:\.[a-z0-9]+(?:-[a-z0-9]+)*)*$/;

/** What the subject sets of the mock read about the rest of the administration. */
export interface NhAssistantMockSubjectSetHost {
  /** The names of the subject sets registered in code. */
  codeSets(): readonly string[];
  /** The data triggers that name a set, by agent and trigger. */
  usesOf(name: string): { agentId: string; triggerId: string }[];
  /** The display name the application gives an object, or `null`. */
  displayNameOf(subjectType: string, id: string): string | null;
}

/**
 * Subject sets composed in the administration (AO-9), as the server keeps them: `admin/subject-sets` with the
 * sources code declares, the sets with their append-only versions, a save, a removal and a preview. A scenario
 * names the sources and, per source, the objects the preview reads with the administrator's own rights; the
 * gateway's filters `==` (`eq`), `!=` (`neq`), `LIKE` (`contains`), `>=`, `>`, `<=` and `<` and its order apply
 * to them. Without
 * `admin.subjectSets` the sources and sets are empty, as on a server whose code declares no source.
 */
export class NhAssistantMockSubjectSets {
  private readonly sources: SubjectSource[];
  private readonly versions = new Map<string, SubjectSetVersion[]>();

  constructor(
    private readonly scenario: NhAssistantMockSubjectSetSetup | undefined,
    private readonly host: NhAssistantMockSubjectSetHost,
    private readonly now: () => string
  ) {
    this.sources = (scenario?.sources ?? []).map(source => ({
      idField: 'id',
      maxSubjectsPerTick: 100,
      available: true,
      title: source.name,
      filterFields: [],
      orderFields: [],
      ...structuredClone(source)
    }));
    for (const set of scenario?.sets ?? []) {
      this.versions.set(set.name, [{
        version: 1,
        status: 'live',
        description: set.description,
        source: set.source,
        filters: structuredClone(set.filters ?? []),
        orderBy: structuredClone(set.orderBy ?? []),
        maxSubjectsPerTick: set.maxSubjectsPerTick ?? 10,
        createdAt: now(),
        createdBy: 'admin-1',
        reason: null
      }]);
    }
  }

  /** The sets in effect as the run catalog lists them, next to those in code. */
  catalogBlocks(): RunBlock[] {
    return [...this.versions.entries()]
      .map(([name, versions]) => ({ name, live: versions.find(version => version.status === 'live') }))
      .filter((item): item is { name: string; live: SubjectSetVersion } => item.live !== undefined && this.sourceOf(item.live.source) !== null)
      .map(({ name, live }) => ({ name, description: live.description, subjectType: this.sourceOf(live.source)!.subjectType, definedAsData: true }));
  }

  /** Whether a set as data has a live version. */
  hasLive(name: string): boolean {
    return this.versions.get(name)?.some(version => version.status === 'live') === true;
  }

  /** Routes `admin/subject-sets/...`; `segments` start after `admin`. */
  handle(method: string, segments: string[], body: unknown, query: URLSearchParams): NhAssistantMockResult {
    const [, name, action] = segments;
    if (segments.length === 1) {
      return method === 'GET'
        ? { status: 200, body: { sources: structuredClone(this.sources), sets: this.liveSets(), maxPreviewSubjects: 20 } }
        : { status: 405 };
    }
    if (name === 'preview' && segments.length === 2) {
      return method === 'POST' ? this.preview((body ?? {}) as SubjectSetRequest) : { status: 405 };
    }
    if (name !== undefined && action === 'versions' && segments.length === 3) {
      return method === 'GET' ? { status: 200, body: structuredClone(this.versions.get(name) ?? []) } : { status: 405 };
    }
    if (name !== undefined && segments.length === 2) {
      if (method === 'PUT') {
        return this.save(name, (body ?? {}) as SubjectSetRequest);
      }
      if (method === 'DELETE') {
        return this.remove(name, query);
      }
      return { status: 405 };
    }
    return failure('assistant-not-found');
  }

  /**
   * A copy of the sets' versions; the returned function puts it back, for an import of an agent package that
   * fails as a whole and for its preview (AO-9).
   */
  snapshot(): () => void {
    return mockSnapshot(this.versions);
  }

  private liveSets(): SubjectSet[] {
    return [...this.versions.keys()]
      .sort((left, right) => left.localeCompare(right))
      .map(name => this.present(name))
      .filter((set): set is SubjectSet => set !== null);
  }

  private present(name: string): SubjectSet | null {
    const live = this.versions.get(name)?.find(version => version.status === 'live');
    if (!live) {
      return null;
    }
    const source = this.sourceOf(live.source);
    return {
      name,
      version: live.version,
      description: live.description,
      source: live.source,
      subjectType: source?.subjectType ?? null,
      filters: structuredClone(live.filters),
      orderBy: structuredClone(live.orderBy),
      maxSubjectsPerTick: live.maxSubjectsPerTick,
      changedAt: live.createdAt,
      changedBy: live.createdBy,
      reason: live.reason,
      inEffect: source !== null,
      problem: source ? null : 'unknown-subject-source',
      usedBy: this.host.usesOf(name)
    };
  }

  private save(name: string, request: SubjectSetRequest): NhAssistantMockResult {
    if (this.host.codeSets().includes(name)) {
      return failure('assistant-subject-set-in-code');
    }
    const errors: Record<string, string[]> = {};
    if (!setName.test(name) || name.length > NH_ASSISTANT_SUBJECT_SET_LIMITS.name) {
      errors['name'] = ['invalid'];
    }
    const description = request.description?.trim() ?? '';
    if (description === '') {
      errors['description'] = ['required'];
    } else if (description.length > NH_ASSISTANT_SUBJECT_SET_LIMITS.description) {
      errors['description'] = ['too-long'];
    }
    if ((request.reason?.trim().length ?? 0) > NH_ASSISTANT_SUBJECT_SET_LIMITS.reason) {
      errors['reason'] = ['too-long'];
    }
    const checked = this.check(request, errors);
    if ('status' in checked) {
      return checked;
    }

    const versions = this.versions.get(name) ?? [];
    const live = versions.find(version => version.status === 'live');
    if ((live?.version ?? null) !== (request.expectedVersion ?? null)) {
      return failure('assistant-version-conflict');
    }
    for (const version of versions) {
      version.status = 'superseded';
    }
    const next: SubjectSetVersion = {
      version: versions.reduce((highest, version) => Math.max(highest, version.version), 0) + 1,
      status: 'live',
      description,
      source: checked.source.name,
      filters: checked.filters,
      orderBy: checked.orderBy,
      maxSubjectsPerTick: checked.max,
      createdAt: this.now(),
      createdBy: 'admin-1',
      reason: request.reason?.trim() || null
    };
    this.versions.set(name, [next, ...versions]);
    return { status: 200, body: this.present(name) };
  }

  private remove(name: string, query: URLSearchParams): NhAssistantMockResult {
    const versions = this.versions.get(name) ?? [];
    const live = versions.find(version => version.status === 'live');
    if (!live) {
      return failure('assistant-subject-set-not-found');
    }
    const expected = query.get('expectedVersion');
    if (expected !== null && Number(expected) !== live.version) {
      return failure('assistant-version-conflict');
    }
    if (this.host.usesOf(name).length > 0) {
      return failure('assistant-subject-set-in-use');
    }
    live.status = 'superseded';
    return { status: 204 };
  }

  /** The objects of the scenario that the definition selects for the administrator. */
  private preview(request: SubjectSetRequest): NhAssistantMockResult {
    const checked = this.check(request, {});
    if ('status' in checked) {
      return checked;
    }
    const matching = this.select(checked.source, checked.filters, checked.orderBy);
    const preview: SubjectSetPreview = {
      count: matching.length,
      maxSubjectsPerTick: checked.max,
      subjects: matching.slice(0, Math.min(checked.max, 20)).map(item => {
        const id = String(item[checked.source.idField]);
        return { type: checked.source.subjectType, id, displayName: this.host.displayNameOf(checked.source.subjectType, id) };
      })
    };
    return { status: 200, body: preview };
  }

  private check(
    request: SubjectSetRequest,
    errors: Record<string, string[]>
  ): NhAssistantMockResult | { source: SubjectSource; filters: SubjectSetFilter[]; orderBy: SubjectSetOrder[]; max: number } {
    const filters = request.filters ?? [];
    const orderBy = request.orderBy ?? [];
    if (!request.source) {
      errors['source'] = ['required'];
    }
    if (filters.length > NH_ASSISTANT_SUBJECT_SET_LIMITS.filters || filters.some(filter => (filter.value?.length ?? 0) > NH_ASSISTANT_SUBJECT_SET_LIMITS.value)) {
      errors['filters'] = ['invalid'];
    }
    if (orderBy.length > NH_ASSISTANT_SUBJECT_SET_LIMITS.orderFields || orderBy.some(order => order.direction !== 'asc' && order.direction !== 'desc')) {
      errors['orderBy'] = ['invalid'];
    }
    if (request.maxSubjectsPerTick === null || request.maxSubjectsPerTick === undefined) {
      errors['maxSubjectsPerTick'] = ['required'];
    }
    if (Object.keys(errors).length > 0) {
      return failure('assistant-validation', errors);
    }
    const source = this.sourceOf(request.source!);
    if (!source || !source.available) {
      return failure('assistant-subject-source-not-found', { source: ['not-found'] });
    }
    const max = request.maxSubjectsPerTick!;
    if (!Number.isInteger(max) || max < 1 || max > source.maxSubjectsPerTick) {
      return failure('assistant-validation', { maxSubjectsPerTick: ['invalid'] });
    }
    const fieldErrors: Record<string, string[]> = {};
    const published: SubjectSetFilter[] = [];
    filters.forEach((filter, index) => {
      const field = source.filterFields.find(candidate => candidate.key.toLowerCase() === filter.key.toLowerCase());
      const operator = field?.operators.find(candidate => candidate.toLowerCase() === filter.operator.toLowerCase());
      if (!field) {
        fieldErrors[`filters[${index}].key`] = ['not-found'];
      } else if (!operator) {
        fieldErrors[`filters[${index}].operator`] = ['not-found'];
      } else if (field.enumValues?.length && filter.value !== null && !field.enumValues.includes(filter.value)) {
        fieldErrors[`filters[${index}].value`] = ['invalid'];
      } else {
        published.push({ key: field.key, operator, value: filter.value });
      }
    });
    const ordered: SubjectSetOrder[] = [];
    orderBy.forEach((order, index) => {
      const key = source.orderFields.find(candidate => candidate.toLowerCase() === order.key.toLowerCase());
      if (key) {
        ordered.push({ key, direction: order.direction });
      } else {
        fieldErrors[`orderBy[${index}].key`] = ['not-found'];
      }
    });
    if (Object.keys(fieldErrors).length > 0) {
      return failure('assistant-subject-set-field-invalid', fieldErrors);
    }
    return { source, filters: published, orderBy: ordered, max };
  }

  private select(source: SubjectSource, filters: SubjectSetFilter[], orderBy: SubjectSetOrder[]): Record<string, unknown>[] {
    const objects = structuredClone(this.scenario?.objects?.[source.name] ?? []);
    const matching = objects.filter(item => filters.every(filter => matches(item[filter.key], filter, source.filterFields)));
    return matching.sort((left, right) => {
      for (const order of orderBy) {
        const compared = compare(left[order.key], right[order.key]);
        if (compared !== 0) {
          return order.direction === 'desc' ? -compared : compared;
        }
      }
      return 0;
    });
  }

  private sourceOf(name: string): SubjectSource | null {
    return this.sources.find(source => source.name === name) ?? null;
  }
}

function matches(value: unknown, filter: SubjectSetFilter, fields: SubjectSourceField[]): boolean {
  const text = value === null || value === undefined ? null : String(value);
  const wanted = filter.value;
  const isText = fields.find(field => field.key === filter.key)?.type === 'string';
  // The canonical NewHeap operators next to their names.
  const operator = ({ '==': 'eq', '!=': 'neq', '>=': 'gte', '>': 'gt', '<=': 'lte', '<': 'lt', LIKE: 'contains' } as Record<string, string>)[filter.operator.toUpperCase()]
    ?? filter.operator.toLowerCase();
  switch (operator) {
    case 'eq':
      return text === wanted;
    case 'neq':
      return text !== wanted;
    case 'contains':
      return text !== null && wanted !== null && text.toLowerCase().includes(wanted.toLowerCase());
    case 'gte':
      return compare(value, wanted, isText) >= 0;
    case 'gt':
      return compare(value, wanted, isText) > 0;
    case 'lte':
      return compare(value, wanted, isText) <= 0;
    case 'lt':
      return compare(value, wanted, isText) < 0;
    default:
      return false;
  }
}

function compare(left: unknown, right: unknown, asText = false): number {
  if (!asText && typeof left === 'number' && right !== null && !Number.isNaN(Number(right))) {
    return left - Number(right);
  }
  return String(left ?? '').localeCompare(String(right ?? ''));
}
